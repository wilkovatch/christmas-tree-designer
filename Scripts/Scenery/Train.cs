using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>A toy steam train on a round track: engine, tender and three wagons. Vehicles are built 1:1 around their middle, driving towards +X.</summary>
public partial class Train : Node3D
{
    private const float RailTop = 0.0125f, HalfGauge = 0.031f, DriverRadius = 0.026f, WheelRadius = 0.015f, Crank = 0.012f;
    private const int Puffs = 26;

    // where the wheels of each vehicle are: x, and the radius
    private static readonly (float X, float Radius)[][] Axles =
    {
        new[] { (-0.052f, DriverRadius), (0.004f, DriverRadius), (0.060f, DriverRadius), (0.108f, WheelRadius) },
        new[] { (-0.032f, WheelRadius), (0.032f, WheelRadius) },
        new[] { (-0.048f, WheelRadius), (0.048f, WheelRadius) },
        new[] { (-0.048f, WheelRadius), (0.048f, WheelRadius) },
        new[] { (-0.048f, WheelRadius), (0.048f, WheelRadius) },
    };
    private static readonly float[] Lengths = { 0.262f, 0.125f, 0.172f, 0.172f, 0.172f };

    private readonly MeshInstance3D[] _vehicles = new MeshInstance3D[5], _rods = new MeshInstance3D[2];
    private readonly Vector4[] _puffs = new Vector4[Puffs]; // place, age in seconds
    private MeshInstance3D _track;
    private MultiMesh _wheels, _smoke;
    private readonly Instances _places = new();
    private ShaderMaterial _prop;
    private float _radius, _scale = 1, _speed, _way, _sincePuff;
    private int _nextPuff;
    private string _color;

    public override void _Ready()
    {
        _prop = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/room_prop.gdshader") };
        AddChild(_track = new MeshInstance3D { Name = "Track", MaterialOverride = _prop });
        for (int i = 0; i < 5; i++) AddChild(_vehicles[i] = new MeshInstance3D { Name = new[] { "Engine", "Tender", "Presents", "Logs", "Caboose" }[i], MaterialOverride = _prop });
        var rod = new MeshKit().Use(Stuff.Metal, "d8d4cc");
        rod.Bevelled(new Vector3(0.004f, 0, 0), new Vector3(0.128f, 0.0055f, 0.003f), 0.001f);
        foreach (float x in new[] { -0.052f, 0.004f, 0.060f }) rod.Tube(new Vector3[] { new(x, 0, -0.0022f), new(x, 0, 0.0022f) }, new[] { 0.0048f }, 10);
        var rodMesh = rod.ToMesh();
        for (int i = 0; i < 2; i++) _vehicles[0].AddChild(_rods[i] = new MeshInstance3D { Mesh = rodMesh, MaterialOverride = _prop });

        int count = 0;
        foreach (var axles in Axles) count += axles.Length * 2;
        _wheels = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = WheelMesh(), InstanceCount = count };
        AddChild(new MultiMeshInstance3D { Name = "Wheels", Multimesh = _wheels, MaterialOverride = _prop });
        _smoke = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new QuadMesh { Size = new Vector2(2, 2) }, InstanceCount = Puffs };
        AddChild(new MultiMeshInstance3D
        {
            Name = "Smoke", Multimesh = _smoke, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-4, 0, -4), new Vector3(8, 3, 8)),
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/base_smoke.gdshader") },
        });
        Array.Fill(_puffs, new Vector4(0, -5, 0, 100));
    }

    /// <summary>The outer edge of the track.</summary>
    public float Reach => _radius + 0.046f * _scale;

    public void Set(BaseOptions options, float radius, float treeHeight)
    {
        Visible = options.Train;
        SetProcess(options.Train);
        if (!options.Train) return;
        _speed = options.TrainSpeed;
        float scale = Mathf.Clamp(Mathf.Pow(treeHeight / 2.2f, 0.45f), 0.62f, 1.25f);
        radius = Math.Max(radius + 0.05f * scale, 0.46f * scale);
        if (Math.Abs(radius - _radius) > 0.004f || scale != _scale)
        {
            if (_radius > 0) _way *= radius / _radius; // it stays where it is on the circle
            _radius = radius; _scale = scale;
            _track.Mesh?.Dispose();
            _track.Mesh = TrackMesh(radius, scale);
        }
        string color = options.TrainColor.ToHtml();
        if (color != _color)
        {
            _color = color;
            for (int i = 0; i < 5; i++) { _vehicles[i].Mesh?.Dispose(); _vehicles[i].Mesh = VehicleMesh(i, options.TrainColor); }
        }
        Move(0);
    }

    public override void _Process(double delta) => Move((float)delta);

    private void Move(float delta)
    {
        _way += delta * _speed * 0.34f * _scale;
        // starts in front of the tree, where it is seen
        float angle = Mathf.Pi / 2 - 0.25f - _way / _radius, at = 0;
        for (int i = 0; i < 5; i++)
        {
            float middle = angle + (at + Lengths[i] / 2) * _scale / _radius;
            at += Lengths[i] + 0.012f;
            Vector3 out0 = TreeShape.Direction(middle), ahead = TreeShape.Direction(middle - Mathf.Pi / 2);
            var place = new Transform3D(new Basis(ahead, Vector3.Up, ahead.Cross(Vector3.Up)).Scaled(Vector3.One * _scale), out0 * _radius);
            _vehicles[i].Transform = place;
            foreach (var (x, radius) in Axles[i])
                foreach (int side in new[] { 1, -1 })
                {
                    var spin = new Basis(Vector3.Back, -_way / (radius * _scale)) * Basis.FromScale(new Vector3(radius, radius, side));
                    // the front and back axles of a long vehicle follow the curve
                    float bend = _radius / _scale - Mathf.Sqrt(Mathf.Pow(_radius / _scale, 2) - x * x);
                    _places.Add(place * new Transform3D(spin, new Vector3(x, RailTop + radius, side * HalfGauge - bend)));
                }
        }
        _places.Fill(_wheels);
        float turn = -_way / (DriverRadius * _scale);
        for (int i = 0; i < 2; i++) _rods[i].Position = new Vector3(Crank * Mathf.Cos(turn + i * Mathf.Pi / 2),
            RailTop + DriverRadius + Crank * Mathf.Sin(turn + i * Mathf.Pi / 2), (i == 0 ? 1 : -1) * (HalfGauge + 0.0085f));
        Smoke(delta);
    }

    // the engine puffs with its strokes; a parked one only steams a little
    private void Smoke(float delta)
    {
        _sincePuff += delta;
        if (_sincePuff > (_speed > 0 ? Mathf.Clamp(0.20f / _speed, 0.10f, 0.5f) : 0.7f))
        {
            _sincePuff = 0;
            var chimney = _vehicles[0].Transform * new Vector3(0.088f, 0.158f, 0);
            _puffs[_nextPuff] = new Vector4(chimney.X, chimney.Y, chimney.Z, 0);
            _nextPuff = (_nextPuff + 1) % Puffs;
        }
        const float life = 2.4f;
        for (int i = 0; i < Puffs; i++)
        {
            _puffs[i].W += delta;
            float t = Math.Min(_puffs[i].W / life, 1), chance = i * 0.618f % 1;
            var p = new Vector3(_puffs[i].X + 0.03f * t * Mathf.Sin(chance * 20), _puffs[i].Y + (0.13f * Mathf.Sqrt(t) + 0.08f * t) * _scale,
                _puffs[i].Z + 0.03f * t * Mathf.Cos(chance * 33));
            float size = t < 1 ? (0.010f + 0.052f * Mathf.Sqrt(t)) * (0.8f + 0.4f * chance) * _scale : 0.0001f;
            _smoke.SetInstanceTransform(i, new Transform3D(Basis.FromScale(Vector3.One * size), p));
            _smoke.SetInstanceCustomData(i, new Color((1 - t) * (1 - t) * Mathf.SmoothStep(0, 0.05f, t) * (_speed > 0 ? 0.75f : 0.35f), chance, 0));
        }
    }

    private static ArrayMesh TrackMesh(float radius, float scale)
    {
        var kit = new MeshKit().Use(Stuff.Metal, "b9b2a6");
        int around = Mathf.Clamp(Mathf.RoundToInt(radius * 100), 60, 200);
        foreach (int s in new[] { -1, 1 })
        {
            var path = new Vector3[around];
            for (int i = 0; i < around; i++) path[i] = TreeShape.Direction(Mathf.Tau * i / around) * (radius + s * HalfGauge * scale) + Vector3.Up * (RailTop - 0.003f) * scale;
            kit.Tube(path, new[] { 0.003f * scale }, 6, closed: true);
        }
        int sleepers = Mathf.RoundToInt(Mathf.Tau * radius / (0.042f * scale));
        var rng = new Rng(2);
        for (int i = 0; i < sleepers; i++)
        {
            float a = Mathf.Tau * i / sleepers;
            kit.Transform = new Transform3D(new Basis(Vector3.Up, -a).Scaled(Vector3.One * scale), TreeShape.Direction(a) * radius);
            kit.Use(Stuff.WoodX, new Color("5e3f28").Lightened(rng.Value * 0.12f));
            kit.Box(new Vector3(0, 0.0035f, 0), new Vector3(0.092f, 0.007f, 0.013f));
        }
        return kit.ToMesh();
    }

    // radius 1, 1 cm wide, axle along Z, flange inside
    private static ArrayMesh WheelMesh()
    {
        var kit = new MeshKit { Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), Vector3.Zero) };
        kit.Use(Stuff.Metal, "cfc9bd");
        kit.Lathe(new Vector2[] { new(0.80f, -0.0045f), new(1.10f, -0.0045f), new(1.10f, -0.0025f), new(1.0f, -0.0015f), new(1.0f, 0.004f), new(0.80f, 0.004f),
            new(0.78f, 0), new(0.80f, -0.0045f) }, 24);
        kit.Use(Stuff.Paint, "2a2826");
        kit.Lathe(new Vector2[] { new(0.24f, -0.004f), new(0.24f, 0.005f), new(0, 0.0055f) }, 12);
        for (int i = 0; i < 8; i++)
        {
            var way = TreeShape.Direction(Mathf.Tau * i / 8); var side = TreeShape.Direction(Mathf.Tau * i / 8 + Mathf.Pi / 2) * 0.055f;
            foreach (int face in new[] { -1, 1 })
            {
                var y = Vector3.Up * 0.002f * face;
                kit.Quad(way * 0.2f - side + y, way * 0.82f - side + y, way * 0.82f + side + y, way * 0.2f + side + y, Vector3.Up * face);
            }
        }
        return kit.ToMesh();
    }

    private static ArrayMesh VehicleMesh(int index, Color color)
    {
        var kit = new MeshKit();
        Color dark = new("26262a"), brass = new("d2a64e"), second = color.Luminance > 0.4f ? color.Darkened(0.55f) : new Color("e9dcc0");
        float half = Lengths[index] / 2;
        // chassis with a hook at each end
        kit.Use(Stuff.Glaze, dark);
        kit.Block(index == 0 ? 0.004f : 0, 0.030f, 0, index == 0 ? 0.225f : half * 2 - 0.016f, 0.012f, 0.044f, 0.002f);
        foreach (int s in new[] { -1, 1 }) kit.Tube(new Vector3[] { new(s * (half - 0.012f), 0.034f, 0), new(s * (half + 0.005f), 0.034f, 0) }, new[] { 0.0025f }, 6);
        switch (index)
        {
            case 0: Engine(); break;
            case 1:
                kit.Use(Stuff.Glaze, color); Tub(0.104f, 0.050f, 0.074f);
                kit.Use(Stuff.Earth, "1c1b1c"); Heap(0.092f, 0.086f, 22, 0.011f);
                break;
            case 2:
                kit.Use(Stuff.Glaze, second); Tub(0.150f, 0.036f, 0.080f);
                string[] papers = { "b3202a", "2c6b46", "d9b45a", "3d5f8a", "e8dfca" };
                for (int i = 0; i < 6; i++)
                {
                    float x = -0.050f + 0.05f * (i % 3), z = i < 3 ? -0.017f : 0.018f, h = 0.030f + 0.011f * ((i * 7) % 4);
                    var paper = new Color(papers[i % 5]);
                    kit.At(x, 0.048f, z, i * 13 % 20 - 10).Use(Stuff.Fabric, paper); kit.Block(0, 0, 0, 0.038f, h, 0.030f, 0.0015f);
                    kit.Use(Stuff.Glaze, i % 2 == 0 ? "f0e2bd" : "b3202a"); kit.Block(0, 0, 0, 0.006f, h + 0.001f, 0.031f, 0.0004f); kit.Block(0, 0, 0, 0.039f, h + 0.001f, 0.006f, 0.0004f);
                    foreach (int s in new[] { -1, 1 }) kit.Ellipsoid(new(s * 0.006f, h + 0.004f, 0), new(0.006f, 0.004f, 0.0035f), 8, 5);
                }
                break;
            case 3:
                kit.Use(Stuff.WoodX, "9a6d40"); kit.Block(0, 0.042f, 0, 0.158f, 0.006f, 0.078f, 0.0015f);
                kit.Use(Stuff.Glaze, color);
                foreach (float x in new[] { -0.055f, 0.055f }) foreach (int z in new[] { -1, 1 }) kit.Block(x, 0.044f, z * 0.036f, 0.006f, 0.046f, 0.005f, 0.001f);
                for (int i = 0; i < 6; i++)
                {
                    float y = i < 3 ? 0.060f : i < 5 ? 0.081f : 0.102f, z = i < 3 ? (i - 1) * 0.0235f : i < 5 ? (i - 3.5f) * 0.0235f : 0;
                    float shift = (i * 5 % 4 - 1.5f) * 0.004f;
                    kit.Use(Stuff.WoodX, "6d4a2e"); kit.Tube(new Vector3[] { new(-0.070f + shift, y, z), new(0.070f + shift, y, z) }, new[] { 0.0118f }, 10);
                    kit.Use(Stuff.WoodY, "e0b987"); kit.Tube(new Vector3[] { new(-0.0705f + shift, y, z), new(0.0705f + shift, y, z) }, new[] { 0.0098f }, 10);
                }
                break;
            default: Caboose(); break;
        }
        return kit.ToMesh();

        // an open box that widens a little, with a rim
        void Tub(float length, float height, float width)
        {
            const float floor = 0.042f, wall = 0.004f;
            foreach (int s in new[] { -1, 1 })
            {
                kit.Block(0, floor, s * (width - wall) / 2, length, height, wall, 0.001f); kit.Block(s * (length - wall) / 2, floor, 0, wall, height, width - wall, 0.001f);
            }
            kit.Block(0, floor, 0, length - wall, 0.004f, width - wall, 0.0005f);
            var paint = kit.Tint;
            kit.Use(Stuff.Metal, brass);
            foreach (int s in new[] { -1, 1 })
            {
                kit.Block(0, floor + height, s * (width - wall) / 2, length + 0.002f, 0.003f, 0.006f, 0.001f);
                kit.Block(s * (length - wall) / 2, floor + height, 0, 0.006f, 0.003f, width, 0.001f);
            }
            kit.Tint = paint;
        }

        void Heap(float length, float y, int count, float size)
        {
            var rng = new Rng(12);
            for (int i = 0; i < count; i++)
            {
                float x = rng.Around(length / 2 - size * 0.6f), z = rng.Around(0.027f), lift = 0.014f * (1 - Math.Abs(x) / length * 2) * (1 - Math.Abs(z) / 0.05f);
                kit.Ellipsoid(new(x, y - 0.004f + lift, z), new Vector3(rng.Range(0.7f, 1.2f), rng.Range(0.6f, 0.9f), rng.Range(0.7f, 1.2f)) * size, 6, 4);
            }
        }

        void Engine()
        {
            const float axis = 0.084f;
            // boiler and smokebox
            kit.Use(Stuff.Glaze, color); Barrel(-0.03f, 0.072f, 0.0310f);
            kit.Use(Stuff.Glaze, dark); Barrel(0.072f, 0.110f, 0.0325f);
            kit.Tube(new Vector3[] { new(0.110f, axis, 0), new(0.114f, axis, 0), new(0.117f, axis, 0) }, new[] { 0.029f, 0.026f, 0.014f }, 24);
            kit.Use(Stuff.Metal, brass);
            foreach (float x in new[] { -0.022f, 0.010f, 0.042f, 0.071f }) Barrel(x, x + 0.004f, 0.0322f);
            kit.Sphere(new(0.118f, axis, 0), 0.005f, 10, 7);
            foreach (int s in new[] { -1, 1 }) kit.Tube(new Vector3[] { new(-0.03f, axis + 0.014f, s * 0.033f), new(0.108f, axis + 0.014f, s * 0.0345f) }, new[] { 0.0013f }, 5);
            // chimney, dome, bell
            kit.At(0.088f, axis + 0.028f, 0).Use(Stuff.Glaze, dark);
            kit.Lathe(new Vector2[] { new(0.014f, 0), new(0.010f, 0.008f), new(0.009f, 0.022f), new(0.018f, 0.038f), new(0.018f, 0.043f), new(0.013f, 0.043f), new(0, 0.030f) }, 20);
            kit.Use(Stuff.Metal, brass); kit.Lathe(new Vector2[] { new(0.0183f, 0.037f), new(0.0192f, 0.040f), new(0.0183f, 0.043f) }, 20);
            kit.At(0.026f, axis + 0.028f, 0); kit.Lathe(new Vector2[] { new(0.017f, 0), new(0.013f, 0.005f), new(0.013f, 0.014f), new(0.009f, 0.021f), new(0, 0.024f) }, 20);
            kit.At(0.056f, axis + 0.030f, 0); kit.Lathe(new Vector2[] { new(0.007f, 0.004f), new(0.005f, 0.009f), new(0, 0.013f) }, 12);
            // lamp
            kit.At(0, 0, 0).Use(Stuff.Glaze, dark); kit.Block(0.108f, axis + 0.031f, 0, 0.014f, 0.016f, 0.016f, 0.002f);
            kit.Use(Stuff.Flame, "ffcf80"); kit.Ellipsoid(new(0.1155f, axis + 0.039f, 0), new(0.0025f, 0.006f, 0.006f), 12, 8);
            // cab
            kit.Use(Stuff.Glaze, color);
            kit.Block(-0.068f, 0.042f, 0, 0.076f, 0.040f, 0.076f, 0.002f);
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 }) kit.Block(-0.068f + x * 0.0345f, 0.08f, z * 0.0345f, 0.007f, 0.045f, 0.007f, 0.001f);
            foreach (int z in new[] { -1, 1 }) kit.Block(-0.068f, 0.112f, z * 0.0355f, 0.07f, 0.013f, 0.004f, 0.001f);
            kit.Block(-0.032f, 0.08f, 0, 0.004f, 0.045f, 0.016f, 0.001f);
            kit.Use(Stuff.LitWindow, "b06a28"); kit.Block(-0.036f, 0.08f, 0, 0.002f, 0.04f, 0.06f, 0.0004f);
            kit.Use(Stuff.Glaze, dark); kit.Cushion(new(-0.069f, 0.126f, 0), new(0.096f, 0.016f, 0.090f), 0.35f, 24, 8);
            kit.Use(Stuff.Metal, brass); foreach (int z in new[] { -1, 1 }) kit.Block(-0.068f, 0.056f, z * 0.038f, 0.034f, 0.012f, 0.002f, 0.0008f);
            // running boards, cylinders, buffer beam and cow catcher
            kit.Use(Stuff.Glaze, dark); foreach (int z in new[] { -1, 1 }) kit.Block(0.036f, 0.058f, z * 0.034f, 0.14f, 0.004f, 0.018f, 0.001f);
            kit.Use(Stuff.Glaze, color);
            foreach (int z in new[] { -1, 1 }) kit.Tube(new Vector3[] { new(0.082f, 0.040f, z * 0.040f), new(0.112f, 0.040f, z * 0.040f) }, new[] { 0.0105f }, 14);
            kit.Block(0.119f, 0.028f, 0, 0.006f, 0.016f, 0.084f, 0.001f);
            kit.Use(Stuff.Metal, brass);
            foreach (int z in new[] { -1, 1 }) { kit.Tube(new Vector3[] { new(0.112f, 0.040f, z * 0.040f), new(0.1135f, 0.040f, z * 0.040f) }, new[] { 0.0085f }, 14); }
            kit.Use(Stuff.Glaze, dark);
            for (int i = -3; i <= 3; i++) kit.Tube(new Vector3[] { new(0.121f, 0.030f, i * 0.0105f),
                new(0.139f - Math.Abs(i) * 0.0035f, RailTop + 0.002f, i * 0.0085f) }, new[] { 0.0021f }, 5);

            void Barrel(float from, float to, float radius) => kit.Tube(new Vector3[] { new(from, axis, 0), new(to, axis, 0) }, new[] { radius }, 28);
        }

        void Caboose()
        {
            kit.Use(Stuff.Glaze, second); kit.Block(0, 0.042f, 0, 0.158f, 0.004f, 0.082f, 0.001f);
            kit.Use(Stuff.Glaze, color); kit.Block(0, 0.046f, 0, 0.126f, 0.062f, 0.074f, 0.002f);
            kit.Use(Stuff.Glaze, second); kit.Cushion(new(0, 0.112f, 0), new(0.152f, 0.018f, 0.092f), 0.3f, 24, 8);
            kit.Use(Stuff.Glaze, color); kit.Block(-0.012f, 0.114f, 0, 0.046f, 0.022f, 0.052f, 0.002f);
            kit.Use(Stuff.Glaze, second); kit.Cushion(new(-0.012f, 0.139f, 0), new(0.060f, 0.010f, 0.064f), 0.3f, 20, 6);
            foreach (int z in new[] { -1, 1 })
            {
                for (int i = -1; i <= 1; i++)
                {
                    kit.Use(Stuff.Glaze, second); kit.Block(i * 0.038f, 0.066f, z * 0.0372f, 0.024f, 0.026f, 0.002f, 0.0006f);
                    kit.Use(Stuff.LitWindow, "ffb45a"); kit.Block(i * 0.038f, 0.069f, z * 0.038f, 0.018f, 0.020f, 0.0022f, 0.0004f);
                }
                kit.Use(Stuff.LitWindow, "ffb45a"); kit.Block(-0.012f, 0.120f, z * 0.0262f, 0.026f, 0.010f, 0.001f, 0.0003f);
                kit.Use(Stuff.Metal, brass);
                foreach (int x in new[] { -1, 1 }) kit.Tube(new Vector3[] { new(x * 0.076f, 0.044f, z * 0.036f), new(x * 0.076f, 0.105f, z * 0.036f) }, new[] { 0.0015f }, 5);
            }
            kit.Use(Stuff.Metal, brass);
            foreach (int x in new[] { -1, 1 }) kit.Tube(new Vector3[] { new(x * 0.076f, 0.070f, -0.036f), new(x * 0.076f, 0.070f, 0.036f) }, new[] { 0.0015f }, 5);
            kit.Use(Stuff.Flame, "ff4a30"); kit.Sphere(new(-0.080f, 0.092f, 0.022f), 0.0035f, 8, 6);
        }
    }
}
