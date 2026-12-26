using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The tests of --test: the design's data, the tree's shape, undo, files, and the interface driven with simulated mouse and
/// keys. They need no window and write only into a temporary folder.
/// </summary>
public sealed partial class SelfTest
{
    private readonly Main _main;
    private readonly ErrorCounter _errors = new();
    private int _checks, _failures, _shown;
    private string _part;

    private readonly string _only;
    private readonly Language[] _languages;

    /// <summary>With a filter, only the parts with it in their names run, or with a minus before it all the others; with a language, those about languages test only that one.</summary>
    public SelfTest(Main main, string only, Language language) { _main = main; _only = only; _languages = language == null ? Texts.Languages : [language]; }

    private Session Session => _main.Session;
    private Hud Hud => _main.Hud;

    public async Task<bool> Run()
    {
        OS.AddLogger(_errors);
        GD.Print($"view {_main.GetViewport().GetVisibleRect().Size}, window {_main.GetWindow().Size}, scale {_main.GetWindow().ContentScaleFactor}");
        string folder = DesignFiles.Root = Path.Combine(Path.GetTempPath(), "christmas-tree-test-" + System.Environment.ProcessId);
        try
        {
            Test("designs survive JSON", JsonRoundTrips);
            Test("bad designs are repaired or refused", HostileInput);
            Test("tree shapes", Shapes);
            Test("ornaments in 16 bits", OrnamentData);
            Test("undo", UndoRedo);
            Test("files", Files);
            Test("numbers typed", TypedNumbers);
            await TestAsync("inspector", EveryOption);
            await TestAsync("mouse and keys", MouseAndKeys);
            Test("quality chosen automatically", ChosenQuality);
            await TestAsync("simple shaders", SimpleShaders);
            await TestAsync("slow computers", SlowComputers);
            await TestAsync("layers", LayerLists);
            await TestAsync("hanging by hand", HangingByHand);
            await TestAsync("reported bugs", ReportedBugs);
            await TestAsync("photo mode", PhotoModeWorks);
            await TestAsync("tour", TourWorks);
            await TestAsync("lessons, decorated tree", () => Lesson(() => EveryLesson(Decorated())));
            await TestAsync("lessons, bare tree", () => Lesson(() => EveryLesson(Presets.BareTree.Design())));
            await TestAsync("lessons, few options", () => Lesson(() => EveryLesson(Odd())));
            await TestAsync("lesson mistakes", () => Lesson(LessonMistakes));
            await TestAsync("3D model file", ModelFiles);
            await TestAsync("same 3D model at any quality", ModelAtAnyQuality);
            await TestAsync("3D models of the presets", () => ModelsOf(Presets.All.Select(p => p.Design())));
            await TestAsync("3D models of extreme designs", () => ModelsOf(ExtremeModels()));
            Test("translations", Translations);
            await TestAsync("nothing left in English", NothingForgotten);
            await TestAsync("changing the language", SwitchLanguage);
            await TestAsync("names in two lines", NamesInTwoLines);
            await TestAsync("room for long names", RoomForLongNames);
            await TestAsync("room for every language", RoomForTexts);
            await TestAsync("stage builds", StageBuilds);
        }
        finally
        {
            OS.RemoveLogger(_errors);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
        if (_checks == 0) Check(false, $"no part fits \"{_only}\"");
        GD.Print(_failures == 0 ? $"All {_checks} checks passed" : $"{_failures} of {_checks} checks FAILED");
        return _failures == 0;
    }

    // --- the bench ---

    private void Test(string part, Action body) { _ = TestAsync(part, () => { body(); return Task.CompletedTask; }); }

    private async Task TestAsync(string part, Func<Task> body)
    {
        if (_only.StartsWith('-') ? part.Contains(_only[1..]) : !part.Contains(_only)) return;
        _part = part; _shown = 0;
        int before = _failures, checks = _checks;
        _errors.Clear();
        var clock = Stopwatch.StartNew();
        try { await body(); }
        catch (Exception e) { Check(false, e.ToString()); }
        foreach (var error in _errors.Take()) Check(false, "engine error: " + error);
        GD.Print($"{(_failures == before ? "ok    " : "FAILED")} {part}: {_checks - checks} checks, {clock.ElapsedMilliseconds} ms");
    }

    private void Check(bool ok, string what)
    {
        _checks++;
        if (ok) return;
        _failures++;
        if (++_shown <= 60) GD.Print($"  {_part}: {what}");
    }

    private async Task Frames(int count = 2) { for (int i = 0; i < count; i++) await _main.ToSignal(_main.GetTree(), SceneTree.SignalName.ProcessFrame); }

    // --- what the shaders read ---

    // the OpenGL renderer keeps the data of an instance in half precision and gives meshes wrong colours when the instances have none
    private void OrnamentData()
    {
        var rng = new Rng(5);
        for (int i = 0; i < 3000; i++)
        {
            Color main = Color.Color8((byte)rng.Index(256), (byte)rng.Index(256), (byte)rng.Index(256)), second = i == 0 ? Colors.Black : i == 1 ? Colors.White : Color.Color8((byte)rng.Index(256), (byte)rng.Index(256), (byte)rng.Index(256));
            if (i < 2) main = second;
            var pattern = (Pattern)(i % Enum.GetValues<Pattern>().Length); float seed = i == 1 ? 1 : rng.Value;
            var one = new OrnamentInstances();
            one.Add(Transform3D.Identity, main, second, pattern, seed);
            using var many = one.ToMultiMesh(null);
            var data = many.Buffer;
            Check(many.UseColors && data.Length == 20 && data[12..16].All(x => x == 1), "the instances have no white colours");
            Check(data[16..].All(x => (float)(Half)x == x && Math.Abs(x) is >= 1 / 16384f and < 65504), $"{main} {second} {pattern} does not fit into 16 bits");
            var read = OrnamentInstances.Unpack(new(data[16], data[17], data[18], data[19]));
            Check((int)read.X == main.ToRgba32() >> 8 && (int)read.Y == second.ToRgba32() >> 8 && (int)read.Z == (int)pattern && Math.Abs(read.W - seed) < 0.002f, $"{main} {second} {pattern} {seed} comes back as {read}");
        }
    }

    // --- speed ---

    private async Task SlowComputers()
    {
        Check(!Says(60, 40) && !Says(21, 40), "a computer that is fast enough counts as slow");
        Check(Says(19, 40) && Says(2, 40), "a slow computer is not noticed");
        var watch = new SpeedWatch();
        bool said = false;
        for (int i = 0; i < 1500; i++) said |= watch.Frame(i % 400 == 399 ? 3 : 1 / 60.0);
        Check(!said, "single long frames count as a slow computer");
        // a new tree every second: each makes a long frame, on a computer that is fast enough otherwise
        watch = new(SpeedWatch.LeastWanted); said = false;
        for (int i = 0; i < 1000; i++) { if (i % 30 == 29) watch.Rest(); said |= watch.Frame(i % 30 == 0 ? 0.5 : 1 / 38.0); }
        Check(!said, "building trees counts as a slow computer");
        watch = new(); watch.Frame(5);
        Check(!Enumerable.Range(0, 20).Any(_ => watch.Frame(0.1)), "after one long frame at the start it does not wait");
        watch = new();
        for (int i = 0; i < 1900; i++) watch.Frame(1 / 60.0);
        Check(watch.IsOver && !Enumerable.Range(0, 100).Any(_ => watch.Frame(0.1)), "the speed is watched after the start too");

        // the real thing: only so many frames are drawn. Where the time for drawing can be measured, it sees that this is not the reason
        if (DisplayServer.GetName() != "headless") return;
        int most = Engine.MaxFps; var level = Quality.Level; var settings = Hud.Settings;
        Engine.MaxFps = 10;
        try
        {
            // chosen automatically it goes down by itself, to the lowest if necessary, and is remembered
            Quality.Set(Quality.Levels.Low); _main.WatchSpeed(); await Seconds(10);
            Check(Quality.Level == Quality.Levels.UltraLow && Hint() == null && settings.SlowQuality == Quality.Levels.UltraLow && settings.SlowGraphics != null, "a quality that was too much is not lowered");
            Check(Shown(Hud.Toasts).OfType<Label>().Any(l => l.Text == Texts.F("The picture was choppy, so its quality is now: {0}", "Ultra low")) && AutoQuality.Choose(settings) == Quality.Levels.UltraLow, "the lower quality is not told or forgotten");
            foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
            settings.PickedQuality = Quality.Levels.UltraLow; _main.WatchSpeed(); await Seconds(10);
            Check(Hint() == null, "the hint comes although the quality is already the lowest");
            settings.PickedQuality = Quality.Levels.High; Quality.Set(Quality.Levels.High); _main.WatchSpeed(); await Seconds(10);
            Check(Quality.Level == Quality.Levels.High, "a quality that the user has picked is changed");
            Check(Hint() != null, "a slow picture does not bring up the hint");
            _main.Speak(Texts.Find("de")); await Frames(3);
            Check(Hint() != null, "the hint does not come again in another language");
            _main.Speak(Texts.Find("en")); await Frames(3);
            if (Hint() is { } hint)
            {
                Click(hint.GetGlobalRect().GetCenter()); await Frames(3);
                Check(Hint() == null && Shown(Hud.Overlay).OfType<Button>().Any(b => b.Text == "Medium"), "a click on the hint does not show the qualities");
                Hud.Overlay.CloseAll();
            }
            Hud.SaySlow(); await Seconds(12);
            Check(Hint() == null, "the hint does not go away by itself");
        }
        finally { Engine.MaxFps = most; Quality.Set(level); (settings.PickedQuality, settings.SlowGraphics) = (null, null); }
        await Frames();

        Control Hint() => Shown(Hud).OfType<Label>().FirstOrDefault(l => l.Text.Replace('\n', ' ') == Texts.T("Looks choppy? Choose a lower picture quality here."));

        static bool Says(int frames, int seconds)
        {
            var watch = new SpeedWatch();
            return Enumerable.Range(0, frames * seconds).Any(_ => watch.Frame(1.0 / frames));
        }
    }

    private async Task Seconds(double seconds) { var clock = Stopwatch.StartNew(); while (clock.Elapsed.TotalSeconds < seconds) await Frames(1); }

    // --- data ---

    private void JsonRoundTrips()
    {
        var designs = Presets.All.Select(p => p.Design()).Append(Presets.BareTree.Design()).Append(new TreeDesign()).Concat(Enumerable.Range(1, 200).Select(RandomDesign.Make));
        foreach (var design in designs)
        {
            string json = design.ToJson();
            Check(TreeDesign.FromJson(json).ToJson() == json, $"{design.Name} changes when it is saved and read");
            Check(TreeDesign.FromJson(design.ToJson(true)).ToJson() == json, $"{design.Name} changes when it is read from indented JSON");
            Check(DesignFiles.TryParse(json, out _, out _), $"{design.Name} is not recognised as a design");
            foreach (var part in PartsOf(design)) Check(IsInRange(part, out string problem), $"{design.Name}: {problem}");
        }
        for (int seed = 1; seed < 20; seed++) Check(RandomDesign.Make(seed).ToJson() == RandomDesign.Make(seed).ToJson(), "a random design is not the same for the same seed");
        Check(Presets.All.Length >= 12 && Presets.All.Select(p => p.Id).Distinct().Count() == Presets.All.Length, "presets have different names");
        foreach (var preset in Presets.All) Check(Presets.Find(preset.Name) == preset && Presets.Find(preset.Id) == preset, $"{preset.Name} is not found");
    }

    private static IEnumerable<object> PartsOf(TreeDesign design) =>
        new object[] { design.Tree, design.Topper, design.Base, design.Scene }.Concat(design.Ornaments).Concat(design.Lights).Concat(design.Garlands);

    private static bool IsInRange(object part, out string problem)
    {
        foreach (var (property, option) in DesignRules.OptionsOf(part.GetType()))
        {
            object value = property.GetValue(part);
            problem = $"{part.GetType().Name}.{property.Name} is {value}";
            if (value is float f && !(f >= (float)option.Min && f <= (float)option.Max)) return false;
            if (value is int i && !option.IsSeed && (i < option.Min || i > option.Max)) return false;
            if (value is Enum e && !Enum.IsDefined(e.GetType(), e)) return false;
            if (property.PropertyType == typeof(List<Color>) && (value is not List<Color> colors || colors.Count is < 1 or > TreeDesign.MaxColors)) return false;
        }
        problem = null;
        return true;
    }

    private void HostileInput()
    {
        // values no file can hold, but code can
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, 1e30f, -1e30f })
        {
            var design = new TreeDesign { Name = null, Placed = { new() { Size = bad, Height = bad, Angle = bad, Type = (OrnamentType)99, Finish = (Finish)(-1), Pattern = (Pattern)50 } } };
            design.Ornaments.Add(new()); design.Ornaments.Add(null); design.Lights.Add(new()); design.Garlands.Add(new());
            foreach (var part in PartsOf(design).Where(p => p != null).ToList())
                foreach (var (property, _) in DesignRules.OptionsOf(part.GetType()))
                {
                    if (property.PropertyType == typeof(float)) property.SetValue(part, bad);
                    else if (property.PropertyType == typeof(int)) property.SetValue(part, bad > 0 ? int.MaxValue : int.MinValue);
                    else if (property.PropertyType.IsEnum) property.SetValue(part, Enum.ToObject(property.PropertyType, 1234));
                    else if (property.PropertyType == typeof(List<Color>)) property.SetValue(part, bad > 0 ? null : new List<Color>());
                }
            design.Sanitize();
            Check(!string.IsNullOrEmpty(design.Name) && design.Ornaments.Count == 1, "a missing name or layer stays");
            foreach (var part in PartsOf(design)) Check(IsInRange(part, out string problem), $"after Sanitize({bad}): {problem}");
            var placed = design.Placed[0];
            Check(float.IsFinite(placed.Angle) && placed.Height is >= 0 and <= 1 && placed.Size is >= 2 and <= 25 && Enum.IsDefined(placed.Type) && Enum.IsDefined(placed.Finish) && Enum.IsDefined(placed.Pattern), "a placed ornament stays bad");
            Check(TreeDesign.FromJson(design.ToJson()).ToJson() == design.ToJson(), "a repaired design does not survive JSON");
        }

        string many = string.Join(",", Enumerable.Repeat("{}", 40));
        string[] repairable =
        [
            "{\"Tree\":null,\"Ornaments\":null,\"Placed\":null,\"Lights\":null,\"Garlands\":null,\"Topper\":null,\"Base\":null,\"Scene\":null,\"Name\":null}",
            "{\"Tree\":{\"Height\":1e300,\"Width\":-5,\"Style\":77},\"Ornaments\":[null,{\"Colors\":null},{\"Colors\":[]},{\"Count\":-4,\"From\":0.9,\"To\":0.1}]}",
            $"{{\"Ornaments\":[{many}],\"Lights\":[{many}],\"Garlands\":[{many}]}}",
            "{\"Tree\":{\"Style\":\"Pine\",}, /* a comment */ \"Unknown\":{\"a\":[1,2]}}",
        ];
        foreach (var json in repairable)
        {
            bool ok = DesignFiles.TryParse(json, out var design, out string problem);
            Check(ok, $"refused {json[..Math.Min(json.Length, 60)]}: {problem}");
            if (!ok) continue;
            foreach (var part in PartsOf(design)) Check(IsInRange(part, out string bad), "after reading: " + bad);
            Check(design.Ornaments.Count <= TreeDesign.MaxLayers && design.Lights.Count <= TreeDesign.MaxLayers && design.Garlands.Count <= TreeDesign.MaxLayers, "too many layers");
            foreach (var layer in design.Ornaments) Check(layer.From <= layer.To, "from is above to");
        }
        string[] refused = [null, "", "  ", "hello", "{}", "[]", "null", "12", "{\"a\":1}", "{\"Tree\":{\"Style\":\"Palm\"}}", "{\"Tree\":{\"Color\":\"reddish\"}}", "{\"Tree\":{\"Color\":null}}", "{\"Tree\":[1]}", "{\"Tree\":{\"Height\":\"NaN\"}}", "{\"Tree\":", "{\"Ornaments\":{}}", "{\"Ornaments\":[{\"Count\":99999999999}]}"];
        string before = Session.Json;
        foreach (var text in refused)
        {
            Check(!DesignFiles.TryParse(text, out _, out string problem) && !string.IsNullOrEmpty(problem), $"accepted {text}");
            Check(!Hud.Accept(text, pasted: true) && Session.Json == before, $"a bad paste changed the design: {text}");
        }
    }

    // --- the shape ---

    private void Shapes()
    {
        var variants = new Action<TreeOptions>[]
        {
            _ => { }, t => { t.Height = 0.6f; t.Width = 0.3f; }, t => { t.Height = 4; t.Width = 3; }, t => { t.Height = 0.6f; t.Width = 3; t.Trunk = 1; }, t => { t.Height = 4; t.Width = 0.3f; },
            t => { t.Layers = 5; t.Density = 0.3f; }, t => { t.Layers = 30; t.Density = 1.6f; t.Height = 4; t.Width = 3; }, t => t.Droop = -30, t => t.Droop = 45, t => { t.Irregularity = 1; t.Fullness = -1; }, t => { t.Irregularity = 0; t.Fullness = 1; }, t => t.Seed = int.MaxValue,
        };
        foreach (var style in Enum.GetValues<TreeStyle>())
            for (int v = 0; v < variants.Length; v++)
            {
                var options = new TreeOptions { Style = style };
                variants[v](options);
                var shape = TreeShape.Build(options);
                string name = $"{style} variant {v}";
                Check(shape.HangPoints.Count > 0, $"{name}: nothing to hang on");
                Check(shape.HangPoints.All(p => p.Position.IsFinite() && p.Outward.IsFinite() && p.Height is >= 0 and <= 1 && p.Depth is >= 0 and <= 1), $"{name}: bad hang points");
                Check(shape.Branches.All(b => b.Points.All(p => p.IsFinite()) && float.IsFinite(b.Length) && b.Length > 0), $"{name}: bad branches");
                Check(shape.Twigs.All(t => t.From.IsFinite() && t.To.IsFinite() && t.Up.IsFinite()), $"{name}: bad twigs");
                Check(!TreeShape.HasNeedles(style) || shape.Twigs.Count > 0, $"{name}: no twigs");
                Check(shape.MaxRadius > 0 && shape.MaxRadius < options.Width, $"{name}: radius {shape.MaxRadius} for a width of {options.Width}");
                for (float height = 0; height <= 1; height += 0.125f)
                    for (float angle = -7; angle < 7; angle += 0.9f)
                    {
                        float radius = shape.Radius(height, angle);
                        Check(float.IsFinite(radius) && radius > 0 && shape.SurfacePoint(height, angle).IsFinite() && shape.SurfaceNormal(height, angle).IsFinite(), $"{name}: bad surface at {height}, {angle}");
                    }
                foreach (float height in new[] { 0.1f, 0.4f, 0.7f })
                {
                    var origin = TreeShape.Direction(1) * 6 + Vector3.Up * shape.Y(height);
                    bool hit = shape.Raycast(origin, -TreeShape.Direction(1), out float at, out float angle, out var point);
                    Check(hit && Math.Abs(at - height) < 0.02f && Math.Abs(Mathf.AngleDifference(angle, 1)) < 0.05f && point.IsFinite(), $"{name}: a ray from outside misses at {height}");
                }
                Check(!shape.Raycast(new(0, 10, 6), Vector3.Up, out _, out _, out _), $"{name}: a ray to the sky hits");
                Check(TreeDesign.Key(TreeShape.Build(options).HangPoints.Count) == TreeDesign.Key(shape.HangPoints.Count), $"{name}: not the same twice");
            }
    }

    // --- undo and files ---

    private void UndoRedo()
    {
        var session = new Session(Presets.All[0].Design());
        string start = session.Json;
        Check(!session.CanUndo && !session.CanRedo && !session.IsDirty, "a new session is not clean");
        for (int i = 1; i <= 10; i++) { session.Design.Tree.Height = 1 + i * 0.1f; session.Edited("Tree.Height"); }
        session.EndStep();
        Check(session.IsDirty && session.CanUndo, "an edit is not noticed");
        string high = session.Json;
        session.Design.Tree.Height = 3; session.Edited("Tree.Height"); session.EndStep();
        session.Undo();
        Check(session.Json == high && session.Design.ToJson() == high, "a second drag of the same slider is not its own step");
        session.Undo();
        Check(session.Json == start && !session.CanUndo && !session.IsDirty, "a drag is not one step");
        session.Redo();
        Check(session.Json == high && session.CanRedo, "redo");
        session.Design.Tree.Seed = 9; session.Edited();
        Check(!session.CanRedo, "redo stays after an edit");
        session.Undo();
        session.Design.Tree.Height = 1.2f; session.Edited("Tree.Height"); session.Design.Tree.Height = 2; session.Edited("Tree.Height"); session.EndStep();
        session.Undo();
        Check(session.Json == start, "a drag that ends where it began counts as a step");
        session.Edited();
        Check(session.CanRedo, "an edit that changes nothing counts");
        session.Load(Presets.Find("Nordic").Design());
        Check(session.Design.Name == "Nordic" && !session.IsDirty, "load");
        session.Undo();
        Check(session.Json == start, "a preset cannot be undone");
        session.Reset();
        Check(session.Design.Ornaments.Count == 0, "reset");
        for (int i = 0; i < Session.MaxSteps + 50; i++) { session.Design.Tree.Seed = 1000 + i; session.Edited(); }
        int steps = 0;
        while (session.CanUndo) { session.Undo(); steps++; }
        Check(steps == Session.MaxSteps, $"{steps} steps are kept");
        session.Undo();
    }

    private void Files()
    {
        Check(DesignFiles.List().Count == 0, "the test folder is not empty");
        var design = Presets.Find("Candy").Design();
        foreach (var name in new[] { "Candy", "a/b\\c:*?", "CON", "..", "Weihnachten für Zoë", new string('x', 60) })
        {
            design.Name = name;
            string file = DesignFiles.Save(design);
            Check(Path.GetDirectoryName(file) == DesignFiles.Folder && File.Exists(file), $"\"{name}\" is saved outside the folder");
            Check(DesignFiles.TryLoad(file, out var read, out _) && read.ToJson() == design.ToJson(), $"\"{name}\" is not read back");
        }
        Check(DesignFiles.List().Count == 6, "the list of saved designs");
        foreach (var file in DesignFiles.List()) DesignFiles.Delete(file);
        Check(DesignFiles.List().Count == 0, "delete");
        Check(!DesignFiles.TryLoad(Path.Combine(DesignFiles.Folder, "none.json"), out _, out string problem) && problem != "", "a missing file");

        var session = new Session(design);
        session.Design.Tree.Seed = 3; session.Edited();
        session.Saved("a.json");
        Check(!session.IsDirty && session.File == "a.json", "saved is still dirty");
        session.Design.Tree.Seed = 4; session.Edited();
        Check(session.IsDirty, "changed after saving is not dirty");
        session.Undo();
        Check(!session.IsDirty && session.File == "a.json", "back to the saved state is dirty");

        string pictures = Photographer.Folder;
        Photographer.Folder = Path.Combine(DesignFiles.Root, "pictures");
        using (var image = Image.CreateEmpty(4, 4, false, Image.Format.Rgb8))
        {
            string first = Photographer.Save(image, "a/b"), second = Photographer.Save(image, "a/b");
            Check(first != second && File.Exists(first) && File.Exists(second), "two pictures in the same second");
        }
        Photographer.Folder = pictures;

        DesignFiles.SaveLast(design.ToJson());
        Check(DesignFiles.LoadLast()?.ToJson() == design.ToJson(), "the last design");
        DesignFiles.SaveSettings(new Settings { PickedQuality = Quality.Levels.Low, PanelOpen = false });
        Check(DesignFiles.LoadSettings() is { PickedQuality: Quality.Levels.Low, PanelOpen: false }, "the settings");
        // files of older versions: High was the default, only another one was picked
        foreach (var (old, now) in new (string, Quality.Levels?)[] { ("High", null), ("Medium", Quality.Levels.Medium), ("Low", Quality.Levels.Low) })
        {
            File.WriteAllText(Path.Combine(DesignFiles.Root, "settings.json"), $"{{ \"Quality\": \"{old}\", \"SeenHint\": true }}");
            string copy = DesignFiles.SaveCopy(Presets.All[1].Design().ToJson()), again = DesignFiles.SaveCopy(Presets.All[1].Design().ToJson());
            Check(copy != again && DesignFiles.TryLoad(copy, out var kept, out _) && kept.ToJson() == Presets.All[1].Design().ToJson() && DesignFiles.List().Contains(copy), "a copy of an unsaved design is not kept beside the others");
            File.Delete(copy); File.Delete(again);
            Check(!DesignFiles.LoadSettings().SeenTour, "the hint of an older version counts as the one at the tutorial");
            Check(DesignFiles.LoadSettings().PickedQuality == now, $"the quality {old} of an older version is read as {DesignFiles.LoadSettings().PickedQuality}");
        }
        File.WriteAllText(Path.Combine(DesignFiles.Root, "settings.json"), "{ broken"); File.WriteAllText(Path.Combine(DesignFiles.Root, "last.json"), "{ broken");
        Check(DesignFiles.LoadSettings() is { PickedQuality: null, PanelOpen: true } && DesignFiles.LoadLast() == null, "damaged files are not ignored");
    }

    private void TypedNumbers()
    {
        OptionAttribute metres = new("m", 0.6, 4, 0.05) { Unit = "m" }, share = new("%", 0, 1, 0.05) { Unit = "%" }, count = new("n", 0, 300, 1);
        Expect(metres, "2,35 m", false, 2.35); Expect(metres, "180cm", false, 1.8); Expect(metres, "99", false, 4); Expect(share, "35 %", false, 0.35); Expect(share, "-5", false, 0); Expect(count, "12.6", true, 13);
        Expect(metres, "３．１", false, 3.1); Expect(metres, "3．5", false, 3.5); Expect(metres, "3。5", false, 3.5); Expect(metres, "３，５　ｍ", false, 3.5); Expect(metres, "３１０ｃｍ", false, 3.1); Expect(share, "４０％", false, 0.4);
        foreach (var bad in new[] { "", "abc", "%", "--", "1.2.3" }) Check(!NumberField.TryParse(metres, bad, false, out _), $"\"{bad}\" is taken for a number");
        Check(NumberField.Format(metres, 2.2f, false) == "2.2\u00a0m" && NumberField.Format(share, 0.35f, false) == "35%" && NumberField.Format(count, 40, true) == "40", "numbers are not written nicely");

        void Expect(OptionAttribute option, string text, bool whole, double value) =>
            Check(NumberField.TryParse(option, text, whole, out double read) && Math.Abs(read - value) < 1e-6, $"\"{text}\" is read as {read}");
    }

    // --- the interface ---

    private async Task EveryOption()
    {
        var design = Presets.Find("Grand hall").Design();
        Session.Load(design);
        await Frames();
        foreach (var section in Enum.GetValues<DesignPanel.Section>())
        {
            Hud.Panel.Open(section);
            await Frames(1);
            var inspector = Hud.Panel.InspectorOf(section);
            var type = inspector.Target.GetType();
            foreach (var (property, option) in DesignRules.OptionsOf(type))
            {
                if (property.Name == "Enabled") continue; // the eye of the card, tested with the layers
                var row = inspector.Rows.FirstOrDefault(r => r.Property.Name == property.Name);
                Check(row != null, $"{type.Name}.{property.Name} has no control");
                if (row == null) continue;
                Check(row.Caption.Text == option.Label && row.Caption.TooltipText.Contains(option.Tip), $"{type.Name}.{property.Name} has no name or tip");
                object value = property.GetValue(inspector.Target);
                var others = value switch
                {
                    float f => new object[] { (float)option.Min, (float)option.Max, f },
                    int i => option.IsSeed ? [i + 1, i] : [(int)option.Min, (int)option.Max, i],
                    bool b => [!b, b],
                    Color c => [c.Inverted(), c],
                    List<Color> list => [new List<Color> { Colors.Red, Colors.Blue, Colors.Green }, list],
                    _ => [.. Enum.GetValues(property.PropertyType).Cast<object>(), value],
                };
                foreach (var other in others)
                {
                    string before = Session.Json;
                    row.Set(other, true);
                    Check(Equals(property.GetValue(inspector.Target), other), $"{type.Name}.{property.Name} does not take {other}");
                    Check(Session.Json == Session.Design.ToJson() && (Session.Json != before || TreeDesign.Key(other) == TreeDesign.Key(value) || before.Contains(TreeDesign.Key(other))), $"{type.Name}.{property.Name} = {other} does not reach the design");
                }
                await Frames(1);
                UseControl(row, inspector, option);
                row.Set(value, true);
            }
        }
        // the colours of a tree follow its type until the user picks others
        Session.Load(new TreeDesign());
        Hud.Panel.Open(DesignPanel.Section.Tree);
        var tree = Hud.Panel.InspectorOf(DesignPanel.Section.Tree);
        var style = tree.Rows.First(r => r.Property.Name == nameof(TreeOptions.Style)); var color = tree.Rows.First(r => r.Property.Name == nameof(TreeOptions.Color));
        style.Set(TreeStyle.Tinsel, true);
        Check(DesignRules.Same(Session.Design.Tree.Color, TreeStyles.DefaultColor(TreeStyle.Tinsel)) && DesignRules.Same(Session.Design.Tree.TipColor, TreeStyles.DefaultTipColor(TreeStyle.Tinsel)), "the colours do not follow the type");
        color.Set(Colors.Purple, true);
        style.Set(TreeStyle.Pine, true);
        Check(DesignRules.Same(Session.Design.Tree.Color, Colors.Purple) && DesignRules.Same(Session.Design.Tree.TipColor, TreeStyles.DefaultTipColor(TreeStyle.Pine)), "a colour the user picked is lost");
        // conditions
        Check(tree.Rows.First(r => r.Property.Name == nameof(TreeOptions.NeedleLength)).Visible, "needle length is hidden for a pine");
        style.Set(TreeStyle.Paper, true);
        Check(!tree.Rows.First(r => r.Property.Name == nameof(TreeOptions.NeedleLength)).Visible, "needle length shows for paper");
        var lights = new LightString { Path = LightPath.Scattered };
        Check(!DesignRules.IsShown(lights, typeof(LightString).GetProperty(nameof(LightString.WireColor))), "the wire's color shows without a wire");
        // from and to push each other
        Session.Load(Presets.All[0].Design());
        Hud.Panel.Open(DesignPanel.Section.Ornaments);
        Hud.Panel.InspectorOf(DesignPanel.Section.Ornaments).Rows.First(r => r.Property.Name == "From").Set(0.99f, true);
        Check(Session.Design.Ornaments[0].To == 0.99f, "from can be above to");
        await Frames();
    }

    // moves the control itself, as the mouse and the keys do, instead of setting the value behind it
    private void UseControl(OptionRow row, Inspector inspector, OptionAttribute option)
    {
        string name = $"{inspector.Target.GetType().Name}.{row.Property.Name}";
        double Value() => Convert.ToDouble(row.Property.GetValue(inspector.Target));
        if (row is NumberRow number)
        {
            foreach (var (share, wanted) in new[] { (0f, option.Min), (0.5f, double.NaN), (1f, option.Max) })
            {
                var at = new Vector2(share * number.Slider.Size.X, 5);
                try
                {
                    number.Slider._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, Position = at });
                    number.Slider._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false, Position = at });
                }
                catch (Exception e) { Check(false, $"{name}: the slider throws {e.Message}"); return; }
                Check(Math.Abs(Value() - (double.IsNaN(wanted) ? number.Slider.Value : wanted)) < 1e-4, $"{name}: the slider at {share} gives {Value()}");
            }
            if (row.IsVisibleInTree()) Type(number.Field, option.Min);
        }
        else if (row is SeedRow seed)
        {
            double before = Value();
            for (int i = 0; i < 3 && Value() == before; i++) seed.Dice.EmitSignal(BaseButton.SignalName.Pressed);
            Check(Value() != before, $"{name}: the dice do nothing");
            if (row.IsVisibleInTree()) Type(seed.Field, 1234);
        }
        else if (row is SwitchRow flip)
        {
            double before = Value();
            flip.Switch._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true });
            flip.Switch._GuiInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = false });
            Check(Value() != before, $"{name}: the switch does nothing");
        }

        void Type(NumberField field, double wanted)
        {
            field.GrabFocus();
            field.Text = NumberField.Number(option, wanted, false);
            field.ReleaseFocus();
            Check(Math.Abs(Value() - wanted) < 1e-4, $"{name}: typing {wanted} gives {Value()}");
        }
    }

    private async Task MouseAndKeys()
    {
        Session.Start(Presets.All[0].Design(), null);
        var panel = Hud.Panel;
        if (!panel.IsOpen) panel.Toggle();
        panel.Open(DesignPanel.Section.Tree);
        await Frames(4);
        var height = (NumberRow)panel.InspectorOf(DesignPanel.Section.Tree).Rows.First(r => r.Property.Name == nameof(TreeOptions.Height));
        string start = Session.Json;

        // a drag of a slider
        var slider = height.Slider.GetGlobalRect();
        var from = new Vector2(slider.Position.X + 20, slider.GetCenter().Y);
        Button(from, true);
        for (int i = 1; i <= 8; i++) { Motion(from + new Vector2(8 * i, 0), new(8, 0), MouseButtonMask.Left); await Frames(1); }
        Check(height.Slider.Dragging, "the slider is not dragged");
        Button(from + new Vector2(64, 0), false);
        await Frames(1);
        float dragged = Session.Design.Tree.Height;
        Check(Session.Json != start && dragged > 2, $"dragging the slider gives {dragged}");
        Check(_main.Stage.Shape.Height == dragged, "the stage does not follow");
        Press(Key.Z, ctrl: true);
        Check(Session.Json == start && !Session.CanUndo, "Ctrl+Z does not take the whole drag back");
        Press(Key.Y, ctrl: true);
        Check(Session.Design.Tree.Height == dragged, "Ctrl+Y");
        await Frames();

        // typing a value; keys do nothing else meanwhile
        var field = height.Field.GetGlobalRect().GetCenter();
        Click(field);
        await Frames(1);
        Check(height.Field.HasFocus(), "a click does not start typing");
        string untouched = Session.Json;
        Press(Key.R, text: 'r'); Press(Key.L, text: 'l');
        Check(Session.Json == untouched, "keys act while typing");
        height.Field.SelectAll();
        foreach (var (key, text) in new[] { (Key.Key3, '3'), (Key.Comma, ','), (Key.Key1, '1') }) Press(key, text: text);
        Press(Key.Enter);
        await Frames(1);
        Check(Math.Abs(Session.Design.Tree.Height - 3.1f) < 1e-4f && !height.Field.HasFocus(), $"typing 3,1 gives {Session.Design.Tree.Height}");
        Check(height.Field.Text == "3.1\u00a0m", $"the field shows {height.Field.Text}");

        // a double click on the name resets
        var caption = height.Caption.GetGlobalRect().Position + new Vector2(10, 10);
        Click(caption); Button(caption, true, doubleClick: true); Button(caption, false);
        Check(Session.Design.Tree.Height == new TreeOptions().Height, "a double click does not reset");

        // keys of the view
        float light = Session.Design.Scene.Light;
        Press(Key.L); Check(Session.Design.Scene.Light == 0, "L does not put the lights out");
        Press(Key.L); Check(Session.Design.Scene.Light == light, "L does not bring the light back");
        Press(Key.Space); Check(Session.Design.Scene.Turntable != 0, "Space does not turn");
        Press(Key.Space); Check(Session.Design.Scene.Turntable == 0, "Space does not stop");
        Press(Key.Tab); Check(!panel.IsOpen && _main.Camera.Covered < 0.1f, "Tab does not close the panel");
        Press(Key.Tab); Check(panel.IsOpen && _main.Camera.Covered > 0.2f, "Tab does not open the panel");
        Press(Key.H); Check(!panel.IsVisibleInTree() && _main.Camera.Covered == 0, "H does not hide the interface");
        Press(Key.Escape); Check(panel.IsVisibleInTree(), "Esc does not bring the interface back");
        string old = Session.Json;
        Press(Key.R); Check(Session.Json != old, "R does not surprise");
        Press(Key.Z, ctrl: true); Check(Session.Json == old, "a surprise cannot be undone");
        Press(Key.F1); Check(Hud.Overlay.IsOpen, "F1 does not help");
        Press(Key.R); Check(Session.Json == old, "keys act behind a dialog");
        Press(Key.Escape); Check(!Hud.Overlay.IsOpen, "Esc does not close the help");
        await Frames();

        // the view turns with the mouse beside the panel, not on it
        float yaw = _main.Camera.Yaw;
        Drag(new(200, 500), new(260, 500)); Check(_main.Camera.Yaw == yaw, "a drag on the panel turns the view");
        Drag(new(1000, 500), new(1100, 500)); Check(_main.Camera.Yaw != yaw, "a drag beside the panel does not turn the view");
        Press(Key.Home); Check(_main.Camera.Yaw % 360 == 0, "Home does not reset the view");

        // every dialog opens and closes
        foreach (var show in new Action[] { Hud.ShowPresets, Hud.ShowOpen, Hud.ShowSave, Hud.ShowHelp })
        {
            show(); await Frames();
            Check(Hud.Overlay.IsOpen, "a dialog does not open");
            Click(new(5, 895)); await Frames();
            Check(!Hud.Overlay.IsOpen, "a click outside does not close a dialog");
        }
        // a palette and a colour
        panel.Open(DesignPanel.Section.Ornaments);
        await Frames();
        var colors = (PaletteRow)panel.InspectorOf(DesignPanel.Section.Ornaments).Rows.First(r => r is PaletteRow);
        colors.OpenPalettes(); await Frames(); Hud.Overlay.CloseAll();
        for (int i = colors.Editor.Colors.Count; i < TreeDesign.MaxColors; i++) { colors.Editor.Open(i); await Frames(1); Hud.Overlay.CloseAll(); }
        Check(Session.Design.Ornaments[0].Colors.Count == TreeDesign.MaxColors, "colors cannot be added");
        await Frames();
    }

    private async Task LayerLists()
    {
        Session.Load(Presets.BareTree.Design());
        foreach (var section in new[] { DesignPanel.Section.Ornaments, DesignPanel.Section.Lights, DesignPanel.Section.Garlands })
        {
            Hud.Panel.Open(section);
            var layers = Hud.Panel.LayersOf(section);
            IList List() => section switch { DesignPanel.Section.Ornaments => Session.Design.Ornaments, DesignPanel.Section.Lights => Session.Design.Lights, _ => Session.Design.Garlands };
            await Frames();
            for (int i = 0; i < TreeDesign.MaxLayers + 2; i++) { Find(layers, "Add").EmitSignal(BaseButton.SignalName.Pressed); if (List().Count > TreeDesign.MaxLayers) break; if (Find(layers, "Add").Disabled) break; }
            Check(List().Count == TreeDesign.MaxLayers && Find(layers, "Add").Disabled, $"{section}: {List().Count} layers");
            await Frames();
            Tool("Delete").EmitSignal(BaseButton.SignalName.Pressed);
            Check(List().Count == TreeDesign.MaxLayers - 1 && layers.Selected == List().Count - 1, $"{section}: delete");
            Tool("Duplicate").EmitSignal(BaseButton.SignalName.Pressed);
            Check(List().Count == TreeDesign.MaxLayers && layers.Inspector.Target == List()[layers.Selected], $"{section}: duplicate");
            object moved = List()[layers.Selected];
            Tool("Move up").EmitSignal(BaseButton.SignalName.Pressed);
            Check(List()[TreeDesign.MaxLayers - 2] == moved && layers.Inspector.Target == moved, $"{section}: move up");
            var card = layers.FindChildren("*", "", true, false).OfType<LayerCard>().First();
            card.FindChildren("*", "", true, false).OfType<Button>().First().EmitSignal(BaseButton.SignalName.Pressed);
            Check(!LayerSection.IsOn(List()[0]), $"{section}: the eye does not hide");
            while (List().Count > 0) Tool("Delete").EmitSignal(BaseButton.SignalName.Pressed);
            await Frames();
            Session.Undo();
            Check(List().Count == 1, $"{section}: delete cannot be undone");
            await Frames();

            Button Tool(string tip) => layers.FindChildren("*", "", true, false).OfType<Button>().First(b => b.TooltipText == tip);
        }

        static Button Find(Node node, string text) => node.FindChildren("*", "", true, false).OfType<Button>().First(b => b.Text.StartsWith(text));
    }

    private async Task HangingByHand()
    {
        Session.Load(Presets.BareTree.Design());
        Hud.Panel.Open(DesignPanel.Section.Ornaments);
        Hud.Hang.Turn(true);
        _main.Camera.Reset(); await Frames(); _main.Camera.Snap();
        var view = _main.GetViewport().GetVisibleRect().Size;
        Vector2 middle = new((1 + _main.Camera.Covered) / 2 * view.X, view.Y * 0.55f), beside = new(view.X - 40, view.Y * 0.5f);
        Motion(middle, Vector2.Zero, 0);
        Click(middle);
        Check(Session.Design.Placed.Count == 1, "a click on the tree does not hang");
        await Frames();
        Click(beside);
        Check(Session.Design.Placed.Count == 1, "a click beside the tree hangs");
        float yaw = _main.Camera.Yaw;
        Drag(beside, beside - new Vector2(100, 0));
        Check(_main.Camera.Yaw != yaw && Session.Design.Placed.Count == 1, "a drag in the empty space does not turn the view");
        _main.Camera.Reset(); _main.Camera.Snap();
        var ornament = Session.Design.Placed[0];
        var size = ornament.Size / 100;
        // the ornament hangs a little under the point that was clicked
        var on = _main.Camera.UnprojectPosition(_main.Stage.Shape.SurfacePoint(ornament.Height, ornament.Angle)) + new Vector2(0, 3);
        int picked = -1;
        for (int i = 0; i < 40 && picked < 0; i++, on.Y += 3) picked = _main.Stage.Ornaments.PickPlaced(_main.Camera.ProjectRayOrigin(on), _main.Camera.ProjectRayNormal(on));
        if (picked < 0) GD.Print($"      skipped moving and removing: the ornaments cannot be picked here ({size} m)");
        else
        {
            float angle = ornament.Angle; string before = Session.Json;
            Drag(on, on + new Vector2(60, -40));
            Check(Session.Design.Placed.Count == 1 && Session.Design.Placed[0].Angle != angle, "a drag does not move an ornament");
            Session.Undo();
            Check(Session.Json == before, "moving is not one step");
            await Frames();
            Button(on, true, MouseButton.Right); Button(on, false, MouseButton.Right);
            Check(Session.Design.Placed.Count == 0, "a right click does not take it off");
            Session.Undo();
        }
        Hud.Hang.RemoveAll();
        Check(Session.Design.Placed.Count == 0, "remove all");
        Session.Undo();
        Check(Session.Design.Placed.Count == 1, "remove all cannot be undone");
        Press(Key.Escape);
        Check(!Hud.Hang.On, "Esc does not end hanging");
        await Frames();
    }

    // each of these went wrong once
    private async Task ReportedBugs()
    {
        // work that was not saved is still not saved after a restart
        var design = Presets.Find("Candy").Design();
        string file = DesignFiles.Save(design);
        design.Tree.Height += 0.1f;
        var session = new Session(TreeDesign.FromJson(design.ToJson()));
        session.Restore(file);
        Check(session.IsDirty && session.File == file, "a restored design forgets its file or counts as saved");
        session.Saved(file); session.Forget(file); DesignFiles.Delete(file);
        Check(session.IsDirty, "a design whose file was deleted counts as saved");
        session = new Session(Presets.All[0].Design()); session.Restore(null);
        Check(!session.IsDirty, "an unchanged preset counts as unsaved after a restart");
        File.WriteAllText(Path.Combine(DesignFiles.Root, "last.json"), "{ broken");
        DesignFiles.LoadLast();
        Check(File.Exists(Path.Combine(DesignFiles.Root, "last.damaged.json")), "a damaged last design is not kept");
        design.Name = "a" + string.Concat(Enumerable.Repeat("\U0001F384", 40));
        string name = TreeDesign.FromJson(design.ToJson()).Name;
        Check(name == design.Name, "a name of emoji is cut");

        // the lights come back as they were before the slider went down to zero
        Session.Load(Presets.All[0].Design());
        var scene = Session.Design.Scene; float light = scene.Light;
        foreach (float value in new[] { 0.2f, 0.02f, 0 }) { scene.Light = value; Session.Edited("light"); }
        Session.EndStep();
        Press(Key.L);
        Check(Mathf.IsEqualApprox(Session.Design.Scene.Light, light), $"L brings back {Session.Design.Scene.Light} instead of {light}");

        // narrow bands of vertical strands, on every kind of tree
        design = new TreeDesign { Name = "Narrow bands", Lights = { new() { Path = LightPath.Vertical, Count = 20 } } };
        foreach (var style in new[] { TreeStyle.Fir, TreeStyle.Paper, TreeStyle.Planks })
        {
            design.Tree.Style = style;
            var tree = TreeShape.Build(design.Tree);
            foreach (float turns in new[] { 2f, 4, 6, 9, 12 })
                for (int i = 0; i <= 20; i++)
                {
                    var string0 = design.Lights[0]; string0.Turns = turns; string0.From = string0.To = 0.05f * i;
                    try { _main.Stage.LightStrings.Update(design, tree, true); _checks++; }
                    catch (ArgumentException) { Check(false, $"{style}, {turns} strands at {i * 5} % throw"); }
                }
        }

        // a colour does not lay the ornaments again
        Session.Load(Presets.All[0].Design()); _main.Stage.Refresh();
        var shape = _main.Stage.Shape;
        Session.Design.Tree.Color = Colors.Purple; Session.Edited(); _main.Stage.Refresh();
        Check(_main.Stage.Shape == shape && shape.Options.Color == Colors.Purple, "a colour builds the tree again");

        // what hangs by hand hangs from something, above the floor, and only in front of the tree can it be reached
        foreach (var style in new[] { TreeStyle.Planks, TreeStyle.Fir })
        {
            design = new TreeDesign { Name = "By hand", Tree = { Style = style, Trunk = 0.1f, Layers = 7, Density = 0.5f } };
            for (int i = 0; i < 40; i++) design.Placed.Add(new() { Type = (OrnamentType)(i % 12), Size = 6 + i % 12, Height = 0.025f * i, Angle = i * 2.4f });
            shape = TreeShape.Build(design.Tree);
            var placer = new OrnamentPlacer(shape); var hung = new List<Hung>();
            foreach (var o in design.Placed)
            {
                var model = OrnamentModel.Build(o.Type, 0.5f);
                var place = placer.Place(o, model, hung); hung.Add(place);
                Check(shape.HangPoints.Min(h => h.Position.DistanceTo(place.Hook)) < 0.001f, $"{style}: a {o.Type} hangs from nothing");
                Check(place.Top.Y + model.Lowest * place.Size > 0, $"{style}: a {o.Type} goes through the floor");
            }
        }
        design = Presets.BareTree.Design();
        design.Placed.Add(new() { Height = 0.3f, Angle = -Mathf.Pi / 2 });
        Session.Load(design); _main.Stage.Refresh();
        var behind = _main.Stage.Ornaments.PlacedPosition(0);
        Check(_main.Stage.Ornaments.PickPlaced(behind + Vector3.Back * 5, Vector3.Forward) == -1, "an ornament is picked through the tree");
        Check(_main.Stage.Ornaments.PickPlaced(behind + Vector3.Forward * 5, Vector3.Back) == 0, "an ornament is not picked from its own side");
        await Frames();
    }

    private async Task StageBuilds()
    {
        var designs = Presets.All.Select(p => p.Design()).ToList();
        for (int seed = 1; seed <= 12; seed++) designs.Add(RandomDesign.Make(seed));
        foreach (var style in Enum.GetValues<TreeStyle>())
        {
            designs.Add(Extreme(style, 0.6f, 0.3f, 1)); designs.Add(Extreme(style, 4, 3, 0));
        }
        // many hung by hand, on a bare and on a usual tree
        foreach (var crowd in new[] { Presets.BareTree.Design(), Presets.All[0].Design() })
        {
            crowd.Name += " by hand";
            for (int i = 0; i < 288; i++) crowd.Placed.Add(new() { Height = i / 300f, Angle = i });
            designs.Add(crowd);
        }
        foreach (var design in designs)
        {
            var clock = Stopwatch.StartNew();
            Session.Load(design);
            _main.Stage.Refresh();
            GD.Print($"      {design.Name}: {clock.ElapsedMilliseconds} ms");
            Check(_main.Stage.Shape.Height == design.Tree.Height, $"{design.Name} is not shown");
            await Frames();
            foreach (var error in _errors.Take()) Check(false, $"{design.Name}: engine error: {error}");
        }
    }

    // everything there is, all at one end of its range
    private static TreeDesign Extreme(TreeStyle style, float height, float width, float ends)
    {
        var design = new TreeDesign { Name = $"Extreme {style} {height} m", Tree = { Style = style, Height = height, Width = width, Snow = 1, Sparkle = 1 }, Base = { Gifts = 40, Train = true, GiftSize = 2 } };
        foreach (var type in Enum.GetValues<OrnamentType>())
            design.Ornaments.Add(new() { Type = type, Count = type == OrnamentType.Ball ? 300 : 30, Size = ends > 0 ? 25 : 2, From = ends, To = ends, Finish = (Finish)((int)type % 5), Pattern = (Pattern)((int)type % 7), Placement = (Placement)((int)type % 5) });
        foreach (var bulb in Enum.GetValues<BulbType>())
            design.Lights.Add(new() { Bulb = bulb, Count = bulb == BulbType.Mini ? 600 : 5, Path = (LightPath)((int)bulb % 4), Effect = (LightEffect)((int)bulb % 8), From = 0.5f * ends, To = 0.5f * ends });
        foreach (var type in Enum.GetValues<GarlandType>())
            design.Garlands.Add(new() { Type = type, Thickness = ends > 0 ? 15 : 0.5f, Path = (GarlandPath)((int)type % 2), Turns = ends > 0 ? 14 : 1, From = ends, To = ends });
        return design;
    }

    // --- simulated input ---

    private void Send(InputEvent input) => _main.GetViewport().PushInput(input, true);

    private void Button(Vector2 at, bool pressed, MouseButton button = MouseButton.Left, bool doubleClick = false)
    {
        var mask = button == MouseButton.Left ? MouseButtonMask.Left : MouseButtonMask.Right;
        Send(new InputEventMouseButton { Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = pressed, DoubleClick = doubleClick, ButtonMask = pressed ? mask : 0 });
    }

    private void Motion(Vector2 at, Vector2 by, MouseButtonMask mask) => Send(new InputEventMouseMotion { Position = at, GlobalPosition = at, Relative = by, ButtonMask = mask });
    private void Click(Vector2 at) { Button(at, true); Button(at, false); }

    private void Drag(Vector2 from, Vector2 to)
    {
        Button(from, true);
        for (int i = 1; i <= 5; i++) Motion(from.Lerp(to, i / 5f), (to - from) / 5, MouseButtonMask.Left);
        Button(to, false);
    }

    private void Press(Key key, bool ctrl = false, char text = '\0')
    {
        Send(new InputEventKey { Keycode = key, PhysicalKeycode = key, CtrlPressed = ctrl, Unicode = text, Pressed = true });
        Send(new InputEventKey { Keycode = key, PhysicalKeycode = key, CtrlPressed = ctrl, Pressed = false });
    }

    /// <summary>Collects the errors and warnings of the engine, which do not throw.</summary>
    private sealed partial class ErrorCounter : Logger
    {
        private readonly List<string> _messages = new();

        public void Clear() { lock (_messages) _messages.Clear(); }
        public List<string> Take() { lock (_messages) { var all = _messages.ToList(); _messages.Clear(); return all; } }

        public override void _LogError(string function, string file, int line, string code, string rationale, bool editorNotify, int errorType, Godot.Collections.Array<ScriptBacktrace> scriptBacktraces)
        {
            lock (_messages) _messages.Add($"{(rationale == "" ? code : rationale)} ({file}:{line})");
        }
    }
}
