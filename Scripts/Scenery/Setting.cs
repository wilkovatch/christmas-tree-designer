using System;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>The place the tree is in, its light, its weather and the camera's effects. Its nodes stay on their default layer, <see cref="Layers.Scenery"/>; its lamps are on <see cref="Layers.Lamps"/> too.</summary>
public partial class Setting : StagePart
{
    private Godot.Environment _environment;
    private CameraAttributesPractical _lens;
    private WorldEnvironment _world;
    private Place _place;
    private SettingType _type;
    private Quality.Levels _quality;
    private float _blur, _height, _bloom;
    /// <summary>Those of pictures, which can stand farther away than the one of the window.</summary>
    public System.Collections.Generic.List<Camera3D> OtherCameras { get; } = new();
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
            foreach (var node in _place.FindChildren("*", "", true, false)) if (node is Light3D or ReflectionProbe) ((VisualInstance3D)node).Layers |= Layers.Lamps;
        }
        _environment.TonemapExposure = scene.Exposure;
        Glow(_environment, _bloom = scene.Bloom);
        _blur = Quality.IsLite ? 0 : scene.Blur; _height = shape.Height;
        _place.Reach = Base.Reach;
        _place.Apply(scene, shape, _environment);
    }

    // a tight core and a wide, soft halo: each level is twice as wide as the one before
    private static readonly float[] GlowLevels = [0.5f, 0.9f, 1, 0.9f, 0.75f, 0.5f, 0.3f];

    /// <summary>
    /// The glow of the lights. It is measured in pixels: a picture with "scale" times as many in a row needs it that much wider to
    /// look the same.
    /// </summary>
    public static void Glow(Godot.Environment environment, float bloom, float scale = 1)
    {
        float shift = Mathf.Log(scale) / Mathf.Log(2), sum = 0;
        for (int i = 0; i < GlowLevels.Length; i++)
        {
            float from = i - shift, level = Mathf.Lerp(Level(Mathf.FloorToInt(from)), Level(Mathf.FloorToInt(from) + 1), from - Mathf.Floor(from));
            environment.SetGlowLevel(i, level);
            sum += level;
        }
        // Godot divides by the sum: without what is wider than its widest level the rest would shine brighter. And the more pixels
        // a small bulb has, the more of its light glows (measured: pictures of all sizes are now as bright as the preview)
        float share = Math.Min(sum / GlowLevels.Sum(), 1) * Mathf.Pow(Math.Max(scale, 1), -0.3f);
        environment.GlowEnabled = bloom > 0;
        environment.GlowIntensity = 1.6f * bloom * share;

        static float Level(int i) => i >= 0 && i < GlowLevels.Length ? GlowLevels[i] : 0;
    }

    /// <summary>The window is drawn with only a part of its pixels: the glow stays as wide as it was.</summary>
    public void Sharpen(float scale) { if (_environment != null) Glow(_environment, _bloom, scale); }

    /// <summary>The light and the effects of now, for a camera that changes them.</summary>
    public Godot.Environment EnvironmentCopy() => (Godot.Environment)_environment.Duplicate();

    private static Godot.Environment MakeEnvironment()
    {
        var environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            TonemapMode = Godot.Environment.ToneMapper.Agx,
            GlowHdrThreshold = 1, GlowHdrScale = 1.2f, GlowHdrLuminanceCap = 10, GlowBloom = 0, GlowStrength = 1.05f, GlowNormalized = true,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Additive,
            SsaoEnabled = Quality.Level > Quality.Levels.Low, SsaoRadius = 0.45f, SsaoIntensity = 2.2f, SsaoPower = 1.4f, SsaoLightAffect = 0.12f,
        };
        RenderingServer.CameraAttributesSetDofBlurQuality(Quality.SoftLamps ? RenderingServer.DofBlurQuality.High : RenderingServer.DofBlurQuality.Low, true);
        RenderingServer.CameraAttributesSetDofBlurBokehShape(RenderingServer.DofBokehShape.Circle);
        return environment;
    }

    public override void _Process(double delta)
    {
        if (_place == null) return;
        var camera = GetViewport().GetCamera3D();
        _place.Farthest = camera?.GlobalPosition.Length() ?? 0;
        foreach (var other in OtherCameras) _place.Farthest = Math.Max(_place.Farthest, other.GlobalPosition.Length());
        _place.Tick((float)delta);
        if (camera != null) Focus(_lens, camera, _height, _blur, GetViewport().Scaling3DScale);
    }

    /// <summary>Blurs what is behind a tree of some height. Like the glow it is measured in pixels.</summary>
    public static void Focus(CameraAttributesPractical lens, Camera3D camera, float height, float blur, float scale = 1)
    {
        lens.DofBlurFarEnabled = blur > 0.01f;
        if (!lens.DofBlurFarEnabled) return;
        // the tree stays sharp; the blur begins just behind it
        var eye = camera.GlobalPosition;
        var ahead = -camera.GlobalBasis.Z;
        float distance = Math.Max((-eye).Dot(ahead), (Vector3.Up * height - eye).Dot(ahead));
        lens.DofBlurFarDistance = distance + 0.8f;
        lens.DofBlurFarTransition = 1.2f + 0.35f * distance;
        lens.DofBlurAmount = 0.16f * blur * scale;
    }
}
