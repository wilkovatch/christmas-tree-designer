using System;
using Godot;

namespace ChristmasTree;

/// <summary>The place the tree is in, its light, its weather and the camera's effects. Its nodes stay on their default layer, <see cref="Layers.Scenery"/>.</summary>
public partial class Setting : StagePart
{
    private Godot.Environment _environment;
    private CameraAttributesPractical _lens;
    private WorldEnvironment _world;
    private Place _place;
    private SettingType _type;
    private Quality.Levels _quality;
    private float _blur, _height;
    /// <summary>What lies under the tree, which the place must have room for.</summary>
    public BaseItems Base { get; init; }

    protected override object[] Inputs(TreeDesign design) => new object[] { design.Scene, design.Base };

    protected override void Rebuild(TreeDesign design, TreeShape shape)
    {
        var scene = design.Scene;
        if (_place == null || _type != scene.Setting || _quality != Quality.Level)
        {
            Clear();
            _type = scene.Setting; _quality = Quality.Level;
            _environment = MakeEnvironment();
            _lens = new CameraAttributesPractical();
            AddChild(_world = new WorldEnvironment { Environment = _environment, CameraAttributes = _lens });
            AddChild(_place = _type switch { SettingType.Forest => new Forest(), SettingType.Studio => new Studio(), _ => new Room() });
        }
        _environment.TonemapExposure = scene.Exposure;
        _environment.GlowEnabled = scene.Bloom > 0;
        _environment.GlowIntensity = 1.6f * scene.Bloom;
        _blur = scene.Blur; _height = shape.Height;
        _place.Reach = Base.Reach;
        _place.Apply(scene, shape, _environment);
    }

    private static Godot.Environment MakeEnvironment()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            GlowHdrThreshold = 1, GlowHdrScale = 1.2f, GlowHdrLuminanceCap = 10, GlowBloom = 0, GlowStrength = 1.05f, GlowNormalized = true,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
            SsaoEnabled = Quality.Level != Quality.Levels.Low, SsaoRadius = 0.45f, SsaoIntensity = 2.2f, SsaoPower = 1.4f, SsaoLightAffect = 0.12f,
        };
        // a tight core and a wide, soft halo
        float[] levels = { 0.5f, 0.9f, 1f, 0.9f, 0.75f, 0.5f, 0.3f };
        for (int i = 0; i < levels.Length; i++) environment.SetGlowLevel(i, levels[i]);
        RenderingServer.CameraAttributesSetDofBlurQuality(RenderingServer.DofBlurQuality.High, true);
        RenderingServer.CameraAttributesSetDofBlurBokehShape(RenderingServer.DofBokehShape.Circle);
        return environment;
    }

    public override void _Process(double delta)
    {
        if (_place == null) return;
        _place.Tick((float)delta);
        var camera = GetViewport().GetCamera3D();
        _lens.DofBlurFarEnabled = _blur > 0.01f && camera != null;
        if (!_lens.DofBlurFarEnabled) return;
        // the tree stays sharp; the blur begins just behind it
        var eye = camera.GlobalPosition;
        var ahead = -camera.GlobalBasis.Z;
        float distance = Math.Max((-eye).Dot(ahead), (Vector3.Up * _height - eye).Dot(ahead));
        _lens.DofBlurFarDistance = distance + 0.8f;
        _lens.DofBlurFarTransition = 1.2f + 0.35f * distance;
        _lens.DofBlurAmount = 0.16f * _blur;
    }
}
