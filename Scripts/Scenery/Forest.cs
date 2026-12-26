using System;
using Godot;

namespace ChristmasTree;

/// <summary>A clearing in a snowy wood by night, with a cabin in the distance.</summary>
public partial class Forest : Place
{
    // the moon stands at the left, a little in front of the tree, so that it models the tree and its shadow lies on the snow
    private static readonly Vector3 MoonWay = new Vector3(-0.76f, 0.60f, 0.32f).Normalized();
    private const float Flat = 3.6f;

    private readonly ShaderMaterial _ground = Load("snow_ground"), _fir = Load("snow_fir"), _sky = Load("sky_night"), _prop = Load("room_prop");
    private MultiMeshInstance3D _near, _far;
    private DirectionalLight3D _moon;
    private OmniLight3D _cabinLight;
    private Snowfall _snow;
    private float _clearing = -1;

    private static ShaderMaterial Load(string name) => ShaderKit.Material(name);

    public override void _Ready()
    {
        AddChild(new MeshInstance3D { Name = "Sky", Mesh = new SphereMesh { Radius = 250, Height = 500, RadialSegments = 32, Rings = 16 }, MaterialOverride = _sky,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(new MeshInstance3D { Name = "Snow", Mesh = GroundMesh(), MaterialOverride = _ground });
        AddChild(_near = new MultiMeshInstance3D { Name = "Firs", MaterialOverride = _fir });
        AddChild(_far = new MultiMeshInstance3D { Name = "Wood", MaterialOverride = _fir, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _near.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = FirMesh(9, 13), InstanceCount = 64 };
        _far.Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = FirMesh(6, 7), InstanceCount = Quality.IsLite ? 300 : 520 };

        var kit = new MeshKit();
        Cabin(kit);
        var at = new Vector3(-8.5f, 0, -25);
        var cabin = new MeshInstance3D { Name = "Cabin", Mesh = kit.ToMesh(_prop), Position = at with { Y = Ground(at.X, at.Z) - 0.1f }, RotationDegrees = new Vector3(0, 24, 0) };
        AddChild(cabin);
        AddChild(_cabinLight = new OmniLight3D { Position = cabin.Transform * new Vector3(0, 1.1f, 4.4f), LightColor = new Color(1, 0.62f, 0.26f), OmniRange = 9,
            OmniAttenuation = 1.2f, LightSpecular = 0.2f });
        AddChild(_moon = new DirectionalLight3D
        {
            ShadowEnabled = true, LightColor = new Color(0.74f, 0.84f, 1), LightAngularDistance = Quality.SoftLamps ? 0.5f : 0, ShadowBias = 0.06f, ShadowNormalBias = 3, ShadowBlur = 1.5f,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
            DirectionalShadowSplit1 = 0.22f, DirectionalShadowMaxDistance = 38,
        });
        _moon.LookAtFromPosition(MoonWay * 10, Vector3.Zero, Vector3.Up);
        _sky.SetShaderParameter("moon_way", MoonWay);
        AddChild(_snow = new Snowfall());
    }

    public override void Tick(float delta) => Reaching(_moon, 38);

    public override void Apply(SceneOptions scene, TreeShape shape, Godot.Environment environment)
    {
        float clearing = 5.2f + Mathf.Clamp(shape.MaxRadius, 0.3f, 1.7f) + Math.Max(shape.Height - 2.2f, 0) * 0.5f;
        if (Math.Abs(clearing - _clearing) > 0.01f) { _clearing = clearing; Plant(); }

        // from deep night to the blue hour
        float light = scene.Light, bright = Mathf.Pow(light, 1.4f);
        Color horizon = new Color(0.014f, 0.026f, 0.058f).Lerp(new Color(0.15f, 0.27f, 0.50f), bright),
            zenith = new Color(0.0018f, 0.004f, 0.012f).Lerp(new Color(0.022f, 0.058f, 0.17f), bright);
        _sky.SetShaderParameter("horizon", Vector(horizon));
        _sky.SetShaderParameter("zenith", Vector(zenith));
        _sky.SetShaderParameter("stars", 1 - 0.65f * light);
        _sky.SetShaderParameter("aurora", 0.24f - 0.13f * light);
        _ground.SetShaderParameter("glitter", 0.25f + 0.9f * light);
        _moon.LightEnergy = 0.07f + 1.35f * bright;
        _cabinLight.LightEnergy = 3.5f;
        // paler than the sky, so that the colours of the tree stay what they are
        var pale = horizon.Lerp(new Color(1, 1, 1) * horizon.Luminance, 0.4f);
        SetAmbient(environment, pale * 1.1f, pale * 1.1f, pale * 0.8f);
        environment.BackgroundColor = horizon.LinearToSrgb();
        environment.FogEnabled = true;
        environment.FogLightColor = (horizon * 1.05f).LinearToSrgb();
        environment.FogMode = Godot.Environment.FogModeEnum.Depth;
        environment.FogDensity = 0.85f;
        environment.FogDepthBegin = 12; environment.FogDepthEnd = 95; environment.FogDepthCurve = 0.7f;
        environment.FogAerialPerspective = 0;
        _snow.Set(scene.Snowfall, new Color(0.13f, 0.17f, 0.25f).Lerp(new Color(0.62f, 0.72f, 0.88f), Mathf.Sqrt(light)));
        PlaceProbe(new Vector3(0, Mathf.Clamp(shape.Height * 0.5f, 0.7f, 2), 0), new Vector3(120, 60, 120), new Vector3(0, 20, 0), false);
    }

    /// <summary>The height of the snow: flat around the tree, then drifts, then hills all around.</summary>
    public static float Ground(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        if (r < Flat) return 0;
        float waves = Mathf.Sin(x * 0.33f + 1.2f * Mathf.Sin(z * 0.21f)) * Mathf.Sin(z * 0.29f + 0.8f) * 0.5f + 0.5f + 0.18f * Mathf.Sin(x * 0.9f + z * 0.7f);
        float hills = 4.5f + 3.2f * Mathf.Sin(Mathf.Atan2(z, x) * 3 + 0.7f) + 1.8f * Mathf.Sin(Mathf.Atan2(z, x) * 7 + 2);
        return Mathf.SmoothStep(Flat, 11, r) * waves * 0.75f + Mathf.SmoothStep(16, 75, r) * hills;
    }

    private static ArrayMesh GroundMesh()
    {
        const int around = 128, rings = 60;
        var kit = new MeshKit();
        for (int i = 0; i <= rings; i++)
        {
            float t = i / (float)rings, r = 0.02f + 3 * t + 110 * Mathf.Pow(t, 3.2f);
            for (int j = 0; j <= around; j++)
            {
                float a = Mathf.Tau * j / around, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r; const float e = 0.1f;
                kit.Vertex(new Vector3(x, Ground(x, z), z), new Vector3(Ground(x - e, z) - Ground(x + e, z), 2 * e, Ground(x, z - e) - Ground(x, z + e)), Vector2.Zero);
            }
        }
        for (int i = 0; i < rings; i++) for (int j = 0; j < around; j++)
        {
            int k = i * (around + 1) + j;
            kit.Triangle(k, k + 1, k + around + 1); kit.Triangle(k + 1, k + around + 2, k + around + 1);
        }
        return kit.ToMesh();
    }

    /// <summary>A fir 1 m tall: skirts of pointed boughs with snow on them. Vertex colour: see snow_fir.gdshader.</summary>
    private static ArrayMesh FirMesh(int tiers, int boughs)
    {
        var kit = new MeshKit { Tint = new Color(0.1f, 0.3f, 0) };
        kit.Tube(new Vector3[] { Vector3.Zero, new(0, 0.3f, 0) }, new[] { 0.022f, 0.016f }, 6);
        var rng = new Rng(boughs);
        for (int t = 0; t < tiers; t++)
        {
            float low = Mathf.Lerp(0.07f, 0.88f, Mathf.Pow(t / (float)tiers, 0.92f)), high = Math.Min(low + 0.30f - 0.12f * t / tiers, 1),
                reach = 0.235f * Mathf.Pow(1 - t / (float)tiers, 0.85f) + 0.012f, turn = rng.Value * Mathf.Tau;
            int first = kit.VertexCount, steps = boughs * 2;
            for (int ring = 0; ring < 4; ring++)
                for (int s = 0; s <= steps; s++)
                {
                    bool tip = s % 2 == 0;
                    float a = turn + Mathf.Tau * s / steps, wild = 1 + 0.16f * Mathf.Sin((s % steps) * 2.7f + t * 5);
                    float r = ring switch { 0 => 0.004f, 1 => reach * 0.42f, 2 => reach * (tip ? 0.80f : 0.66f), _ => reach * (tip ? 1.0f : 0.70f) } * (ring > 1 ? wild : 1);
                    float y = ring switch { 0 => high, 1 => Mathf.Lerp(high, low, 0.52f), 2 => Mathf.Lerp(high, low, tip ? 0.86f : 0.92f), _ => low - (tip ? 0.012f : -0.012f) * wild };
                    kit.Tint = new Color(ring switch { 0 => 0.45f, 1 => 0.62f, 2 => tip ? 0.85f : 0.35f, _ => tip ? 0.45f : 0.05f },
                        ring switch { 0 => 0.3f, 1 => 0.55f, 2 => 0.9f, _ => 1 }, 0);
                    kit.Vertex(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), new Vector3(Mathf.Cos(a), 0.75f + (tip ? 0.3f : -0.2f), Mathf.Sin(a)), Vector2.Zero);
                }
            for (int ring = 0; ring < 3; ring++) for (int s = 0; s < steps; s++)
            {
                int k = first + ring * (steps + 1) + s;
                kit.Triangle(k, k + 1, k + steps + 1); kit.Triangle(k + 1, k + steps + 2, k + steps + 1);
            }
        }
        return kit.ToMesh();
    }

    private void Plant()
    {
        var rng = new Rng(17);
        // young firs around the clearing, unevenly; a gap at the back left leads to the cabin, another one lets the moon in
        var near = _near.Multimesh;
        for (int i = 0; i < near.InstanceCount; i++)
        {
            float a = 0, r = 0, x = 0, z = 0;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                a = rng.Value * Mathf.Tau; r = _clearing + 11 * Mathf.Pow(rng.Value, 1.3f); x = Mathf.Cos(a) * r; z = Mathf.Sin(a) * r;
                if (!InGap(x, z)) break;
            }
            float tall = rng.Range(2.2f, 4.2f) + (r - _clearing) * 0.36f;
            near.SetInstanceTransform(i, Place(x, z, tall, rng));
        }
        var far = _far.Multimesh;
        for (int i = 0; i < far.InstanceCount; i++)
        {
            float a = rng.Value * Mathf.Tau, r = _clearing + 11 + 55 * Mathf.Pow(rng.Value, 0.8f), x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            far.SetInstanceTransform(i, InGap(x, z) ? new Transform3D(Basis.Identity.Scaled(Vector3.One * 0.001f), new Vector3(0, -5, 0)) : Place(x, z, rng.Range(6, 11), rng));
        }

        static bool InGap(float x, float z)
        {
            if (z < 0 && z > -31 && Math.Abs(x - z * 0.34f) < 2.6f - z * 0.05f) return true;
            var moon = new Vector2(MoonWay.X, MoonWay.Z).Normalized();
            float along = x * moon.X + z * moon.Y, beside = Math.Abs(x * moon.Y - z * moon.X);
            return along > 0 && along < 13 && beside < 2.6f;
        }
        static Transform3D Place(float x, float z, float tall, Rng rng)
            => new(new Basis(Vector3.Up, rng.Value * Mathf.Tau).Scaled(new Vector3(tall * rng.Range(0.85f, 1.2f), tall, tall * rng.Range(0.85f, 1.2f))),
                new Vector3(x, Ground(x, z) - 0.06f, z));
    }

    // a log cabin, 5 m by 4 m, front towards +Z
    private static void Cabin(MeshKit kit)
    {
        const float w = 2.5f, d = 2f, wall = 2.1f, peak = 3.7f;
        for (int i = 0; i < 9; i++)
        {
            float y = 0.12f + i * 0.235f;
            kit.At(0, 0, 0).Use(Stuff.WoodX, "5d4029");
            foreach (int s in new[] { -1, 1 }) kit.Tube(new Vector3[] { new(-w - 0.15f, y, s * d), new(w + 0.15f, y, s * d) }, new[] { 0.125f }, 7);
            kit.Use(Stuff.WoodZ, "5d4029");
            foreach (int s in new[] { -1, 1 }) kit.Tube(new Vector3[] { new(s * w, y + 0.1f, -d - 0.15f), new(s * w, y + 0.1f, d + 0.15f) }, new[] { 0.125f }, 7);
        }
        kit.Use(Stuff.WoodY, "4e3623");
        foreach (int s in new[] { -1, 1 }) kit.FlatTriangle(new(s * w, wall, -d), new(s * w, wall, d), new(s * w, peak, 0), new(s, 0, 0));
        // the roof under thick snow
        foreach (int s in new[] { -1, 1 })
        {
            float tilt = Mathf.RadToDeg(Mathf.Atan((peak - wall) / d));
            kit.Transform = new Transform3D(new Basis(Vector3.Right, Mathf.DegToRad(s * tilt)), new Vector3(0, (peak + wall) / 2 + 0.03f, s * d / 2));
            kit.Use(Stuff.WoodX, "3d2a1b"); kit.Bevelled(new(0, 0, s * 0.15f), new(w * 2 + 0.9f, 0.1f, 2.95f), 0.02f);
            kit.Use(Stuff.Snow, "e6edf8"); kit.Cushion(new(0, 0.17f, s * 0.12f), new(w * 2 + 1.05f, 0.36f, 3.1f), 0.22f);
        }
        kit.At(1.3f, 0, -0.7f).Use(Stuff.Brick, "6b5a50"); kit.Block(0, 2.2f, 0, 0.6f, 2.1f, 0.6f);
        kit.Use(Stuff.Snow, "e6edf8"); kit.Cushion(new(0, 4.36f, 0), new(0.68f, 0.22f, 0.68f), 0.4f);
        // door and windows
        kit.At(0, 0, d + 0.13f).Use(Stuff.WoodY, "6b2d22"); kit.Block(0, 0, 0, 0.85f, 1.8f, 0.08f);
        foreach (float x in new[] { -1.45f, 1.45f })
        {
            kit.Use(Stuff.LitWindow, "ffb45a"); kit.Block(x, 0.9f, 0, 0.8f, 0.8f, 0.04f);
            kit.Use(Stuff.WoodY, "2e2015"); kit.Block(x, 0.9f, 0.02f, 0.05f, 0.8f, 0.05f); kit.Block(x, 1.28f, 0.02f, 0.8f, 0.05f, 0.05f);
            foreach (int s in new[] { -1, 1 }) kit.Block(x + s * 0.44f, 0.86f, 0.02f, 0.09f, 0.88f, 0.08f);
            kit.Use(Stuff.Snow, "e6edf8"); kit.Cushion(new(x, 0.88f, 0.06f), new(1, 0.1f, 0.2f), 0.4f);
        }
        kit.At(0, 0, 0);
        foreach (int s in new[] { -1, 1 }) { kit.Use(Stuff.LitWindow, "ffb45a"); kit.Block(s * (w + 0.12f), 0.95f, 0, 0.04f, 0.75f, 0.8f); }
        kit.Use(Stuff.Flame, "ffb45a"); kit.Sphere(new(0, 2.02f, d + 0.35f), 0.07f, 10, 7);
        kit.Use(Stuff.Snow, "dfe8f6"); kit.Cushion(new(0, 0.05f, 0), new(6.6f, 0.45f, 5.6f), 0.7f);
    }
}
