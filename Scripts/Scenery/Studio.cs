using System;
using Godot;

namespace ChristmasTree;

/// <summary>A photographer's studio: a seamless round backdrop with three lamps.</summary>
public partial class Studio : Place
{
    private readonly ShaderMaterial _backdrop = new() { Shader = GD.Load<Shader>("res://Shaders/room_studio.gdshader") },
        _softBox = new() { Shader = GD.Load<Shader>("res://Shaders/room_softbox.gdshader") };
    // the backdrop has a layer of its own: the lamps for the tree leave it alone
    private const uint BackdropLayer = 4;
    private Node3D _lamps;
    private DirectionalLight3D _key;
    private SpotLight3D _fill, _rim;
    private Snowfall _snow;

    public override void _Ready()
    {
        // a floor that bends up into a dome; the shader makes it larger for a camera that is far away
        const float floor = 9, bend = 6.5f, height = 13;
        var profile = new System.Collections.Generic.List<Vector2> { new(0, 0), new(1.5f, 0), new(4, 0), new(floor, 0) };
        for (int i = 1; i <= 14; i++) { float a = Mathf.Pi / 2 * i / 14; profile.Add(new(floor + bend * Mathf.Sin(a), bend * (1 - Mathf.Cos(a)))); }
        for (int i = 1; i <= 12; i++) { float a = Mathf.Pi / 2 * i / 12; profile.Add(new((floor + bend) * Mathf.Cos(a), bend + height * Mathf.Sin(a))); }
        // the inside is seen: from the top down, the lathe faces the other way
        profile.Reverse();
        var kit = new MeshKit(); kit.Lathe(profile, 72);
        AddChild(new MeshInstance3D { Name = "Backdrop", Layers = BackdropLayer, Mesh = kit.ToMesh(_backdrop), CustomAabb = new Aabb(-Vector3.One * 200, Vector3.One * 400), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // soft boxes all around, for the shiny ornaments to reflect
        for (int i = 0; i < 5; i++)
        {
            var way = TreeShape.Direction(Mathf.Tau * i / 5 + 0.9f);
            var panel = new MeshInstance3D { Name = "SoftBox", Mesh = new QuadMesh { Size = new Vector2(1.7f, 3.2f) }, MaterialOverride = _softBox,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            panel.LookAtFromPosition(way * 5.5f + Vector3.Up * (i % 2 == 0 ? 3.2f : 4.2f), Vector3.Up * 1.5f, Vector3.Up);
            AddChild(panel);
        }
        AddChild(_lamps = new Node3D { Name = "Lamps" });
        _lamps.AddChild(_key = new DirectionalLight3D { ShadowEnabled = true, LightColor = new Color(1, 0.96f, 0.90f), LightAngularDistance = 0.9f,
            ShadowBias = 0.04f, ShadowNormalBias = 2, ShadowBlur = 1.5f, DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal, DirectionalShadowMaxDistance = 22 });
        _lamps.AddChild(_fill = new SpotLight3D { LightCullMask = ~BackdropLayer, SpotRange = 16, SpotAngle = 40, SpotAttenuation = 0.4f,
            LightColor = new Color(0.86f, 0.92f, 1), LightSpecular = 0.4f });
        _lamps.AddChild(_rim = new SpotLight3D { LightCullMask = ~BackdropLayer, SpotRange = 16, SpotAngle = 40, SpotAttenuation = 0.4f,
            LightColor = new Color(1, 0.93f, 0.84f), LightSpecular = 0.8f });
        AddChild(_snow = new Snowfall());
    }

    public override void Apply(SceneOptions scene, TreeShape shape, Godot.Environment environment)
    {
        float light = scene.Light, bright = Mathf.Pow(light, 1.2f), middle = shape.Height * 0.5f;
        _backdrop.SetShaderParameter("backdrop", scene.BackdropColor);
        _backdrop.SetShaderParameter("fill", 0.012f + 0.22f * bright);
        _softBox.SetShaderParameter("strength", 0.05f + 3.5f * bright);
        _key.LightEnergy = 1.25f * bright; _fill.LightEnergy = 1.1f * bright; _rim.LightEnergy = 3 * bright + 0.12f;
        _key.Visible = _fill.Visible = light > 0;
        Aim(_key, new Vector3(4.2f, 5.5f, 5)); Aim(_fill, new Vector3(-6, 1.5f, 5)); Aim(_rim, new Vector3(-3.5f, 4.5f, -6));

        var wall = scene.BackdropColor.SrgbToLinear();
        Color white = new(1, 1, 1), low = new(0.012f, 0.012f, 0.014f);
        SetAmbient(environment, low + white * 0.42f * bright, low + (white * 0.6f + wall) * 0.22f * bright, low + wall * 0.35f * bright);
        environment.BackgroundColor = Colors.Black;
        environment.SsrEnabled = Quality.Level != Quality.Levels.Low;
        environment.SsrMaxSteps = 48; environment.SsrFadeIn = 0.1f; environment.SsrFadeOut = 2; environment.SsrDepthTolerance = 0.12f;
        _snow.Set(scene.Snowfall, new Color(0.10f, 0.10f, 0.11f).Lerp(new Color(0.95f, 0.95f, 0.97f), Mathf.Sqrt(light)));
        PlaceProbe(new Vector3(0, Mathf.Clamp(middle, 0.5f, 2), 0), new Vector3(32, 20, 32), new Vector3(0, 9.9f, 0), true);
        Probe.CullMask = Layers.Scenery | BackdropLayer;
        Probe.ReflectionMask = ~BackdropLayer;

        void Aim(Node3D lamp, Vector3 from) => lamp.Transform = new Transform3D(Basis.LookingAt(-from), from + Vector3.Up * middle);
    }

    /// <summary>The lamps go around with the camera, as if the tree turned in front of it: every side is lit as well as the front.</summary>
    public override void Tick(float delta)
    {
        Reaching(_key, 22);
        if (GetViewport().GetCamera3D() is { } camera) _lamps.Rotation = new Vector3(0, Mathf.Atan2(camera.GlobalPosition.X, camera.GlobalPosition.Z), 0);
    }
}
