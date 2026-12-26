using System;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>
/// Takes the place of the interface while a picture is prepared: the picture as it will be, and its options beside it. The
/// mouse moves the camera as always; the view that was there before comes back at the end.
/// </summary>
public partial class PhotoMode : Control
{
    private const float Edge = 14;
    /// <summary>What the panel takes of the window's width.</summary>
    public static float PanelWidth => Inspector.RowWidth + 48;

    public PhotoOptions Options { get; }
    public Inspector Inspector { get; }
    public PhotoView View { get; }
    /// <summary>The place of the picture on the screen.</summary>
    public Rect2 Frame => _picture.GetRect();
    public Button Shutter { get; }

    private readonly OrbitCamera _camera;
    private readonly (float Yaw, float Pitch, float Zoom, float Target) _before;
    private readonly Glass _panel = new(12, 18);
    private readonly TextureRect _picture = new() { MouseFilter = MouseFilterEnum.Ignore, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize };
    private readonly TextureRect _squares = new() { MouseFilter = MouseFilterEnum.Ignore, StretchMode = TextureRect.StretchModeEnum.Tile, Texture = Squares() };
    private readonly ShaderMaterial _film = PhotoView.Develop(false);
    private readonly Label _pixels = Skin.Label("", 13, Skin.Muted);

    public PhotoMode(Stage stage, OrbitCamera camera, PhotoOptions options, Action shoot, Action close)
    {
        _camera = camera; Options = options;
        _before = (camera.Yaw, camera.Pitch, camera.Zoom, camera.Target);
        MouseFilter = MouseFilterEnum.Ignore;
        View = new PhotoView(stage, options, new(64, 64));
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var night = new ColorRect { Color = Skin.Night, MouseFilter = MouseFilterEnum.Ignore };
        night.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(night); AddChild(_squares); AddChild(_picture); AddChild(_panel);
        _picture.Material = _film;

        var rows = new VBoxContainer().Gap(6);
        _panel.AddChild(rows);
        var top = new HBoxContainer { CustomMinimumSize = new(0, 40) }.Gap(4);
        top.AddChild(Skin.Label(T("Photo"), 22, Skin.GoldBright, Skin.Serif).Fill());
        var reset = Skin.IconButton("reset", Tip(T("Back to the view and the effects from before"), "Home")); reset.Pressed += Reset;
        var leave = Skin.IconButton("close", Tip(T("Close"), "Esc")); leave.Pressed += close;
        top.AddChild(reset); top.AddChild(leave);
        rows.AddChild(top);
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        var margin = new MarginContainer().Fill();
        foreach (var (side, width) in new[] { ("right", 8), ("left", 4), ("bottom", 8) }) margin.AddThemeConstantOverride("margin_" + side, width);
        margin.AddChild(Inspector = new Inspector(typeof(PhotoOptions)));
        scroll.AddChild(margin); rows.AddChild(scroll);
        _pixels.HorizontalAlignment = HorizontalAlignment.Center;
        rows.AddChild(_pixels);
        rows.AddChild(Shutter = Skin.Button(T("Take the picture"), "photo", Skin.Primary, Tip(T("Save a picture"), "P")));
        Shutter.CustomMinimumSize = new(0, 42);
        Shutter.Pressed += shoot;

        Inspector.Bind(options);
        Inspector.Edited += (_, _) => { Options.Aim(_camera); Follow(); };
        Resized += Follow;
    }

    public override void _Ready()
    {
        // the picture is another view of the same world: the usual one behind it would only cost time
        GetViewport().Disable3D = true;
        _camera.IsHeld = true;
        View.Open();
        _picture.Texture = View.GetTexture();
        Follow();
    }

    public override void _ExitTree()
    {
        GetViewport().Disable3D = false;
        View.QueueFree();
        (_camera.IsHeld, _camera.HalfWidth) = (false, null);
        (_camera.Side, _camera.Lens, _camera.Roll) = (0, OrbitCamera.UsualLens, 0);
        _camera.Yaw += Mathf.Wrap(_before.Yaw - _camera.Yaw, -180, 180);
        (_camera.Pitch, _camera.Zoom, _camera.Target) = (_before.Pitch, _before.Zoom, _before.Target);
        _camera.Snap();
    }

    /// <summary>The view and the effects from the beginning; shape, size and background stay.</summary>
    public void Reset()
    {
        foreach (var (property, _) in DesignRules.OptionsOf(typeof(PhotoOptions)))
            if (property.Name is not (nameof(PhotoOptions.Shape) or nameof(PhotoOptions.Size) or nameof(PhotoOptions.Transparent) or nameof(PhotoOptions.Base)))
                property.SetValue(Options, property.GetValue(Options.Start));
        Refresh();
    }

    /// <summary>For options that were changed elsewhere.</summary>
    public void Refresh() { Options.Aim(_camera); Follow(); Inspector.Refresh(); }

    // the mouse and the wheel move the camera; the options follow it
    public override void _Process(double delta)
    {
        if (!Options.Read(_camera)) return;
        View.Apply();
        Inspector.Refresh();
    }

    /// <summary>Shows the options as they are now, in the largest frame of their shape beside the panel.</summary>
    private void Follow()
    {
        if (!IsInsideTree()) return;
        float left = PanelWidth + 2 * Edge;
        _panel.Position = new(Edge, Edge); _panel.Size = new(PanelWidth, Size.Y - 2 * Edge);
        var room = new Rect2(left, Edge, Math.Max(Size.X - left - Edge, 50), Math.Max(Size.Y - 2 * Edge, 50));
        float ratio = Options.Ratio(GetWindow().Size);
        var size = (room.Size.X / room.Size.Y > ratio ? new Vector2(room.Size.Y * ratio, room.Size.Y) : new Vector2(room.Size.X, room.Size.X / ratio)).Floor();
        _picture.Position = _squares.Position = (room.GetCenter() - size / 2).Floor();
        _picture.Size = _squares.Size = size;
        _squares.Visible = Options.Transparent;
        _camera.HalfWidth = size.X / 2;
        // as sharp as the screen
        View.Size = (Vector2I)(size * GetViewportTransform().Scale).Round().Max(new Vector2(16, 16));
        View.Scaling3DScale = Quality.ScaleFor(View.Size);
        View.Apply();
        Options.Grade(_film);
        var pixels = Options.Pixels(GetWindow().Size);
        _pixels.Text = $"{pixels.X} × {pixels.Y}";
    }

    // the usual sign for "nothing here"
    private static ImageTexture Squares()
    {
        const int side = 12;
        var image = Image.CreateEmpty(2 * side, 2 * side, false, Image.Format.Rgb8);
        image.Fill(new Color(0.36f, 0.37f, 0.39f));
        image.FillRect(new(0, 0, side, side), new Color(0.44f, 0.45f, 0.47f)); image.FillRect(new(side, side, side, side), new Color(0.44f, 0.45f, 0.47f));
        return ImageTexture.CreateFromImage(image);
    }
}
