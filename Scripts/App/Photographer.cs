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
        var viewport = new SubViewport { Size = size * sharpness, Msaa3D = stage.GetViewport().Msaa3D, PositionalShadowAtlasSize = stage.GetViewport().PositionalShadowAtlasSize, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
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

    /// <summary>A picture with the options of the photo mode; with a transparent background it has an alpha channel.</summary>
    public static async Task<Image> Take(Stage stage, PhotoOptions options, Vector2I size, double warmUp = 0)
    {
        stage.Refresh();
        // they can still be changed while it waits
        options = options.Copy();
        var view = new PhotoView(stage, options, size, forFile: true);
        view.Open();
        // the second one puts it through the filter
        var sheet = new SubViewport { Size = size, Disable3D = true, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        var film = new TextureRect { Texture = view.GetTexture(), Size = size, Material = PhotoView.Develop(true) };
        options.Grade((ShaderMaterial)film.Material);
        sheet.AddChild(film);
        view.AddChild(sheet);
        if (warmUp > 0) await stage.ToSignal(stage.GetTree().CreateTimer(warmUp), SceneTreeTimer.SignalName.Timeout);
        for (int i = 0; i < 4; i++) await stage.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = sheet.GetTexture().GetImage();
        view.QueueFree();
        image.Convert(options.Transparent ? Image.Format.Rgba8 : Image.Format.Rgb8);
        return image;
    }

    /// <summary>Tells a camera how large the tree is and what ground it must stay above.</summary>
    public static void Frame(OrbitCamera camera, TreeDesign design)
    {
        camera.Floor = design.Scene.Setting == SettingType.Forest ? Forest.Ground : null;
        camera.Frame(design.Tree.Height + (design.Topper.Type == TopperType.None ? 0 : design.Topper.Size / 100), design.Tree.Width);
    }

    /// <summary>Where the user finds the pictures (the tests use another folder).</summary>
    public static string Folder { get; set; } = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyPictures, System.Environment.SpecialFolderOption.DoNotVerify), "Christmas trees");

    /// <summary>Saves a picture in the user's Pictures folder under a name that is still free, and returns its path.</summary>
    public static string Save(Image image, string name)
    {
        string path = DesignFiles.NewFile(Folder, name, ".png");
        if (image.SavePng(path) is var error && error != Error.Ok) throw new IOException(error.ToString());
        return path;
    }
}
