using Godot;

namespace ChristmasTree;

/// <summary>
/// A second view of the stage's world with the options of a picture: its own camera, lens and effects, and without the room
/// when the background is transparent. The photo mode shows it, and the picture is taken with one of the full size. What it
/// draws still has to go through the shader of <see cref="Develop"/>.
/// </summary>
public partial class PhotoView : SubViewport
{
    public OrbitCamera Camera { get; } = new() { Current = true, Name = "Camera" };

    private readonly Stage _stage;
    private readonly PhotoOptions _options;
    private readonly CameraAttributesPractical _lens = new();
    private Godot.Environment _environment;
    private bool _alone;

    public PhotoView(Stage stage, PhotoOptions options, Vector2I size)
    {
        _stage = stage; _options = options;
        Size = size; RenderTargetUpdateMode = UpdateMode.Always;
        Camera.Attributes = _lens;
        AddChild(Camera);
    }

    /// <summary>Puts it into the world of the stage, already looking the way the options say.</summary>
    public void Open()
    {
        _stage.AddChild(this);
        _stage.Rebuilt += Renew;
        _stage.Setting.OtherCameras.Add(Camera);
        Renew();
        Camera.Snap();
    }

    public override void _ExitTree() { _stage.Rebuilt -= Renew; _stage.Setting.OtherCameras.Remove(Camera); }

    /// <summary>Starts again from the light of the place, after the design has changed.</summary>
    private void Renew()
    {
        _environment = null;
        Msaa3D = _stage.GetViewport().Msaa3D;
        PositionalShadowAtlasSize = _stage.GetViewport().PositionalShadowAtlasSize;
        Photographer.Frame(Camera, _stage.Design);
        Apply();
    }

    // how much larger than on the screen everything is
    private float Scale => Size.Y / (float)_stage.GetWindow().Size.Y;

    /// <summary>Follows the options.</summary>
    public void Apply()
    {
        _options.Aim(Camera);
        bool alone = _options.Transparent;
        if (_environment == null || alone != _alone) Camera.Environment = _environment = _stage.Setting.EnvironmentCopy();
        _alone = alone;
        _environment.TonemapExposure = _options.Exposure;
        Setting.Glow(_environment, _options.Bloom, Scale);
        TransparentBg = alone;
        Camera.CullMask = alone ? Layers.Tree | Layers.Lamps | (_options.Base ? Layers.Base : 0) : 0xFFFFF & ~Layers.Ghost;
        if (!alone) return;
        // no sky, no haze and no reflections of a floor that is not there
        _environment.BackgroundMode = Godot.Environment.BGMode.Color;
        _environment.BackgroundColor = Colors.Black;
        _environment.FogEnabled = _environment.SsrEnabled = false;
    }

    public override void _Process(double delta) => Setting.Focus(_lens, Camera, _stage.Shape.Height, _options.Transparent ? 0 : _options.Blur, Scale);

    /// <summary>The material that finishes the picture, on the screen or for the file.</summary>
    public static ShaderMaterial Develop(bool forFile) => new() { Shader = GD.Load<Shader>(forFile ? "res://Shaders/photo_file.gdshader" : "res://Shaders/photo_preview.gdshader") };
}
