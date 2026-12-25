using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>
/// The main scene: puts the stage, the camera and the interface together. User arguments (after "--"):
/// <para>What to show: --design=file.json, --preset=name, --random=seed, --quality=low|medium|high, --size=WxH,
/// --window=normal|offscreen (see SessionWindow), --folder=path to keep the user's files elsewhere, --language=code (without it an
/// automated run speaks English).</para>
/// <para>--screenshot=file.png saves a picture and quits: --camera=yaw,pitch,zoom,target, --time=seconds before it; without --ui
/// it is clean. With --ui: --tab=Ornaments, --layer=n, --panel=closed, --hang, --dialog=presets|open|save|help|palette|color|quality|slow|language|toast|photo|model.</para>
/// <para>--photo=file.png takes a picture, --with=Look=Sepia,Transparent=true sets options of it (see PhotoOptions; also for --dialog=photo). --model=file.glb exports the tree, --with=Detail=Light,Base=false sets options of it (see ModelOptions). --previews[=name] renders the presets' pictures into Previews. --test runs the self-tests (exit code 0 or 1), --test=stage only the parts with "stage" in their names, and with
/// --language=de those about languages test only German.
/// --texts=file.txt lists all the texts to translate.</para>
/// </summary>
public partial class Main : Node3D
{
    public Stage Stage { get; private set; }
    public OrbitCamera Camera { get; private set; }
    public Session Session { get; private set; }
    /// <summary>Null in a clean screenshot.</summary>
    public Hud Hud { get; private set; }

    private const double AutosaveDelay = 4;
    private bool _keepsFiles, _restoring;
    private Settings _settings;
    private double _unsaved = -1;
    private SpeedWatch _speed;
    private ulong _lastFrame;

    public override async void _Ready()
    {
        try { await Start(); }
        catch (Exception e)
        {
            // wrong arguments and missing files explain themselves, a mistake in the program does not
            GD.PrintErr(e.GetType() == typeof(ArgumentException) || e is IOException ? e.Message : e.ToString());
            // a last design that cannot be shown must not keep the program from starting the next time
            if (_restoring) DesignFiles.SetLastAside();
            GetTree().Quit(1);
        }
    }

    private async Task Start()
    {
        var line = new CommandLine(OS.GetCmdlineUserArgs());
        if (line.Unknown is { } unknown) { GD.PrintErr($"Unknown argument --{unknown}. There are: {CommandLine.Names}"); GetTree().Quit(1); return; }
        var window = GetWindow();
        if (line.Has("size") && line.Get("size").Split('x') is [var width, var height]) window.Size = new(int.Parse(width), int.Parse(height));
        else if (line.Has("test")) window.Size = new(1600, 900); // without a screen it is tiny
        if (line.IsAutomated || SessionWindow.ModeArg() == "offscreen") SessionWindow.Place(GetTree().Root);
        window.SizeChanged += ScaleInterface;
        ScaleInterface();

        if (line.Has("folder")) DesignFiles.Root = Path.GetFullPath(line.Get("folder"));
        _keepsFiles = !line.IsAutomated;
        var settings = _settings = _keepsFiles ? DesignFiles.LoadSettings() : new Settings { SeenHint = true };
        Quality.Set(Enum.TryParse<Quality.Levels>(line.Get("quality"), true, out var level) ? level : settings.Quality);

        // before the design, whose name is in the language of the user
        var language = LanguageOf(line, settings);
        Texts.Use(line.Has("test") ? Texts.Find("en") : language);
        window.Title = T("Christmas Tree Designer");
        if (line.Has("texts")) { File.WriteAllText(line.Get("texts"), TextList.Describe()); GetTree().Quit(); return; }

        var design = line.Design();
        if (design == null && _keepsFiles) _restoring = (design = DesignFiles.LoadLast()) != null;
        design ??= line.Has("screenshot") ? new TreeDesign() : Presets.All[0].Design();

        AddChild(Stage = new Stage { Name = "Stage" });
        AddChild(Camera = new OrbitCamera { Name = "Camera", Current = true });
        Stage.Rebuilt += () => { Photographer.Frame(Camera, Stage.Design); Camera.Turntable = Stage.Design.Scene.Turntable; };
        Session = new Session(design);
        if (_restoring) Session.Restore(settings.LastFile);
        Session.Changed += _ => { Stage.Show(Session.Design); _unsaved = AutosaveDelay; };
        Stage.Show(design);
        Stage.Refresh();
        _restoring = false;
        if (!line.IsAutomated || line.Has("ui") || line.Has("test"))
        {
            var layer = new CanvasLayer { Name = "Interface" };
            AddChild(layer);
            layer.AddChild(Hud = MakeHud());
        }
        line.SetView(Camera);
        Camera.Snap();

        if (line.Has("test")) GetTree().Quit(await new SelfTest(this, line.Get("test"), Texts.Find(line.Get("language"))).Run() ? 0 : 1);
        else if (line.Has("previews")) { await Automation.RenderPreviews(this, line); GetTree().Quit(); }
        else if (line.Has("model")) { await Automation.ExportModel(this, line); GetTree().Quit(); }
        else if (line.Has("photo")) { await Automation.TakePhoto(this, line); GetTree().Quit(); }
        else if (line.Has("screenshot")) { await Automation.TakeScreenshot(this, line); GetTree().Quit(); }
        else
        {
            window.MinSize = new(1000, 620);
            Hud.Welcome();
            WatchSpeed();
        }
    }

    private Language LanguageOf(CommandLine line, Settings settings)
    {
        if (line.Has("language")) return Texts.Find(line.Get("language")) ?? throw new ArgumentException($"No language \"{line.Get("language")}\". There are: {string.Join(", ", Texts.Languages.Select(l => l.Code))}");
        return (_keepsFiles ? Texts.Find(settings.Language) ?? Texts.Find(OS.GetLocale()) : null) ?? Texts.Find("en");
    }

    private Hud MakeHud()
    {
        var hud = new Hud(Session, Stage, Camera, _settings, _keepsFiles);
        hud.LanguagePicked += language => Callable.From(() => Speak(language)).CallDeferred();
        return hud;
    }

    /// <summary>Changes the language: the interface is made again, and goes on where the old one was.</summary>
    public void Speak(Language language)
    {
        Texts.Use(language);
        RemakeHud();
    }

    /// <summary>Makes the interface again with the texts of now.</summary>
    public void RemakeHud()
    {
        GetWindow().Title = T("Christmas Tree Designer");
        var old = Hud; var layer = old.GetParent();
        var place = old.Place;
        old.Hang.Turn(false);
        old.ClosePhoto();
        layer.RemoveChild(old);
        old.QueueFree();
        layer.AddChild(Hud = MakeHud());
        Hud.GoTo(place);
    }

    /// <summary>From now on for a short time, a slow picture brings up the hint where to change its quality.</summary>
    public void WatchSpeed() { _speed = new(); _lastFrame = Time.GetTicksUsec(); }

    private void MeasureSpeed()
    {
        if (_speed == null) return;
        // the engine's own delta is never longer than a few physics steps
        ulong now = Time.GetTicksUsec(); double seconds = (now - _lastFrame) / 1e6;
        _lastFrame = now;
        // behind other windows it can be slow because of them
        if (!Hud.IsIdle || _keepsFiles && !GetWindow().HasFocus()) { _speed.Pause(); return; }
        bool isSlow = _speed.Frame(seconds);
        if (isSlow && Quality.Level != Quality.Levels.Low) Hud.SaySlow();
        if (isSlow || _speed.IsOver) _speed = null;
    }

    public override void _Process(double delta)
    {
        MeasureSpeed();
        // the design survives a crash too, not only a normal end
        if (_unsaved < 0 || (_unsaved -= delta) >= 0) return;
        KeepLast();
    }

    // without a change the last design stays what it was: a look at a preset from the command line does not replace it
    public override void _ExitTree() { if (_unsaved >= 0) KeepLast(); }

    private void KeepLast()
    {
        _unsaved = -1;
        if (!_keepsFiles) return;
        DesignFiles.SaveLast(Session.Json);
        if (_settings.LastFile == Session.File) return;
        _settings.LastFile = Session.File;
        DesignFiles.SaveSettings(_settings);
    }

    /// <summary>The interface is made for 1600 × 900. In larger windows it grows more slowly than the window, in small ones it stays readable.</summary>
    private void ScaleInterface()
    {
        var window = GetWindow();
        float fit = Math.Min(window.Size.X / 1600f, window.Size.Y / 900f);
        if (fit <= 0) return;
        float wanted = (fit > 1 ? 1 + (fit - 1) * 0.7f : Math.Max(fit, 0.9f)) / fit;
        if (Math.Abs(window.ContentScaleFactor - wanted) > 0.001f) window.ContentScaleFactor = wanted;
    }
}
