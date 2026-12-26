using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>The runs that make pictures and quit.</summary>
public static class Automation
{
    private static readonly Vector2I PreviewSize = new(480, 600);

    public static async Task TakeScreenshot(Main main, CommandLine line)
    {
        if (main.Hud != null) await Arrange(main, line);
        await Wait(main, line.Number("time", 1));
        await main.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        string path = line.Get("screenshot");
        Write(main.GetViewport().GetTexture().GetImage(), path);
        GD.Print($"saved {path}  fps {Engine.GetFramesPerSecond()}  primitives {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame)}  draw calls {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)}");
    }

    public static async Task TakePhoto(Main main, CommandLine line)
    {
        var options = new PhotoOptions();
        options.Begin(main.Camera, main.Session.Design.Scene);
        line.SetOptions(options);
        using var image = await Photographer.Take(main.Stage, options, options.Pixels(main.GetWindow().Size), line.Number("time", 1));
        Write(image, line.Get("photo"));
        GD.Print($"saved {line.Get("photo")}  {image.GetSize()}");
    }

    public static async Task ExportModel(Main main, CommandLine line)
    {
        var options = new ModelOptions();
        line.SetOptions(options);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var builder = ModelBuilder.Gather(main.Stage, options);
        var file = await Task.Run(builder.Build);
        if (Path.GetDirectoryName(line.Get("model")) is { Length: > 0 } folder) Directory.CreateDirectory(folder);
        File.WriteAllBytes(line.Get("model"), file.Data);
        GD.Print($"saved {line.Get("model")}  triangles {file.Triangles}  MB {file.Data.Length / 1e6:0.0}  seconds {watch.Elapsed.TotalSeconds:0.0}");
    }

    private static void Write(Image image, string path)
    {
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder) Directory.CreateDirectory(folder);
        if (image.SavePng(path) is var error && error != Error.Ok) throw new IOException($"Cannot write {path}: {error}");
    }

    // brings the interface into the state asked for
    private static async Task Arrange(Main main, CommandLine line)
    {
        var hud = main.Hud;
        await Wait(main, 0.1);
        if (Enum.TryParse<DesignPanel.Section>(line.Get("tab"), true, out var section)) hud.Panel.Open(section);
        if (line.Has("layer")) hud.Panel.LayersOf(hud.Panel.Current)?.Select((int)line.Number("layer", 0));
        if (line.Has("hang")) { hud.Panel.Open(DesignPanel.Section.Ornaments); hud.Hang.Turn(true); }
        if (line.Get("panel") == "closed") hud.Panel.Toggle();
        main.Camera.Snap();
        await Wait(main, 0.1);
        if (line.Has("scroll")) hud.Panel.ScrollTo((int)line.Number("scroll", 0));
        if (line.Has("hang"))
        {
            // the middle of the part of the window that is free, a little under the middle of the tree
            var view = main.GetViewport().GetVisibleRect().Size;
            hud.Hang.Hover(new((1 + main.Camera.Covered) / 2 * view.X, view.Y * 0.52f));
        }
        await Wait(main, 0.05);
        switch (line.Get("dialog"))
        {
            case "presets": hud.ShowPresets(); break;
            case "open": hud.ShowOpen(); break;
            case "save": hud.ShowSave(); break;
            case "help": hud.ShowHelp(); break;
            case "palette": Row<PaletteRow>(hud)?.OpenPalettes(); break;
            case "color": if (Row<PaletteRow>(hud) is { } palette) palette.Editor.Open(0); else Row<ColorRow>(hud)?.Open(); break;
            case "toast":
                hud.Toasts.Show(F("Saved {0}", main.Session.Design.Name), "save");
                hud.Toasts.Show(F("Nothing pasted. {0}", T("This is not a tree design.")), "close", isProblem: true);
                hud.Toasts.Show(F("Saved in Pictures, {0}: {1}", "Christmas trees", main.Session.Design.Name + " 2026-12-24 18.00.00.png"), "photo", T("Show", "file"), () => { });
                break;
            case "quality": hud.ShowQuality(); break;
            case "welcome": hud.SayWelcome(); break;
            case "tutorials": hud.ShowTutorials(); break;
            case "slow": hud.SaySlow(); break;
            case "language": hud.ShowLanguages(); break;
            case "model": hud.ShowExport(); break;
            case "photo":
                hud.OpenPhoto();
                line.SetOptions(hud.Photo.Options);
                hud.Photo.Refresh();
                hud.Photo.View.Camera.Snap();
                break;
        }
        if (Enum.TryParse<DesignPanel.Section>(line.Get("tour"), true, out var lesson))
        {
            hud.StartLesson(lesson);
            for (int i = 1; i < line.Number("step", 1); i++) hud.Tour.Turn(1);
            if (line.Has("show")) hud.Tour.Demonstrate();
            return;
        }
        if (!Enum.TryParse<TourStep>(line.Get("tour"), true, out var step)) return;
        hud.Tour.Begin();
        // there has to be something to go back from
        if (step == TourStep.Back) main.Session.Load(RandomDesign.Make(1));
        hud.Tour.Enter(step);
    }

    private static T Row<T>(Hud hud) where T : OptionRow
    {
        foreach (var row in hud.Panel.InspectorOf(hud.Panel.Current).Rows) if (row is T found && row.Visible) return found;
        return null;
    }

    public static async Task RenderPreviews(Main main, CommandLine line)
    {
        string folder = ProjectSettings.GlobalizePath("res://Previews");
        foreach (var preset in Presets.All.Append(Presets.BareTree))
        {
            if (line.Get("previews") != "" && preset.Id != Presets.IdOf(line.Get("previews"))) continue;
            main.Session.Load(preset.Design());
            using var image = await Photographer.Take(main.Stage, main.Camera, PreviewSize, 2, line.Number("time", 1.5));
            string path = Path.Combine(folder, preset.Id + ".png");
            Write(image, path);
            GD.Print("saved " + path);
        }
    }

    /// <summary>
    /// Tells how long presets take to draw, at every picture quality or only at that of --quality: the time of a whole frame and
    /// what the graphics processor needs of it. Run it with --disable-vsync, and with --gpu-index for another processor.
    /// </summary>
    public static async Task MeasureSpeed(Main main, CommandLine line)
    {
        var presets = line.Get("speed") == "" ? Presets.All : line.Get("speed").Split(',').Select(name => Presets.Find(name) ?? throw new ArgumentException($"No preset \"{name}\"")).ToArray();
        var levels = line.Has("quality") ? [Quality.Level] : Enum.GetValues<Quality.Levels>();
        var view = main.GetViewport().GetViewportRid();
        double seconds = line.Number("time", 1.5);
        RenderingServer.ViewportSetMeasureRenderTime(view, true);
        GD.Print($"{RenderingServer.GetVideoAdapterName()}, {RenderingServer.GetVideoAdapterType()}, {RenderingServer.GetCurrentRenderingMethod()}, {main.GetWindow().Size}, chosen automatically: {AutoQuality.Choose(new Settings())}");
        foreach (var preset in presets)
            foreach (var level in levels)
            {
                Quality.Set(level);
                main.Session.Load(preset.Design());
                main.Camera.Snap();
                await Wait(main, 1);
                ulong start = Time.GetTicksUsec(); int frames = 0; double graphics = 0;
                while (Time.GetTicksUsec() - start < seconds * 1e6 || frames < 5)
                {
                    await main.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    frames++; graphics += RenderingServer.ViewportGetMeasuredRenderTimeGpu(view);
                }
                double each = (Time.GetTicksUsec() - start) / 1e3 / frames;
                GD.Print(FormattableString.Invariant($"{preset.Name,-16} {level,-8} {each,7:0.0} ms  {1000 / each,6:0.0} fps  graphics {graphics / frames,7:0.0} ms  primitives {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame),9}  draw calls {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame),4}"));
            }
    }

    private static async Task Wait(Node node, double seconds) => await node.ToSignal(node.GetTree().CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);
}
