using System;
using System.IO;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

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
    /// <summary>The tutorials: the first steps, and the lessons about the options.</summary>
    public Tour Tour { get; private set; }
    public Toolbar Bar => _bar;
    /// <summary>The part of the window beside the panel and under the bars.</summary>
    public Rect2 Free { get; private set; }
    /// <summary>The photo mode while it is open, otherwise null.</summary>
    public PhotoMode Photo { get; private set; }
    /// <summary>The user wants another language. This interface has to be made again for that.</summary>
    public event Action<Language> LanguagePicked;

    private readonly Stage _stage;
    private readonly OrbitCamera _camera;
    private readonly Settings _settings;
    /// <summary>Whether the settings may be written.</summary>
    private readonly bool _keeps;
    private readonly Control _shown = new() { MouseFilter = MouseFilterEnum.Ignore };
    private Toolbar _bar;
    private Glass _hint;
    private Label _hintText;
    private Glass _slow;
    private readonly HangBrush _brush = new();
    private float _light = 0.36f, _turntable = 6;
    private bool _busy, _wasShown, _slowLater;
    // work that goes on when the interface is made again in another language: the one that is there at its end tells the result
    private static Hud _latest;
    private static bool _exports;
    private Button _export;
    private PhotoOptions _photo = new();
    private ModelOptions _model = new();

    public Hud(Session session, Stage stage, OrbitCamera camera, Settings settings, bool keepsSettings)
    {
        Session = session; _stage = stage; _camera = camera; _settings = settings; _keeps = keepsSettings;
        Theme = Skin.Theme; MouseFilter = MouseFilterEnum.Ignore; TextureFilter = TextureFilterEnum.LinearWithMipmaps;
    }

    public override void _Ready()
    {
        _latest = this;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Session.Listen(this, replaced => { if (!replaced || Photo == null) return; _photo.Follow(Session.Design.Scene); Photo.Refresh(); });
        _shown.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_shown);
        AddChild(Hang = new HangTool(Session, _stage, _camera, _brush));
        _shown.AddChild(Panel = new DesignPanel(Session, Hang));
        _bar = new Toolbar(Session, this);
        _shown.AddChild(_bar.Left); _shown.AddChild(_bar.Right);
        _hint = new Glass(10, 12, 0.82f) { MouseFilter = MouseFilterEnum.Ignore, Visible = false };
        _hint.AddChild(_hintText = Skin.Label("", 14));
        _hintText.HorizontalAlignment = HorizontalAlignment.Center;
        _shown.AddChild(_hint);
        AddChild(Toasts);
        AddChild(Tour = new Tour(this, Session, _camera));
        AddChild(Overlay);

        Hang.Switched += Arrange;
        Tour.Changed += Arrange;
        Tour.Ended += () => { Arrange(); if (_slowLater) SaySlow(); };
        Hang.Said += text => Toasts.Show(text, "hang", isProblem: true);
        Panel.Toggled += () => { Arrange(); Keep(); };
        Session.Listen(this, _ => Remember());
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
        float panel = Photo != null ? PhotoMode.PanelWidth : Panel.IsOpen ? DesignPanel.OpenWidth : DesignPanel.ClosedWidth, left = panel + 2 * Edge;
        Put(Panel, new(Edge, Edge), new(panel, Size.Y - 2 * Edge));
        var bar = _bar.Left.GetCombinedMinimumSize();
        Put(_bar.Left, new(left, Edge), bar);
        var right = _bar.Right.GetCombinedMinimumSize();
        // under the other bar where the window is too narrow for both
        float rightX = Size.X - Edge - right.X;
        Put(_bar.Right, new(rightX, rightX < left + bar.X + 8 ? 2 * Edge + bar.Y : Edge), right);
        // the tour says itself what to do
        _hint.Visible = Hang.On && !Tour.IsRunning;
        string[] hints = [T("Click to hang"), T("Drag an ornament to move it"), T("Right-click to take it off"), F("{0} when done", Keys("Esc"))];
        const string between = "    ·    ";
        string line = string.Join(between, hints);
        _hintText.Text = Skin.WidthOf(line) + 60 < Size.X - left ? $"  {line}  " : $"{hints[0]}{between}{hints[1]}\n{hints[2]}{between}{hints[3]}";
        var hint = _hint.GetCombinedMinimumSize();
        Put(_hint, new(left + (Size.X - left - hint.X) / 2, Size.Y - Edge - hint.Y), hint);
        float top = Photo != null ? Edge : Math.Max(_bar.Left.GetRect().End.Y, _bar.Right.GetRect().End.Y) + 14;
        if (IsInstanceValid(_welcome))
        {
            var welcome = _welcome.GetCombinedMinimumSize();
            Put(_welcome, new(Math.Clamp(_bar.Help.GetGlobalRect().GetCenter().X - welcome.X / 2, left, Math.Max(Size.X - Edge - welcome.X, left)), top - 6), welcome);
            // one thing at a time
            _welcome.Visible = !IsInstanceValid(_slow);
        }
        if (IsInstanceValid(_slow))
        {
            // under the button it is about
            var slow = _slow.GetCombinedMinimumSize(); float middle = _bar.Quality.GetGlobalRect().GetCenter().X;
            Put(_slow, new(Math.Min(middle - slow.X / 2, Size.X - Edge - slow.X), _bar.Right.Position.Y + right.Y + 8), slow);
        }
        float bottom = _hint.Visible ? hint.Y + 2 * Edge : Edge + 8;
        bottom = Math.Max(bottom, Tour.Room);
        Put(Toasts, new(left, Size.Y - bottom - 260), new(Size.X - left - Edge, 260));
        Free = new(left, top, Size.X - Edge - left, Size.Y - Edge - top);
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
        if (key.Keycode == Key.Escape && Tour.IsShown) { if (Tour.State.Lesson != null && Hang.On) Hang.Turn(false); else Tour.Stop(); GetViewport().SetInputAsHandled(); return; }
        Action act = Photo != null ? (ctrl, key.Keycode) switch
        {
            (false, Key.P or Key.Enter or Key.KpEnter) => TakePhoto,
            (false, Key.Home) => Photo.Reset,
            (false, Key.F1) => ShowHelp,
            (false, Key.F11) => FullScreen,
            (false, Key.Escape) => ClosePhoto,
            _ => null,
        }
        : (ctrl, key.Keycode) switch
        {
            (true, Key.Z) => key.ShiftPressed ? Session.Redo : Session.Undo,
            (true, Key.Y) => Session.Redo,
            (true, Key.S) => Save,
            (true, Key.O) => ShowOpen,
            (true, Key.E) => ShowExport,
            (true, Key.C) => Copy,
            (true, Key.V) => Paste,
            (false, Key.Tab) => TogglePanel,
            (false, Key.H) => ToggleAll,
            (false, Key.L) => LightsOut,
            (false, Key.R) => Surprise,
            (false, Key.P) => key.ShiftPressed ? TakePhoto : OpenPhoto,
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

    public void Copy() { DisplayServer.ClipboardSet(Session.Design.ToJson(true)); Toasts.Show(T("The design is on the clipboard as text"), "copy"); }
    public void Paste() => Accept(DisplayServer.ClipboardGet(), pasted: true);

    /// <summary>Loads a design from text, or says why not and changes nothing.</summary>
    public bool Accept(string text, bool pasted)
    {
        Tour.StopDemo(); // nothing was pressed in the window
        bool ok = DesignFiles.TryParse(text, out var design, out string problem);
        if (ok) { Session.Load(design); Toasts.Show(pasted ? F("Pasted: {0}", design.Name) : F("Opened: {0}", design.Name)); }
        else Toasts.Show(pasted ? F("Nothing pasted. {0}", problem) : F("Not opened. {0}", problem), "close", isProblem: true);
        return ok;
    }

    private void OnFilesDropped(string[] files) => Open(files[0]);

    public void Open(string file)
    {
        try { Accept(File.ReadAllText(file), pasted: false); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Toasts.Show(F("Not opened. {0}", DesignFiles.Reason(e)), "close", isProblem: true); }
    }

    // --- dialogs ---

    public void ShowPresets()
    {
        var cards = Presets.All.Append(Presets.BareTree).Select(preset => Card(preset.Title, preset.Description, Dialogs.PictureOf(preset), preset.Design(), () => Session.Load(preset.Design()))).ToList();
        ShowCards(T("Presets"), T("Undo brings your own design back"), cards, 8);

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
            var empty = Skin.Label(F("Nothing saved yet. Save a design with {0} and it will be here.", Keys("Ctrl+S")), 14, Skin.Muted);
            empty.CustomMinimumSize = new(460, 60);
            Overlay.ShowDialog(Dialogs.Make(T("Open"), empty, () => Overlay.CloseTop()));
            return;
        }
        ShowCards(T("Open"), null, files.Select(SavedCard).ToList(), 7);
    }

    private Control SavedCard(string file)
    {
        bool ok = DesignFiles.TryLoad(file, out var design, out string problem);
        string name = Path.GetFileNameWithoutExtension(file);
        var card = new PictureCard(name, ok ? File.GetLastWriteTime(file).ToString(T("d MMM yyyy, HH:mm", "date"), Culture) : problem, Dialogs.ReadPicture(DesignFiles.PictureOf(file)), design ?? new());
        if (!ok) card.TooltipText = problem;
        card.Pressed += () =>
        {
            if (!ok) { Toasts.Show(F("Not opened. {0}", problem), "close", isProblem: true); return; }
            Overlay.CloseTop();
            Session.Load(design, file);
        };
        var trash = Skin.IconButton("trash", T("Delete"), 28);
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
        var question = Skin.Label(T("Delete it for good?"));
        question.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        question.HorizontalAlignment = HorizontalAlignment.Center;
        rows.AddChild(question);
        var delete = Skin.Button(T("Delete")); delete.AddThemeColorOverride("font_color", Skin.Danger); delete.Pressed += yes;
        var keep = Skin.Button(T("Keep")); keep.Pressed += () => { ask.QueueFree(); trash.Show(); };
        rows.AddChild(delete); rows.AddChild(keep);
        ask.AddChild(rows);
        card.AddChild(ask);
    }

    private void Delete(string file, string name)
    {
        try { DesignFiles.Delete(file); Session.Forget(file); Toasts.Show(F("Deleted {0}", name), "trash"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Toasts.Show(F("Not deleted. {0}", DesignFiles.Reason(e)), "close", isProblem: true); }
        Overlay.CloseTop();
        if (DesignFiles.List().Count > 0) ShowOpen();
    }

    /// <summary>Saves over the design's own file, or asks for a name.</summary>
    public void Save() { if (Session.File != null && Session.File == DesignFiles.PathOf(Session.Design.Name)) Write(); else ShowSave(); }

    public void ShowSave()
    {
        var body = new VBoxContainer { CustomMinimumSize = new(420, 0) }.Gap(10);
        var name = new LineEdit { Text = Session.Design.Name, MaxLength = 60, CustomMinimumSize = new(0, 38), PlaceholderText = T("Name"), ContextMenuEnabled = false };
        name.AddThemeFontSizeOverride("font_size", 16);
        body.AddChild(name);
        var row = new HBoxContainer { CustomMinimumSize = new(0, 36) };
        var note = Skin.Label("", 13, Skin.Muted).Fill();
        var save = Skin.Button(T("Save"), "save", Skin.Primary);
        row.AddChild(note); row.AddChild(save);
        body.AddChild(row);
        void Check()
        {
            save.Disabled = name.Text.Trim() == "";
            note.Text = !save.Disabled && File.Exists(DesignFiles.PathOf(name.Text.Trim())) ? T("Replaces the saved design of this name") : "";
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
        Overlay.ShowDialog(Dialogs.Make(T("Save"), body, () => Overlay.CloseTop()));
        if (!SessionWindow.Active) { name.GrabFocus(); name.SelectAll(); }
    }

    private async void Write()
    {
        string file;
        try { file = DesignFiles.Save(Session.Design); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Toasts.Show(F("Not saved. {0}", DesignFiles.Reason(e)), "close", isProblem: true); return; }
        Session.Saved(file);
        Toasts.Show(F("Saved {0}", Session.Design.Name), "save");
        // the picture for the list, from the front
        var front = new OrbitCamera();
        using var image = await Photographer.Take(_stage, front, DesignFiles.ThumbnailSize, 2);
        front.Free();
        image.SavePng(DesignFiles.PictureOf(file));
    }

    /// <summary>Opens the photo mode with what is on the screen.</summary>
    public void OpenPhoto()
    {
        if (Photo != null) return;
        Hang.Turn(false);
        _photo.Begin(_camera, Session.Design.Scene);
        _wasShown = _shown.Visible;
        _shown.Hide();
        AddChild(Photo = new PhotoMode(_stage, _camera, _photo, TakePhoto, ClosePhoto));
        MoveChild(Photo, Toasts.GetIndex());
        Arrange();
    }

    public void ClosePhoto()
    {
        if (Photo == null) return;
        RemoveChild(Photo); Photo.QueueFree(); Photo = null;
        _shown.Visible = _wasShown;
        Arrange();
    }

    private static Hud Latest => IsInstanceValid(_latest) ? _latest : null;

    /// <summary>Takes the picture prepared in the photo mode; without it, one of what is on the screen.</summary>
    public async void TakePhoto()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var options = Photo?.Options;
            if (options == null) (options = new()).Begin(_camera, Session.Design.Scene);
            using var image = await Photographer.Take(_stage, options, options.Pixels(GetWindow().Size));
            string path = Photographer.Save(image, Session.Design.Name);
            if (Latest is { } hud && !hud.Tour.Took(path)) hud.Toasts.Show(F("Saved in Pictures, {0}: {1}", Path.GetFileName(Photographer.Folder), Path.GetFileName(path)), "photo", T("Show", "file"), () => OS.ShellShowInFileManager(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Latest?.Toasts.Show(F("No picture. {0}", DesignFiles.Reason(e)), "close", isProblem: true); }
        finally { _busy = false; }
    }

    /// <summary>Asks what the file of the 3D model should contain.</summary>
    public void ShowExport()
    {
        var body = new VBoxContainer { CustomMinimumSize = new(Math.Max(Inspector.RowWidth, 400), 0) }.Gap(14);
        var note = Skin.Label(T("A GLB file with all the colors, in real size. Blender, game engines and most 3D viewers open it."), 14, Skin.Muted);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart; note.CustomMinimumSize = new(body.CustomMinimumSize.X, 0);
        body.AddChild(note);
        var options = new Inspector(typeof(ModelOptions));
        options.Bind(_model);
        body.AddChild(options);
        _export = Skin.Button("", "model", Skin.Primary);
        _export.CustomMinimumSize = new(0, 40);
        _export.Pressed += () => { Overlay.CloseTop(); Export(); };
        TellExport();
        body.AddChild(_export);
        Overlay.ShowDialog(Dialogs.Make(T("3D model"), body, () => Overlay.CloseTop()));
    }

    // one at a time: the button of a dialog says why it has to wait
    private void TellExport()
    {
        if (!IsInstanceValid(_export)) return;
        _export.Disabled = _exports;
        _export.Text = _exports ? T("Making the 3D model…") : T("Export");
    }

    /// <summary>Saves the tree as a 3D model. One can go on designing meanwhile.</summary>
    public async void Export()
    {
        if (_exports) return;
        _exports = true;
        var working = Toasts.Show(T("Making the 3D model…"), "model", stays: true);
        try
        {
            var (path, size) = await ModelBuilder.Gather(_stage, _model).Save();
            Latest?.Toasts.Show(F("Saved in Documents, {0}: {1} ({2} MB)", Path.GetFileName(ModelBuilder.Folder), Path.GetFileName(path), (size / 1e6).ToString("0.0", Culture)), "model", T("Show", "file"), () => OS.ShellShowInFileManager(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Latest?.Toasts.Show(F("No 3D model. {0}", DesignFiles.Reason(e)), "close", isProblem: true); }
        finally
        {
            _exports = false;
            if (IsInstanceValid(working)) working.QueueFree();
            Latest?.TellExport();
        }
    }

    /// <summary>What the mouse and the keys do, and the way to the tutorials.</summary>
    public void ShowHelp()
    {
        var tutorials = Skin.Button(T("Tutorials"), "hang", Skin.Primary);
        tutorials.CustomMinimumSize = new(0, 36); tutorials.Pressed += ShowTutorials;
        Overlay.ShowDialog(Dialogs.Make(T("Help"), Dialogs.Help(Size.X - 80), () => Overlay.CloseTop(), extra: tutorials));
    }

    /// <summary>Lets the user choose between the first steps and the lessons about the options.</summary>
    public void ShowTutorials()
    {
        Overlay.CloseAll();
        const float width = 420;
        var body = new VBoxContainer { CustomMinimumSize = new(width, 0) }.Gap(14);
        var first = Skin.Button(T("First steps"), "hang", Skin.Primary);
        first.CustomMinimumSize = new(0, 42); first.Pressed += StartTour;
        body.AddChild(first);
        body.AddChild(Skin.Heading(T("What the options do")));
        var grid = new GridContainer { Columns = 4 };
        grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 6);
        float room = (width - 3 * 6) / 4;
        foreach (var section in Enum.GetValues<DesignPanel.Section>())
        {
            var lesson = Skin.Button(Skin.InLines(T(section), room - 12, 13), section.ToString().ToLowerInvariant(), Skin.Rail);
            lesson.AddThemeFontSizeOverride("font_size", 13);
            lesson.CustomMinimumSize = new(room, 72); lesson.IconAlignment = HorizontalAlignment.Center; lesson.VerticalIconAlignment = VerticalAlignment.Top;
            lesson.Pressed += () => StartLesson(section);
            grid.AddChild(lesson);
        }
        body.AddChild(grid);
        Overlay.ShowDialog(Dialogs.Make(T("Tutorials"), body, () => Overlay.CloseTop()));
    }

    /// <summary>Starts the tour from the beginning, whatever is open.</summary>
    public void StartTour() { MakeRoom(); Tour.Begin(); Arrange(); }

    /// <summary>Starts the lesson about the options of a section.</summary>
    public void StartLesson(DesignPanel.Section section) { MakeRoom(); Tour.BeginLesson(section); Arrange(); }

    private void MakeRoom()
    {
        if (Tour.IsRunning) Tour.StopDemo();
        SeenTour();
        Overlay.CloseAll();
        ClosePhoto();
        if (!_shown.Visible) ToggleAll();
        Hang.Turn(false);
        if (IsInstanceValid(_slow)) _slow.QueueFree();
    }

    /// <summary>Saves a design that was not saved, for <see cref="Tour"/>.</summary>
    public void KeepCopy(string json)
    {
        if (!_keeps) return;
        try { DesignFiles.SaveCopy(json); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.Print(e.Message); }
    }

    /// <summary>The hint at the tutorial is not needed any more.</summary>
    public void SeenTour()
    {
        if (IsInstanceValid(_welcome)) _welcome.QueueFree();
        if (_settings.SeenTour) return;
        _settings.SeenTour = true; Keep();
    }

    /// <summary>The first times, points to the tutorial, until it was started or the hint was closed.</summary>
    public void Welcome() { if (!_settings.SeenTour) SayWelcome(); }

    public void SayWelcome()
    {
        if (IsInstanceValid(_welcome) || Tour.IsRunning) return;
        _welcome = new Glass(8, 12, 0.92f) { Modulate = new(1, 1, 1, 0) };
        var row = new HBoxContainer().Gap(6);
        var start = Skin.Button(Skin.InLines(T("New here? Click here for a short tutorial."), 260), "hang", Skin.Ghost);
        start.AddThemeColorOverride("font_color", Skin.GoldBright); start.AddThemeColorOverride("icon_normal_color", Skin.Gold);
        start.Pressed += StartTour;
        row.AddChild(start);
        var close = Skin.IconButton("close", T("Close"), 28);
        close.SizeFlagsVertical = SizeFlags.ShrinkCenter; close.Pressed += SeenTour;
        row.AddChild(close);
        _welcome.AddChild(row);
        _welcome.MinimumSizeChanged += Arrange;
        _shown.AddChild(_welcome);
        Arrange();
        _welcome.CreateTween().TweenProperty(_welcome, "modulate:a", 1f, 0.5);
    }
    private Glass _welcome;

    /// <summary>The user has chosen a picture quality.</summary>
    public event Action QualityPicked;

    public void ShowQuality()
    {
        _slowLater = false;
        if (IsInstanceValid(_slow)) _slow.QueueFree();
        var list = new VBoxContainer { CustomMinimumSize = new(250, 0) }.Gap(1);
        var best = AutoQuality.Choose(_settings);
        foreach (var (level, about) in new (Quality.Levels?, string)[] { (null, F("Automatic: {0}", NameOf(best))), (Quality.Levels.UltraLow, T("Ultra low: the fastest")), (Quality.Levels.Low, T("Low: fast on most laptops")),
            (Quality.Levels.Medium, T("Medium")), (Quality.Levels.High, T("High: every needle and light")) })
        {
            var item = Skin.Button(about, null, Skin.Item);
            item.Alignment = HorizontalAlignment.Left; item.CustomMinimumSize = new(0, 30); item.ToggleMode = true; item.SetPressedNoSignal(level == _settings.PickedQuality);
            item.Pressed += () => { Overlay.CloseTop(); _settings.PickedQuality = level; Quality.Set(level ?? best); Keep(); QualityPicked?.Invoke(); };
            list.AddChild(item);
        }
        Overlay.ShowPopover(_bar.Quality, list, 6);
    }

    private static string NameOf(Quality.Levels level) => level switch { Quality.Levels.UltraLow => T("Ultra low"), Quality.Levels.Low => T("Low"), Quality.Levels.Medium => T("Medium"), _ => T("High") };

    /// <summary>Tells that the quality chosen automatically was too much for this computer, and is lower now.</summary>
    public void SayLowered()
    {
        Keep();
        // beginners have enough to read
        if (Tour.IsRunning) return;
        if (IsInstanceValid(_lowered)) _lowered.QueueFree(); // two steps in a row
        _lowered = Toasts.Show(F("The picture was choppy, so its quality is now: {0}", NameOf(Quality.Level)), "quality", T("Change"), ShowQuality);
    }
    private Control _lowered;

    /// <summary>Whether the tree is only being looked at: nothing is open, changed or saved that takes time of its own.</summary>
    public bool IsIdle => _shown.Visible && !Overlay.IsOpen && !Session.IsDragging && !_busy && !_exports;

    /// <summary>Shows for a few seconds, next to the button for the picture quality, that a lower one is faster.</summary>
    public void SaySlow()
    {
        if (IsInstanceValid(_slow)) return;
        // one thing at a time
        if (_slowLater = Tour.IsRunning) return;
        _slow = new Glass(10, 12, 0.9f) { MouseDefaultCursorShape = CursorShape.PointingHand, Modulate = new(1, 1, 1, 0) };
        var text = Skin.Label(Skin.InLines(T("Looks choppy? Choose a lower picture quality here."), 240));
        text.HorizontalAlignment = HorizontalAlignment.Center;
        _slow.AddChild(text);
        _slow.GuiInput += input => { if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) ShowQuality(); };
        _bar.Quality.AddThemeColorOverride("icon_normal_color", Skin.Gold);
        _slow.TreeExiting += () => _bar.Quality.RemoveThemeColorOverride("icon_normal_color");
        _slow.TreeExited += () => { if (IsInstanceValid(_welcome) && IsInsideTree()) Callable.From(Arrange).CallDeferred(); };
        _slow.MinimumSizeChanged += Arrange;
        _shown.AddChild(_slow);
        Arrange();
        var tween = _slow.CreateTween();
        tween.TweenProperty(_slow, "modulate:a", 1f, 0.3);
        tween.TweenInterval(10);
        tween.TweenProperty(_slow, "modulate:a", 0f, 0.4);
        tween.TweenCallback(Callable.From(_slow.QueueFree));
    }

    public void ShowLanguages()
    {
        var list = new VBoxContainer { CustomMinimumSize = new(190, 0) }.Gap(1);
        foreach (var language in Languages)
        {
            var item = Skin.Button(language.Name, null, Skin.Item);
            item.AddThemeFontOverride("font", Skin.FontOf(language));
            item.Alignment = HorizontalAlignment.Left; item.CustomMinimumSize = new(0, 30); item.ToggleMode = true; item.SetPressedNoSignal(language == Texts.Current);
            item.Pressed += () => { Overlay.CloseTop(); Pick(language); };
            list.AddChild(item);
        }
        Overlay.ShowPopover(_bar.Languages, list, 6);
    }

    // also when it is the current one: from then on the computer's language does not matter
    private void Pick(Language language)
    {
        _settings.Language = language.Code;
        Keep();
        if (language != Texts.Current) LanguagePicked?.Invoke(language);
    }

    /// <summary>What the user is doing in the interface, to go on in one that was made again.</summary>
    public sealed record Situation(DesignPanel.Section Section, bool IsOpen, int Scrolled, int[] Selected, bool Hangs, HangBrush Brush, float Light, float Turntable, PhotoOptions Photo, ModelOptions Model, TourState Tour, bool Welcomes, bool IsSlow);

    private static readonly DesignPanel.Section[] Layered = [DesignPanel.Section.Ornaments, DesignPanel.Section.Lights, DesignPanel.Section.Garlands];

    public Settings Settings => _settings;

    public Situation Place => new(Panel.Current, Panel.IsOpen, Panel.Scrolled, Layered.Select(s => Panel.LayersOf(s).Selected).ToArray(), Hang.On, _brush, _light, _turntable, _photo, _model, Tour.State, IsInstanceValid(_welcome) && !_welcome.IsQueuedForDeletion(), _slowLater || IsInstanceValid(_slow) && !_slow.IsQueuedForDeletion());

    public async void GoTo(Situation place)
    {
        (_light, _turntable, _photo, _model) = (place.Light, place.Turntable, place.Photo, place.Model);
        foreach (var property in typeof(HangBrush).GetProperties()) property.SetValue(_brush, property.GetValue(place.Brush));
        for (int i = 0; i < Layered.Length; i++) Panel.LayersOf(Layered[i]).Select(place.Selected[i]);
        Panel.Open(place.Section);
        if (Panel.IsOpen != place.IsOpen) Panel.Toggle();
        if (place.Hangs) Hang.Turn(true);
        // the options have their height only after they were laid out
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(this)) return;
        Panel.ScrollTo(place.Scrolled);
        if (place.Tour != null) { Tour.Begin(place.Tour); Arrange(); }
        if (place.Welcomes) SayWelcome();
        if (place.IsSlow) SaySlow();
    }

    private void Keep()
    {
        _settings.PanelOpen = Panel.IsOpen;
        if (_keeps) DesignFiles.SaveSettings(_settings);
    }
}
