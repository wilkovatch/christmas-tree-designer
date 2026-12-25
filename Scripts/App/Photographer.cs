using System;
using System.IO;
using System.Threading.Tasks;
using Godot;

namespace ChristmasTree;

/// <summary>Takes clean pictures of the stage at any size, with a camera of its own.</summary>
public static class Photographer
{
    /// <summary>
    /// A picture of what a camera looks at, without the interface and with the tree in the middle. "sharpness" renders it
    /// that many times larger and shrinks it, "warmUp" waits some seconds first (for a design that was just shown).
    /// </summary>
    public static async Task<Image> Take(Stage stage, OrbitCamera from, Vector2I size, int sharpness = 1, double warmUp = 0)
    {
        stage.Refresh();
        var tree = stage.GetTree();
        // it has no world of its own, so it shows the stage's
        var viewport = new SubViewport { Size = size * sharpness, Msaa3D = stage.GetViewport().Msaa3D, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        var camera = new OrbitCamera { Yaw = from.Yaw, Pitch = from.Pitch, Zoom = from.Zoom, Target = from.Target, Current = true, Attributes = from.Attributes };
        camera.CullMask &= ~Layers.Ghost;
        viewport.AddChild(camera);
        stage.AddChild(viewport);
        Frame(camera, stage.Design);
        camera.Snap();
        if (warmUp > 0) await stage.ToSignal(tree.CreateTimer(warmUp), SceneTreeTimer.SignalName.Timeout);
        for (int i = 0; i < 3; i++) await stage.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = viewport.GetTexture().GetImage();
        viewport.QueueFree();
        image.Convert(Image.Format.Rgb8);
        if (sharpness > 1) image.Resize(size.X, size.Y, Image.Interpolation.Lanczos);
        return image;
    }

    /// <summary>Tells a camera how large the tree is and what ground it must stay above.</summary>
    public static void Frame(OrbitCamera camera, TreeDesign design)
    {
        camera.Floor = design.Scene.Setting == SettingType.Forest ? Forest.Ground : null;
        camera.Frame(design.Tree.Height + (design.Topper.Type == TopperType.None ? 0 : design.Topper.Size / 100), design.Tree.Width);
    }

    /// <summary>Twice the size of the window, as long as every graphics card can draw it.</summary>
    public static Vector2I PhotoSize(Vector2I window)
    {
        float scale = Math.Min(2, 7680f / Math.Max(Math.Max(window.X, window.Y), 1));
        return new((int)(window.X * scale), (int)(window.Y * scale));
    }

    /// <summary>Where the user finds the pictures (the tests use another folder).</summary>
    public static string Folder { get; set; } = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures, System.Environment.SpecialFolderOption.DoNotVerify), "Christmas trees");

    /// <summary>Saves a picture in the user's Pictures folder under a name that is still free, and returns its path.</summary>
    public static string Save(Image image, string name)
    {
        Directory.CreateDirectory(Folder);
        string start = Path.GetFileNameWithoutExtension(DesignFiles.PathOf(name)) + DateTime.Now.ToString(" yyyy-MM-dd HH.mm.ss"), path = Path.Combine(Folder, start + ".png");
        for (int i = 2; File.Exists(path); i++) path = Path.Combine(Folder, $"{start} ({i}).png");
        if (image.SavePng(path) is var error && error != Error.Ok) throw new IOException(error.ToString());
        return path;
    }
}
