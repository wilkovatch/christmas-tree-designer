using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

namespace ChristmasTree;

/// <summary>The tests of what leaves the program: pictures and 3D models.</summary>
public sealed partial class SelfTest
{
    private async Task PhotoModeWorks()
    {
        var camera = _main.GetViewport().GetCamera3D() as OrbitCamera;
        Session.Load(Presets.All[0].Design());
        (camera.Yaw, camera.Pitch, camera.Zoom, camera.Target) = (400, 12, 0.8f, 0.6f); camera.Snap();
        await Frames();
        string design = Session.Design.ToJson();
        Press(Key.P); await Frames(3);
        if (Hud.Photo is not { } photo) { Check(false, "P does not open the photo mode"); return; }
        var options = photo.Options;
        Check(_main.GetViewport().Disable3D && camera.IsHeld, "the usual view goes on behind the picture");
        Check(!Hud.Panel.IsVisibleInTree(), "the panel stays beside the photo mode");
        Check(Math.Abs(options.Yaw - 40) < 0.01f && options.Pitch == 12 && options.Zoom == 0.8f && options.Target == 0.6f, "the picture does not begin with the view on the screen");
        Check(options.Exposure == Session.Design.Scene.Exposure && options.Bloom == Session.Design.Scene.Bloom, "the picture does not begin with the effects of the design");

        bool Shows(string name) => photo.Inspector.Rows.First(r => r.Property.Name == name).IsVisibleInTree();
        Check(Shows("Blur") && Shows("Vignette") && !Shows("Base"), "the wrong options for a picture with its background");
        options.Transparent = true; photo.Refresh(); await Frames();
        Check(!Shows("Blur") && !Shows("Vignette") && Shows("Base"), "the wrong options for a picture without a background");

        // the mouse and the options move the same camera
        var middle = photo.Frame.GetCenter();
        Button(middle, true, MouseButton.WheelUp); Button(middle, false, MouseButton.WheelUp); await Frames();
        Check(options.Zoom < 0.8f && options.Zoom == camera.Zoom, "the wheel does not change the distance");
        Drag(middle, middle + new Vector2(60, 0)); await Frames();
        Check(Math.Abs(options.Yaw - 40) > 1, "dragging does not turn the picture");
        (options.Lens, options.Roll, options.Side, options.Look, options.Contrast, options.Shape) = (70, 10, 0.4f, PhotoLook.Sepia, 1.3f, PhotoShape.Square);
        photo.Refresh(); await Frames();
        Check(camera.Lens == 70 && camera.Roll == 10 && camera.Side == 0.4f, "the options do not move the camera");
        foreach (var shape in Enum.GetValues<PhotoShape>())
        {
            options.Shape = shape; photo.Refresh(); await Frames(1);
            var window = (Vector2)_main.GetWindow().Size; float ratio = options.Ratio(window);
            Check(Math.Abs(photo.Frame.Size.X / photo.Frame.Size.Y - ratio) < 0.02f && photo.Frame.Position.X >= PhotoMode.PanelWidth && new Rect2(Vector2.Zero, Hud.Size).Encloses(photo.Frame), $"{shape}: the picture is shown at {photo.Frame}");
            foreach (var size in Enum.GetValues<PhotoSize>())
            {
                options.Size = size; var pixels = options.Pixels(window);
                Check(pixels.X % 2 == 0 && pixels.Y % 2 == 0 && Math.Abs((float)pixels.X / pixels.Y - ratio) < 0.01f && (long)pixels.X * pixels.Y <= 7700L * 4340, $"{shape}, {size}: {pixels}");
            }
        }
        options.Size = PhotoSize.Small; options.Shape = PhotoShape.Square;

        // no other key works meanwhile
        Press(Key.R); Press(Key.L); Press(Key.Z, true); await Frames();
        Check(Hud.Photo == photo && Session.Design.ToJson() == design, "a key changes the design in the photo mode");
        Press(Key.Home); await Frames();
        Check(Math.Abs(options.Yaw - 40) < 0.01f && options.Zoom == 0.8f && options.Lens == OrbitCamera.UsualLens && options.Roll == 0 && options.Side == 0 && options.Look == PhotoLook.Natural && options.Contrast == 1, "Home does not reset the picture");
        Check(options.Shape == PhotoShape.Square && options.Size == PhotoSize.Small && options.Transparent, "Home resets what the picture is for");
        camera.Yaw += 100; options.Roll = 20; photo.Refresh(); await Frames();
        Press(Key.Escape); await Frames();
        Check(Hud.Photo == null && !_main.GetViewport().Disable3D && !camera.IsHeld && camera.HalfWidth == null, "Esc does not end the photo mode");
        Check(Math.Abs(Mathf.Wrap(camera.Yaw - 400, -180, 180)) < 0.01f && camera.Zoom == 0.8f && camera.Target == 0.6f && camera.Roll == 0 && camera.Lens == OrbitCamera.UsualLens, "the view from before is not back");
        Check(Hud.Panel.IsVisibleInTree(), "the panel is not back");

        // the interface was hidden before: it stays so
        Press(Key.H); Press(Key.P); await Frames(); Press(Key.Escape); await Frames();
        Check(Hud.Photo == null && !Hud.Panel.IsVisibleInTree(), "the photo mode brings back an interface that was hidden");
        Press(Key.H); await Frames();
        Check(Hud.Panel.IsVisibleInTree(), "the panel cannot be shown any more");

        // half a turn is at both ends of the slider
        Hud.OpenPhoto(); await Frames();
        foreach (float end in new[] { 180f, -180f }) { options.Yaw = end; Hud.Photo.Refresh(); await Frames(3); Check(options.Yaw == end, $"{end} degrees turn into {options.Yaw}"); }
        // what waits for the picture has options of its own
        var copy = options.Copy(); options.Transparent = !options.Transparent;
        Check(copy.Transparent != options.Transparent, "the copy of the options changes with them");
        options.Transparent = !options.Transparent;
        // another design is dropped on the window
        var other = Presets.All[1].Design(); (other.Scene.Exposure, other.Scene.Bloom, other.Scene.Blur) = (1.7f, 0.1f, 0.3f);
        Hud.Accept(other.ToJson(), false); await Frames();
        Check(options.Exposure == 1.7f && options.Bloom == 0.1f && options.Blur == 0.3f, "the picture has the effects of the design before");
        Press(Key.Home); Check(options.Exposure == 1.7f, "Home goes back to the design before");
        Hud.ClosePhoto(); Session.Load(TreeDesign.FromJson(design)); await Frames();

        // the glow of larger pictures is wider, and none of its parts is stronger
        using (var environment = new Godot.Environment())
        {
            float[] Parts(float scale)
            {
                Setting.Glow(environment, 0.8f, scale);
                var levels = Enumerable.Range(0, 7).Select(i => environment.GetGlowLevel(i)).ToArray();
                return levels.Select(l => l / levels.Sum() * environment.GlowIntensity).ToArray();
            }
            float wide = -1, strongest = Parts(1).Max();
            foreach (float scale in new[] { 0.4f, 1, 2.4f, 4.8f, 8.5f })
            {
                var parts = Parts(scale); float center = parts.Select((p, i) => p * i).Sum() / parts.Sum();
                Check(environment.GlowEnabled && parts.All(p => p >= 0 && p <= strongest * 1.01f) && center > wide, $"the glow of a picture {scale} times as large: {string.Join(" ", parts)}");
                wide = center;
            }
        }

        // again, with what the picture is for as it was, and through a change of the language
        Hud.OpenPhoto(); await Frames();
        Check(Hud.Photo.Options.Transparent && Hud.Photo.Options.Shape == PhotoShape.Square, "the shape is forgotten");
        _main.Speak(Texts.Find("it")); await Frames();
        Check(Hud.Photo == null && !_main.GetViewport().Disable3D && !camera.IsHeld, "the photo mode is stuck after a change of the language");
        Hud.OpenPhoto(); await Frames();
        Check(Hud.Photo.Options.Shape == PhotoShape.Square, "a change of the language forgets the shape");
        Hud.ClosePhoto(); _main.Speak(Texts.Find("en")); camera.Reset(); camera.Snap(); await Frames();
        Check(Session.Design.ToJson() == design, "a picture changes the design");
    }

    private async Task ModelFiles()
    {
        string folder = ModelBuilder.Folder;
        ModelBuilder.Folder = Path.Combine(DesignFiles.Root, "models");
        try
        {
            // through the interface
            Session.Load(Presets.Find("Driftwood").Design()); await Frames();
            Press(Key.E, true); await Frames();
            var export = Shown(Hud.Overlay).OfType<Button>().FirstOrDefault(b => b.Text == Texts.T("Export"));
            Check(export != null, "Ctrl+E does not ask about the 3D model");
            export?.EmitSignal(BaseButton.SignalName.Pressed);
            for (int i = 0; i < 2000 && !(Directory.Exists(ModelBuilder.Folder) && Hud.Toasts.GetChildCount() > 1); i++) { await Frames(1); await Task.Delay(5); }
            var files = Directory.Exists(ModelBuilder.Folder) ? Directory.GetFiles(ModelBuilder.Folder) : [];
            Check(files.Length == 1 && files[0].EndsWith(".glb"), $"{files.Length} files are saved");
            if (files.Length == 1) Inspect(File.ReadAllBytes(files[0]), "Driftwood", 1);
            foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
            // another program reads it
            using (var document = new GltfDocument()) using (var state = new GltfState())
            {
                Check(files.Length == 1 && document.AppendFromFile(files[0], state) == Error.Ok, "Godot does not read the 3D model");
                var scene = document.GenerateScene(state); var meshes = scene?.FindChildren("*", "MeshInstance3D", true, false).Count ?? 0;
                Check(meshes > 20, $"Godot finds {meshes} meshes");
                scene?.Free();
            }

            // the language changes meanwhile, and another export has to wait
            Session.Load(Presets.All[0].Design()); await Frames();
            Hud.Export(); Hud.ShowExport(); await Frames(1);
            Button Waiting() => Shown(Hud.Overlay).OfType<Button>().FirstOrDefault(b => b.CustomMinimumSize.Y == 40);
            Check(Waiting()?.Disabled == true, "two models can be made at once");
            Hud.Overlay.CloseAll(); _main.Speak(Texts.Find("de")); await Frames(1);
            Hud.ShowExport(); await Frames(1);
            Check(Waiting()?.Disabled == true && Waiting().Text == Texts.T("Making the 3D model…"), "the new interface does not know about the export");
            for (int i = 0; i < 2000 && Waiting()?.Disabled == true; i++) { await Frames(1); await Task.Delay(5); }
            Check(Waiting()?.Disabled == false && Waiting().Text == "Exportieren", "the button of the dialog stays off");
            Check(Shown(Hud.Toasts).OfType<Label>().Any(l => l.Text.Contains(".glb")), "nobody tells that the 3D model is there");
            Check(Directory.GetFiles(ModelBuilder.Folder).All(f => f.EndsWith(".glb")), "something unfinished is left");
            Hud.Overlay.CloseAll(); _main.Speak(Texts.Find("en")); await Frames(1);

            // what is easily forgotten: the foot of the trunk, candles that are off, many colours
            var plain = new TreeDesign { Name = "Plain", Tree = { Style = TreeStyle.Planks }, Topper = { Type = TopperType.None }, Base = { Stand = StandType.None, Skirt = false, Gifts = 0 }, Scene = { Setting = SettingType.Forest } };
            Check(Lowest(plain, true) == 0 && Lowest(plain, false) == 0, $"the tree hangs {Lowest(plain, true)} m over the ground");
            var candles = TreeDesign.CloneOf(plain); candles.Lights.Add(new() { Bulb = BulbType.Candle, Count = 20, Brightness = 0 });
            int off = Triangles(candles); candles.Lights[0].Brightness = 1;
            Check(off < Triangles(candles), "candles that are off have flames");
            var gradient = TreeDesign.CloneOf(plain);
            gradient.Ornaments.Add(new() { Count = 300, Finish = Finish.Glitter, ColorOrder = ColorOrder.BottomToTop, Colors = new() { new("ff0000"), new("ffff00"), new("00a0ff"), new("ff00c0") } });
            Session.Load(gradient);
            var many = ModelBuilder.Gather(_main.Stage, new() { Detail = ModelDetail.Light }).Build();
            Inspect(many.Data, "300 glitter balls", 1);
            using (var json = JsonDocument.Parse(many.Data.AsMemory(20, (int)BitConverter.ToUInt32(many.Data, 12))))
                Check(json.RootElement.GetProperty("images").GetArrayLength() is > 10 and < 40, $"{json.RootElement.GetProperty("images").GetArrayLength()} pictures for one gradient");

            int Triangles(TreeDesign design) { Session.Load(design); return ModelBuilder.Gather(_main.Stage, new() { Detail = ModelDetail.Light }).Build().Triangles; }
            float Lowest(TreeDesign design, bool all)
            {
                Session.Load(design);
                var file = ModelBuilder.Gather(_main.Stage, new() { Detail = ModelDetail.Light, Base = all }).Build().Data;
                using var json = JsonDocument.Parse(file.AsMemory(20, (int)BitConverter.ToUInt32(file, 12)));
                return json.RootElement.GetProperty("accessors").EnumerateArray().Where(a => a.TryGetProperty("min", out _)).Min(a => a.GetProperty("min")[1].GetSingle());
            }

            // less detail is less, and the tree alone is a part of it
            Session.Load(Presets.All[0].Design());
            int Count(ModelOptions options) => ModelBuilder.Gather(_main.Stage, options).Build().Triangles;
            int light = Count(new() { Detail = ModelDetail.Light }), medium = Count(new()), full = Count(new() { Detail = ModelDetail.Full }), alone = Count(new() { Detail = ModelDetail.Light, Base = false });
            Check(alone < light && light < medium && medium < full, $"triangles: alone {alone}, light {light}, medium {medium}, full {full}");
        }
        finally { ModelBuilder.Folder = folder; }
    }

    private static IEnumerable<TreeDesign> ExtremeModels()
    {
        foreach (var style in Enum.GetValues<TreeStyle>()) { yield return Extreme(style, 0.6f, 0.3f, 1); yield return Extreme(style, 2, 1.5f, 0); }
        foreach (var type in Enum.GetValues<TopperType>())
            yield return new() { Name = $"Topper {type}", Tree = { Style = TreeStyle.Paper }, Topper = { Type = type, Finish = (Finish)((int)type % 5) }, Base = { Stand = (StandType)((int)type % Enum.GetValues<StandType>().Length), Skirt = false } };
    }

    private async Task ModelsOf(IEnumerable<TreeDesign> designs)
    {
        // the stage is read one design after the other, the rest is done four at a time
        foreach (var some in designs.Chunk(4))
        {
            var running = some.Select(design =>
            {
                Session.Load(design);
                var builder = ModelBuilder.Gather(_main.Stage, new() { Detail = ModelDetail.Light });
                return (Design: design, Work: Task.Run(builder.Build));
            }).ToList();
            foreach (var (design, work) in running)
            {
                try { var file = await work; Check(Inspect(file.Data, design.Name, design.Tree.Height) == file.Triangles, $"{design.Name}: the triangles are miscounted"); }
                catch (Exception e) { Check(false, $"{design.Name}: {e}"); }
            }
        }
    }

    /// <summary>Reads a .glb by the rules of glTF 2.0 and returns the triangles of all its nodes.</summary>
    private int Inspect(byte[] file, string name, float height)
    {
        uint At(int i) => BitConverter.ToUInt32(file, i);
        int text = (int)At(12), start = 28 + text;
        Check(At(0) == 0x46546C67 && At(4) == 2 && At(8) == file.Length && At(16) == 0x4E4F534A && At(start - 4) == 0x004E4942 && start + At(start - 8) == file.Length && file.Length % 4 == 0, $"{name}: the parts of the file do not fit together");
        using var json = JsonDocument.Parse(file.AsMemory(20, text)); var root = json.RootElement;
        JsonElement accessors = root.GetProperty("accessors"), views = root.GetProperty("bufferViews"), meshes = root.GetProperty("meshes");
        int materials = root.GetProperty("materials").GetArrayLength(), triangles = 0, bad = 0, crooked = 0; float top = 0;
        foreach (var image in root.GetProperty("images").EnumerateArray())
            Check(BitConverter.ToUInt32(file, start + views[image.GetProperty("bufferView").GetInt32()].GetProperty("byteOffset").GetInt32()) == 0x474E5089, $"{name}: a picture is no PNG");

        (int From, int Count, int Kind) Numbers(int id, int parts)
        {
            var accessor = accessors[id]; var view = views[accessor.GetProperty("bufferView").GetInt32()];
            int from = view.GetProperty("byteOffset").GetInt32(), length = view.GetProperty("byteLength").GetInt32(), count = accessor.GetProperty("count").GetInt32(), kind = accessor.GetProperty("componentType").GetInt32();
            if (from % 4 != 0 || count * parts * (kind == 5123 ? 2 : 4) != length || start + from + length > file.Length || count == 0) bad++;
            return (start + from, count, kind);
        }
        var counts = meshes.EnumerateArray().Select(mesh => mesh.GetProperty("primitives").EnumerateArray().Sum(part =>
        {
            var attributes = part.GetProperty("attributes");
            var (points, count, _) = Numbers(attributes.GetProperty("POSITION").GetInt32(), 3); var (normals, many, _) = Numbers(attributes.GetProperty("NORMAL").GetInt32(), 3);
            var (indices, corners, kind) = Numbers(part.GetProperty("indices").GetInt32(), 1); var uvs = Numbers(attributes.GetProperty("TEXCOORD_0").GetInt32(), 2);
            if (many != count || uvs.Count != count || corners % 3 != 0 || part.GetProperty("material").GetInt32() >= materials) bad++;
            for (int i = 0; i < count; i++)
            {
                float N(int from, int k) => BitConverter.ToSingle(file, from + 12 * i + 4 * k);
                var p = new Vector3(N(points, 0), N(points, 1), N(points, 2)); var n = new Vector3(N(normals, 0), N(normals, 1), N(normals, 2));
                if (!p.IsFinite()) bad++; else top = Math.Max(top, p.Y);
                if (!(Math.Abs(n.Length() - 1) < 0.01f)) crooked++;
            }
            for (int i = 0; i < corners; i++) if ((kind == 5123 ? BitConverter.ToUInt16(file, indices + 2 * i) : BitConverter.ToUInt32(file, indices + 4 * i)) >= count) bad++;
            return corners / 3;
        })).ToArray();
        foreach (var node in root.GetProperty("nodes").EnumerateArray()) if (node.TryGetProperty("mesh", out var mesh)) triangles += counts[mesh.GetInt32()];
        Check(bad == 0, $"{name}: {bad} wrong numbers or references");
        Check(crooked == 0, $"{name}: {crooked} normals have the wrong length");
        Check(top > height * 0.8f && top < height * 2 + 1, $"{name}: {top} m high, the tree has {height}");
        return triangles;
    }
}
