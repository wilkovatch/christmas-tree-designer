using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>How much detail this computer draws. A setting of the program, not of the design. <see cref="AutoQuality"/> finds the right one.</summary>
public static class Quality
{
    /// <summary>From the fastest to the most beautiful.</summary>
    public enum Levels { UltraLow, Low, Medium, High }

    public static Levels Level { get; private set; } = Levels.High;
    /// <summary>The stage rebuilds everything on it.</summary>
    public static event Action Changed;

    public static void Set(Levels level)
    {
        if (level == Level) return;
        Level = level;
        ShaderKit.Use(IsLite);
        Changed?.Invoke();
    }

    /// <summary>For the slowest computers: simple shaders, one shadow, no effects.</summary>
    public static bool IsLite => Level == Levels.UltraLow;
    /// <summary>Whether the background can be blurred: OpenGL never does it.</summary>
    public static bool HasBlur => !IsLite && RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";

    private static T Pick<T>(T ultraLow, T low, T medium, T high) => Level switch { Levels.UltraLow => ultraLow, Levels.Low => low, Levels.Medium => medium, _ => high };

    /// <summary>Needles per twig, as a share of the full number.</summary>
    public static float Needles => Pick(0.2f, 0.35f, 0.65f, 1);
    /// <summary>Real light sources standing for the bulbs of all the strings together (each stands for a group of bulbs near each other).</summary>
    public static int BulbLights => Pick(10, 24, 80, 200);
    /// <summary>How far those lights overlap. It decides how many of them light a spot, which takes the most time of all.</summary>
    public static float BulbReach => Pick(1.4f, 1.5f, 1.75f, 2.1f);
    /// <summary>Share of the snowflakes and other particles.</summary>
    public static float Particles => Pick(0.15f, 0.3f, 0.6f, 1);
    public static int Msaa => Pick(0, 0, 1, 2);
    /// <summary>Detail of the meshes of ornaments.</summary>
    public static float Ornaments => Pick(0.35f, 0.5f, 0.75f, 1);
    /// <summary>Whether lamps are as large as real ones, with shadows that get softer farther away.</summary>
    public static bool SoftLamps => Level >= Levels.Medium;

    /// <summary>
    /// The share of the pixels of a view, in each direction, that the 3D picture has: it is stretched to the view, under an interface
    /// that stays sharp.
    /// </summary>
    public static float ScaleFor(Vector2I size) => Mathf.Clamp(Mathf.Sqrt(MostPixels(Level) / Math.Max(size.X * (float)size.Y, 1)), 0.33f, 1);

    /// <summary>Only so many pixels are drawn, however large the screen is: half of a small laptop's, a little less than Full HD, or 2560 x 1440.</summary>
    public static float MostPixels(Levels level) => level switch { Levels.UltraLow => 0.45e6f, Levels.Low => 1.5e6f, Levels.Medium => 3.7e6f, _ => float.MaxValue };

    /// <summary>Applies what belongs to a view and to the renderer as a whole.</summary>
    public static void Apply(Viewport view, Vector2I size)
    {
        view.Msaa3D = (Viewport.Msaa)Msaa;
        view.Scaling3DScale = ScaleFor(size);
        view.PositionalShadowAtlasSize = IsLite ? 2048 : 4096;
        RenderingServer.DirectionalShadowAtlasSetSize(IsLite ? 2048 : 4096, true);
        var filter = Pick(RenderingServer.ShadowQuality.Hard, RenderingServer.ShadowQuality.SoftVeryLow, RenderingServer.ShadowQuality.SoftMedium, RenderingServer.ShadowQuality.SoftMedium);
        RenderingServer.PositionalSoftShadowFilterSetQuality(filter);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(filter);
    }
}

/// <summary>
/// Loads the shaders, for <see cref="Quality.IsLite"/> in their simple versions: the same files with LITE defined. When that changes, the
/// text of those already loaded is exchanged, so every material that uses them follows.
/// </summary>
public static class ShaderKit
{
    private const string Define = "#define LITE\n";
    private static readonly Dictionary<string, Shader> Loaded = new();
    private static bool _lite;

    public static Shader Load(string name)
    {
        if (Loaded.TryGetValue(name, out var shader)) return shader;
        string path = $"res://Shaders/{name}.gdshader";
        if (!_lite) return Loaded[name] = GD.Load<Shader>(path);
        // from the text at once: loaded the usual way, it would be compiled twice
        shader = new Shader();
        shader.TakeOverPath(path);
        shader.Code = Define + FileAccess.GetFileAsString(path);
        return Loaded[name] = shader;
    }

    public static ShaderMaterial Material(string name) => new() { Shader = Load(name) };

    public static void Use(bool lite)
    {
        if (lite == _lite) return;
        _lite = lite;
        foreach (var shader in Loaded.Values) shader.Code = lite ? Define + shader.Code : shader.Code[Define.Length..];
    }
}
