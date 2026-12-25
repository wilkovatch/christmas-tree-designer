using System;
using Godot;

namespace ChristmasTree;

/// <summary>The shape of a picture. Window: that of the program's window.</summary>
public enum PhotoShape { Window, Square, Portrait, Postcard, UprightPostcard, Widescreen, PhoneScreen }

/// <summary>How large a picture is: the pixels of its longer side.</summary>
public enum PhotoSize { Small, Medium, Large }

/// <summary>A filter over the whole picture. The sliders for contrast, colour and warmth work on top of it.</summary>
public enum PhotoLook { Natural, Warm, Cold, Vivid, Soft, Faded, Sepia, BlackAndWhite }

/// <summary>What the photo mode can change about a picture. It belongs to the picture, not to the design: taking a picture never changes the tree.</summary>
public sealed class PhotoOptions
{
    [Option("Shape", Group = "Picture")] public PhotoShape Shape { get; set; } = PhotoShape.Window;
    [Option("Size")] public PhotoSize Size { get; set; } = PhotoSize.Medium;
    [Option("Transparent background", Tip = "Only the tree, to put it into another picture")] public bool Transparent { get; set; }
    [Option("Stand and gifts", Tip = "What the tree stands in and what lies under it")] [ShowIf(nameof(Transparent), true)] public bool Base { get; set; } = true;

    [Option("Turn", -180, 180, 1, Unit = "°", Group = "Camera", Tip = "Or drag the picture")] public float Yaw { get; set; }
    [Option("Angle", OrbitCamera.LowestPitch, OrbitCamera.HighestPitch, 1, Unit = "°", Tip = "From below or from above")] public float Pitch { get; set; } = 4;
    [Option("Distance", OrbitCamera.NearestZoom, OrbitCamera.FarthestZoom, 0.01, Unit = "×", Tip = "Or use the wheel")] public float Zoom { get; set; } = 1;
    [Option("Height", 0, 1.1, 0.01, Unit = "%", Tip = "The part of the tree in the middle of the picture. Or drag with the right button")] public float Target { get; set; } = 0.45f;
    [Option("Sideways", -1, 1, 0.01, Unit = "%", Tip = "Puts the tree beside the middle. Or drag with the right button")] public float Side { get; set; }
    [Option("Lens", OrbitCamera.WidestLens, OrbitCamera.LongestLens, 1, Unit = "mm", Tip = "A short lens makes near things larger, a long one makes everything flatter")] public float Lens { get; set; } = OrbitCamera.UsualLens;
    [Option("Tilt", -45, 45, 0.5, Unit = "°")] public float Roll { get; set; }

    [Option("Look", Group = "Effects")] public PhotoLook Look { get; set; } = PhotoLook.Natural;
    [Option("Exposure", 0.4, 2.5, 0.05, Unit = "×")] public float Exposure { get; set; } = 1;
    [Option("Contrast", 0.5, 1.5, 0.01, Unit = "%")] public float Contrast { get; set; } = 1;
    [Option("Colors", 0, 2, 0.01, Unit = "%", Tip = "From gray to very colorful")] public float Saturation { get; set; } = 1;
    [Option("Warmth", -1, 1, 0.01, Unit = "%", Tip = "Bluer to the left, more golden to the right")] public float Warmth { get; set; }
    [Option("Light glow", 0, 2, 0.05, Unit = "%", Tip = "The halo around bright lights")] public float Bloom { get; set; } = 0.8f;
    [Option("Background blur", 0, 1, 0.05, Unit = "%")] [ShowIf(nameof(Transparent), false)] public float Blur { get; set; }
    [Option("Dark corners", 0, 1, 0.02, Unit = "%")] [ShowIf(nameof(Transparent), false)] public float Vignette { get; set; }

    /// <summary>What the options are reset to: the view and the effects from before.</summary>
    public PhotoOptions Start { get; private set; }

    /// <summary>Begins with what is on the screen now: the view, and the effects of the design. The rest stays as it was for the last picture.</summary>
    public void Begin(OrbitCamera camera, SceneOptions scene)
    {
        Read(camera);
        (Side, Lens, Roll) = (0, OrbitCamera.UsualLens, 0);
        Start = new() { Yaw = Yaw, Pitch = Pitch, Zoom = Zoom, Target = Target };
        Follow(scene);
    }

    /// <summary>Takes over the effects of another design.</summary>
    public void Follow(SceneOptions scene)
    {
        (Exposure, Bloom, Blur) = (Start.Exposure, Start.Bloom, Start.Blur) = (scene.Exposure, scene.Bloom, scene.Blur);
    }

    public PhotoOptions Copy() => (PhotoOptions)MemberwiseClone();

    /// <summary>Takes over the view that a camera was dragged to. True when it was another one.</summary>
    public bool Read(OrbitCamera camera)
    {
        var before = (Yaw, Pitch, Zoom, Target, Side, Lens, Roll);
        // 180° and -180° are the same direction: the slider stays at the end where it is
        float yaw = Math.Abs(Mathf.Wrap(camera.Yaw - Yaw, -180, 180)) < 0.001f ? Yaw : Mathf.Wrap(camera.Yaw, -180, 180);
        (Yaw, Pitch, Zoom, Target, Side, Lens, Roll) = (yaw, camera.Pitch, camera.Zoom, camera.Target, camera.Side, camera.Lens, camera.Roll);
        return before != (Yaw, Pitch, Zoom, Target, Side, Lens, Roll);
    }

    /// <summary>Points a camera where the options say, the short way around.</summary>
    public void Aim(OrbitCamera camera)
    {
        camera.Yaw += Mathf.Wrap(Yaw - camera.Yaw, -180, 180);
        (camera.Pitch, camera.Zoom, camera.Target, camera.Side, camera.Lens, camera.Roll) = (Pitch, Zoom, Target, Side, Lens, Roll);
    }

    /// <summary>Width divided by height.</summary>
    public float Ratio(Vector2 window) => Shape switch
    {
        PhotoShape.Square => 1, PhotoShape.Portrait => 4 / 5f, PhotoShape.Postcard => 3 / 2f, PhotoShape.UprightPostcard => 2 / 3f,
        PhotoShape.Widescreen => 16 / 9f, PhotoShape.PhoneScreen => 9 / 16f, _ => window.X / Math.Max(window.Y, 1),
    };

    // the most pixels that every graphics card can draw at once with smooth edges: an 8K screen
    private const float MostPixels = 7680 * 4320;

    /// <summary>The pixels of the picture, both numbers even.</summary>
    public Vector2I Pixels(Vector2 window)
    {
        float ratio = Ratio(window), side = Size switch { PhotoSize.Small => 1920, PhotoSize.Medium => 3840, _ => 7680 };
        var size = ratio > 1 ? new Vector2(side, side / ratio) : new Vector2(side * ratio, side);
        size *= Math.Min(1, Mathf.Sqrt(MostPixels / (size.X * size.Y)));
        return new(2 * Math.Max(Mathf.RoundToInt(size.X / 2), 1), 2 * Math.Max(Mathf.RoundToInt(size.Y / 2), 1));
    }

    /// <summary>What the filter and the sliders do together, as the shaders of the picture take it.</summary>
    public void Grade(ShaderMaterial material)
    {
        var (contrast, saturation, warmth, fade, sepia) = Look switch
        {
            PhotoLook.Warm => (1.02f, 1.05f, 0.45f, 0f, 0f), PhotoLook.Cold => (1.03f, 0.92f, -0.5f, 0f, 0f), PhotoLook.Vivid => (1.14f, 1.4f, 0.05f, 0f, 0f),
            PhotoLook.Soft => (0.86f, 0.95f, 0.12f, 0.35f, 0f), PhotoLook.Faded => (0.88f, 0.68f, 0.25f, 0.8f, 0f), PhotoLook.Sepia => (0.98f, 0f, 0f, 0.3f, 1f),
            PhotoLook.BlackAndWhite => (1.12f, 0f, 0f, 0f, 0f), _ => (1f, 1f, 0f, 0f, 0f),
        };
        material.SetShaderParameter("contrast", contrast * Contrast);
        material.SetShaderParameter("saturation", saturation * Saturation);
        material.SetShaderParameter("warmth", warmth + Warmth);
        material.SetShaderParameter("fade", fade);
        material.SetShaderParameter("sepia", sepia);
        material.SetShaderParameter("vignette", Transparent ? 0 : Vignette);
        material.SetShaderParameter("transparent", Transparent);
    }
}
