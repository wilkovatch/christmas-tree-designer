using System;
using System.IO;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>The interface around the tree: the panel, the bars, the dialogs, the keys, and what they do.</summary>
public partial class Hud : Control
{
    private const float Edge = 14;

    public Session Session { get; }
    public Overlay Overlay { get; } = new();
    public DesignPanel Panel { get; private set; }
    public HangTool Hang { get; private set; }
    public Toasts Toasts { get; } = new();

    private readonly Stage _stage;
    private readonly OrbitCamera _camera;
    private readonly Settings _settings;
    /// <summary>Whether the settings may be written.</summary>
    private readonly bool _keeps;
    private readonly Control _shown = new() { MouseFilter = MouseFilterEnum.Ignore };
    private Toolbar _bar;
    private Glass _hint;
    private float _light = 0.36f, _turntable = 6;
    private bool _busy;

    public Hud(Session session, Stage stage, OrbitCamera camera, Settings settings, bool keepsSettings)
    {
        Session = session; _stage = stage; _camera = camera; _settings = settings; _keeps = keepsSettings;
        Theme = Skin.Theme; MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _shown.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_shown);
        AddChild(Hang = new HangTool(Session, _stage, _camera));
        _shown.AddChild(Panel = new DesignPanel(Session, Hang));
        _bar = new Toolbar(Session, this);
        _shown.AddChild(_bar.Left); _shown.AddChild(_bar.Right);
        _hint = new Glass(10, 12, 0.82f) { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _hint.AddChild(Skin.Label("  Click to hang    ·    Drag an ornament to move it    ·    Right-click to take it off    ·    Esc when done  ", 14));
        _shown.AddChild(_hint);
        AddChild(Toasts);
        AddChild(Overlay);

        Hang.Switched += () => { _hint.Visible = Hang.On; Arrange(); };
        Hang.Said += text => Toasts.Show(text, "hang", isProblem: true);
        Panel.Toggled += () => { Arrange(); Keep(); };
        Session.Changed += _ => Remember();
        Remember();
        if (!_settings.PanelOpen) Panel.Toggle();
        GetWindow().FilesDropped += OnFilesDropped;
        foreach (var part in new Control[] { _bar.Left, _bar.Right, _hint, Toasts }) part.MinimumSizeChanged += Arrange;
        Resized += Arrange;
        Arrange();
    }

    // what lights out and the turntable key go back to: not the values that a slider passes on its way to zero
    private void Remember()
    {
        if (Session.IsDragging) return;
        var scene = Session.Design.Scene;
        if (scene.Light > 0) _light = scene.Light;
        if (scene.Turntable != 0) _turntable = scene.Turntable;
    }

    public override void _ExitTree() => GetWindow().FilesDropped -= OnFilesDropped;

    /// <summary>Puts the bars around the free part of the window and tells the camera how much of it is covered.</summary>
    private void Arrange()
    {
        float panel = Panel.IsOpen ? DesignPanel.OpenWidth : DesignPanel.ClosedWidth, left = panel + 2 * Edge;
        Put(Panel, new(Edge, Edge), new(panel, Size.Y - 2 * Edge));
        var bar = _bar.Left.GetCombinedMinimumSize();
        Put(_bar.Left, new(left, Edge), bar);
        var right = _bar.Right.GetCombinedMinimumSize();
        // under the other bar where the window is too narrow for both
        float rightX = Size.X - Edge - right.X;
        Put(_bar.Right, new(rightX, rightX < left + bar.X + 8 ? 2 * Edge + bar.Y : Edge), right);
        var hint = _hint.GetCombinedMinimumSize();
        Put(_hint, new(left + (Size.X - left - hint.X) / 2, Size.Y - Edge - hint.Y), hint);
        float bottom = _hint.Visible ? hint.Y + 2 * Edge : Edge + 8;
        Put(Toasts, new(left, Size.Y - bottom - 260), new(Size.X - left - Edge, 260));
        _camera.Covered = _shown.Visible ? (panel + Edge) / Math.Max(Size.X, 1) : 0;

        static void Put(Control control, Vector2 at, Vector2 size) { control.Position = at; control.Size = size; }
    }

    // --- mouse and keys ---

    public override void _Input(InputEvent input)
    {
        // a click anywhere else ends typing
        if (input is InputEventMouseButton { Pressed: true } button && GetViewport().GuiGetFocusOwner() is { } field && !field.GetGlobalRect().HasPoint(button.Position)) field.ReleaseFocus();
        if (input is InputEventKey { Pressed: true, Keycode: Key.Escape } && Overlay.CloseTop()) GetViewport().SetInputAsHandled();
    }

    public override void _UnhandledKeyInput(InputEvent input)
    {
        // saving also takes what is still being typed
        if (input is InputEventKey { Pressed: true, Keycode: Key.S, CtrlPressed: true } && !Overlay.IsOpen && GetViewport().GuiGetFocusOwner() is LineEdit typed) typed.ReleaseFocus();
        if (input is not InputEventKey { Pressed: true } key || GetViewport().GuiGetFocusOwner() is LineEdit || Overlay.IsOpen) return;
        bool ctrl = key.CtrlPressed || key.MetaPressed;
        if (key.AltPressed || key.Echo && !(ctrl && key.Keycode is Key.Z or Key.Y)) return;
        Action act = (ctrl, key.Keycode) switch
        {
            (true, Key.Z) => key.ShiftPressed ? Session.Redo : Session.Undo,
            (true, Key.Y) => Session.Redo,
            (true, Key.S) => Save,
            (true, Key.O) => ShowOpen,
            (true, Key.C) => Copy,
            (true, Key.V) => Paste,
            (false, Key.Tab) => TogglePanel,
            (false, Key.H) => ToggleAll,
            (false, Key.L) => LightsOut,
            (false, Key.R) => Surprise,
            (false, Key.P) => TakePhoto,
            (false, Key.Space) => Turntable,
            (false, Key.Home) => _camera.Reset,
            (false, Key.F1) => ShowHelp,
            (false, Key.F11) => FullScreen,
            (false, Key.Escape) => Leave,
            _ => null,
        };
        if (act == null) return;
        act();
        GetViewport().SetInputAsHandled();
    }

    private void Leave() { if (!_shown.Visible) ToggleAll(); else Hang.Turn(false); }
    private void TogglePanel() { if (_shown.Visible) Panel.Toggle(); else ToggleAll(); }

    private void ToggleAll()
    {
        _shown.Visible = !_shown.Visible;
        if (!_shown.Visible) Hang.Turn(false);
        Arrange();
    }

    private static void FullScreen()
    {
        if (SessionWindow.Active) return;
        bool full = DisplayServer.WindowGetMode() is DisplayServer.WindowMode.Fullscreen or DisplayServer.WindowMode.ExclusiveFullscreen;
        DisplayServer.WindowSetMode(full ? DisplayServer.WindowMode.Maximized : DisplayServer.WindowMode.Fullscreen);
    }

    // --- the design ---

    public void Surprise()
    {
        Session.Load(RandomDesign.Make(Random.Shared.Next(1, 1000000)));
        Toasts.Show(Session.Design.Name, "surprise");
    }

    public void LightsOut()
    {
        var scene = Session.Design.Scene;
        scene.Light = scene.Light > 0 ? 0 : _light;
        Session.Edited();
    }

    public void Turntable()
    {
        var scene = Session.Design.Scene;
        scene.Turntable = scene.Turntable != 0 ? 0 : _turntable;
        Session.Edited();
    }

    public void Copy() { DisplayServer.ClipboardSet(Session.Design.ToJson(true)); Toasts.Show("The design is on the clipboard as text", "copy"); }
    public void Paste() => Accept(DisplayServer.ClipboardGet(), "Pasted", "Nothing pasted");

    /// <summary>Loads a design from text, or says why not and changes nothing.</summary>
    public bool Accept(string text, string done, string failed)
    {
        bool ok = DesignFiles.TryParse(text, out var design, out string problem);
        if (ok) { Session.Load(design); Toasts.Show($"{done}: {design.Name}"); }
        else Toasts.Show($"{failed}: {char.ToLowerInvariant(problem[0])}{problem[1..]}", "close", isProblem: true);
        return ok;
    }

    private void OnFilesDropped(string[] files)
    {
        try { Accept(File.ReadAllText(files[0]), "Opened", "Not opened"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Toasts.Show("Not opened: " + e.Message, "close", isProblem: true); }
    }

    // --- dialogs ---

    public void ShowPresets()
    {
        var cards = Presets.All.Append(Presets.BareTree).Select(preset => Card(preset.Name, preset.About, Dialogs.PictureOf(preset), preset.Design(), () => Session.Load(preset.Design()))).ToList();
        ShowCards("Presets", "Undo brings your own design back", cards, 8);

        PictureCard Card(string name, string about, Texture2D picture, TreeDesign design, Action load)
        {
            var card = new PictureCard(name, about, picture, design);
            card.Pressed += () => { Overlay.CloseTop(); load(); };
            return card;
        }
    }

    private void ShowCards(string title, string subtitle, System.Collections.Generic.IReadOnlyList<Control> cards, int columns)
    {
        columns = Math.Clamp((int)((Size.X - 110) / (PictureCard.Width + 10)), 3, columns);
        Overlay.ShowDialog(Dialogs.Make(title, Dialogs.Grid(cards, columns, Size.Y - 190), () => Overlay.CloseTop(), subtitle));
    }

    public void ShowOpen()
    {
        var files = DesignFiles.List();
        if (files.Count == 0)
        {
            var empty = Skin.Label("Nothing saved yet. Save a design with Ctrl+S and it will be here.", 14, Skin.Muted);
            empty.CustomMinimumSize = new(460, 60);
            Overlay.ShowDialog(Dialogs.Make("Open", empty, () => Overlay.CloseTop()));
            return;
        }
        ShowCards("Open", null, files.Select(SavedCard).ToList(), 7);
    }

    private Control SavedCard(string file)
    {
        bool ok = DesignFiles.TryLoad(file, out var design, out string problem);
        string name = Path.GetFileNameWithoutExtension(file);
        var card = new PictureCard(name, ok ? File.GetLastWriteTime(file).ToString("d MMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture) : problem, Dialogs.ReadPicture(DesignFiles.PictureOf(file)), design ?? new());
        card.Pressed += () =>
        {
            if (!ok) { Toasts.Show($"Not opened: {char.ToLowerInvariant(problem[0])}{problem[1..]}", "close", isProblem: true); return; }
            Overlay.CloseTop();
            Session.Load(design, file);
        };
        var trash = Skin.IconButton("trash", "Delete", 28);
        trash.SetAnchorsPreset(LayoutPreset.TopRight);
        (trash.OffsetLeft, trash.OffsetTop, trash.OffsetRight, trash.OffsetBottom) = (-38, 10, -10, 38);
        trash.AddThemeStyleboxOverride("normal", Skin.Box(new(0, 0, 0, 0.5f), 8, 5, 4));
        trash.Pressed += () => Confirm(card, trash, () => Delete(file, name));
        card.AddChild(trash);
        return card;
    }

    // asks on the card itself: covers its picture with the question
    private static void Confirm(Control card, Button trash, Action yes)
    {
        trash.Hide();
        var ask = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        ask.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ask.AddThemeStyleboxOverride("panel", Skin.Box(new(0.08f, 0.06f, 0.06f, 0.93f), 11, 12, 12));
        var rows = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center }.Gap(8);
        var question = Skin.Label("Delete it for good?");
        question.HorizontalAlignment = HorizontalAlignment.Center;
        rows.AddChild(question);
        var delete = Skin.Button("Delete"); delete.AddThemeColorOverride("font_color", Skin.Danger); delete.Pressed += yes;
        var keep = Skin.Button("Keep"); keep.Pressed += () => { ask.QueueFree(); trash.Show(); };
        rows.AddChild(delete); rows.AddChild(keep);
        ask.AddChild(rows);
        card.AddChild(ask);
    }

    private void Delete(string file, string name)
    {
        try { DesignFiles.Delete(file); Session.Forget(file); Toasts.Show($"Deleted {name}", "trash"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Toasts.Show("Not deleted: " + e.Message, "close", isProblem: true); }
        Overlay.CloseTop();
        if (DesignFiles.List().Count > 0) ShowOpen();
    }

    /// <summary>Saves over the design's own file, or asks for a name.</summary>
    public void Save() { if (Session.File != null && Session.File == DesignFiles.PathOf(Session.Design.Name)) Write(); else ShowSave(); }

    public void ShowSave()
    {
        var body = new VBoxContainer { CustomMinimumSize = new(420, 0) }.Gap(10);
        var name = new LineEdit { Text = Session.Design.Name, MaxLength = 60, CustomMinimumSize = new(0, 38), PlaceholderText = "Name", ContextMenuEnabled = false };
        name.AddThemeFontSizeOverride("font_size", 16);
        body.AddChild(name);
        var row = new HBoxContainer { CustomMinimumSize = new(0, 36) };
        var note = Skin.Label("", 13, Skin.Muted).Fill();
        var save = Skin.Button("Save", "save", Skin.Primary);
        row.AddChild(note); row.AddChild(save);
        body.AddChild(row);
        void Check()
        {
            save.Disabled = name.Text.Trim() == "";
            note.Text = !save.Disabled && File.Exists(DesignFiles.PathOf(name.Text.Trim())) ? "Replaces the saved design of this name" : "";
        }
        void Go()
        {
            if (name.Text.Trim() == "") return;
            Session.Design.Name = name.Text.Trim();
            Overlay.CloseTop();
            Session.Edited();
            Write();
        }
        name.TextChanged += _ => Check();
        name.TextSubmitted += _ => Go();
        save.Pressed += Go;
        Check();
        Overlay.ShowDialog(Dialogs.Make("Save", body, () => Overlay.CloseTop()));
        if (!SessionWindow.Active) { name.GrabFocus(); name.SelectAll(); }
    }

    private async void Write()
    {
        string file;
        try { file = DesignFiles.Save(Session.Design); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Toasts.Show("Not saved: " + e.Message, "close", isProblem: true); return; }
        Session.Saved(file);
        Toasts.Show($"Saved {Session.Design.Name}", "save");
        // the picture for the list, from the front
        var front = new OrbitCamera();
        using var image = await Photographer.Take(_stage, front, DesignFiles.ThumbnailSize, 2);
        front.Free();
        image.SavePng(DesignFiles.PictureOf(file));
    }

    public async void TakePhoto()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            using var image = await Photographer.Take(_stage, _camera, Photographer.PhotoSize(GetWindow().Size));
            string path = Photographer.Save(image, Session.Design.Name);
            Toasts.Show($"Saved in Pictures, Christmas trees: {Path.GetFileName(path)}", "photo", "Show", () => OS.ShellShowInFileManager(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Toasts.Show("No picture: " + e.Message, "close", isProblem: true); }
        finally { _busy = false; }
    }

    public void ShowHelp() => Overlay.ShowDialog(Dialogs.Make("Mouse and keys", Dialogs.Help(), () => Overlay.CloseTop()));

    public void ShowQuality()
    {
        var list = new VBoxContainer { CustomMinimumSize = new(250, 0) }.Gap(1);
        foreach (var (level, about) in new[] { (Quality.Levels.Low, "Low: fast on any computer"), (Quality.Levels.Medium, "Medium"), (Quality.Levels.High, "High: every needle and light") })
        {
            var item = Skin.Button(about, null, Skin.Item);
            item.Alignment = HorizontalAlignment.Left; item.CustomMinimumSize = new(0, 30); item.ToggleMode = true; item.SetPressedNoSignal(level == Quality.Level);
            item.Pressed += () => { Overlay.CloseTop(); Quality.Set(level); Keep(); };
            list.AddChild(item);
        }
        Overlay.ShowPopover(_bar.Quality, list, 6);
    }

    /// <summary>The first time, says what the mouse does.</summary>
    public void Welcome()
    {
        if (_settings.SeenHint) return;
        Toasts.Show("Drag to turn the tree, wheel to come closer. F1 shows all the keys.", "help", "Got it", () => { });
        _settings.SeenHint = true;
        Keep();
    }

    private void Keep()
    {
        _settings.PanelOpen = Panel.IsOpen; _settings.Quality = Quality.Level;
        if (_keeps) DesignFiles.SaveSettings(_settings);
    }
}
