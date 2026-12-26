using System;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace ChristmasTree;

/// <summary>
/// Finds the best picture quality that runs smoothly on this computer: from the name of its graphics processor, how fast that one is,
/// and how many pixels the screen has. When it was wrong, <see cref="SpeedWatch"/> notices.
/// </summary>
public static class AutoQuality
{
    /// <summary>Milliseconds a frame may take: 36 frames per second leave some room for slower designs.</summary>
    public const double Budget = 28;

    // How fast graphics processors are, compared to the one of a Core Ultra 7 265K, on which Time was measured. Rough numbers from
    // public benchmarks: a wrong one costs a step or two. The first pattern that fits counts, in
    // the name without its (R) and (TM).
    private static readonly (Regex Name, double Power)[] Known = Array.ConvertAll(new (string, double)[]
    {
        // no graphics processor at all, or one of a virtual machine
        ("llvmpipe|softpipe|swiftshader|basic render|svga|virtualbox|vmware|parallels|virgl", 0.05),
        // NVIDIA
        ("RTX 50[89]0", 14), ("RTX 5070", 10), ("RTX 50[5-9]0", 6), ("RTX 40[89]0", 12), ("RTX 4070", 8), ("RTX 40[56]0", 5), ("RTX 30[89]0", 8), ("RTX 3070", 6), ("RTX 3060", 4.5), ("RTX 3050", 2.7),
        ("RTX 20[78]0", 5), ("RTX 2060", 4), ("RTX 2050", 2.2), (@"RTX (A?[45]00|A?1000)\b", 2.2), ("RTX", 4),
        ("GTX 166", 3.2), ("GTX 16", 2), ("GTX 1080", 4), ("GTX 1070", 3.3), ("GTX 1060", 2.4), ("GTX 1050", 1.3), ("GTX 9[78]0|GTX TITAN", 2.2), (@"GTX 9[56]\d|GTX 7[78]0|GTX 6[789]0", 1.2), ("GTX", 0.7),
        (@"\bMX[45]\d\d", 1.1), (@"\bMX\d|GT 1030", 0.65), ("GeForce", 0.35), ("TITAN|Quadro P[456]000", 3.3), ("NVIDIA|Quadro", 1.3),
        // AMD: first the cards, then what is inside of processors
        (@"RX 90\d\d", 8), (@"RX (7[89]|6[89])\d\d", 7), (@"RX (7[67]|6[67]|5[67])\d\d", 4), (@"RX (6[45]|74|5[35])\d\d", 2.2), (@"RX 63\d\d", 1.2), ("Vega (56|64)|Radeon VII|RX Vega$", 3.5), ("RX (4[78]0|5[789]0)", 2.4), ("RX ?(460|550|560)", 1),
        ("R9 (2[89]0|3[89]0|Fury|Nano)", 2.2), ("R9", 1), (@"HD 7[89]\d\d|R7 (26|27|37)0", 1.2), (@"Radeon Pro 5[356]00M", 2.2), (@"Pro WX [2-4]\d00", 0.9), (@"Pro WX [5-7]\d00", 2.4), ("Pro W(5[35]|6[34])00", 2.2), ("Radeon Pro W", 4), (@"Radeon.* 80\d0S", 3.5), (@"\b(7|8)80M|890M", 1.7), (@"\b(680|760|860)M", 1.4), (@"\b(660|740|840)M", 0.95),
        (@"\bR[2-7]\b|HD \d", 0.3), ("Radeon|AMD", 0.6),
        // Intel
        (@"Arc.*\bB5\d\d", 5), (@"Arc.*\bA[57]\d\d", 4.2), (@"Arc.*\bA3\d\d", 2), (@"\bArc\b", 1.7), (@"\bXe\b", 1), ("Iris", 0.5), (@"UHD Graphics 7[37]0", 0.5), (@"UHD Graphics \d", 0.33), ("UHD Graphics", 0.45),
        ("HD Graphics", 0.22), (@"Intel.* Graphics", 1),
        // others
        (@"Adreno.*\bX\d", 1.2), ("Adreno|Mali|PowerVR", 0.4), (@"Apple M\d", 2.5),
    }, k => (new Regex(k.Item1, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), k.Item2));

    /// <summary>How fast a graphics processor is; 1 is that of a Core Ultra 7.</summary>
    public static double PowerOf(string graphics, RenderingDevice.DeviceType type, string processor = "")
    {
        graphics = Regex.Replace(Regex.Replace(graphics, @"\((R|TM|C)\)", " ", RegexOptions.IgnoreCase), @"\s+", " ").Trim();
        double power = Known.Where(k => k.Name.IsMatch(graphics)).Select(k => k.Power).FirstOrDefault();
        if (power == 0)
            power = type switch { RenderingDevice.DeviceType.DiscreteGpu => 1.5, RenderingDevice.DeviceType.IntegratedGpu => 0.4, RenderingDevice.DeviceType.VirtualGpu => 0.3, RenderingDevice.DeviceType.Cpu => 0.05, _ => 0.7 };
        // the last lines for AMD mean what is inside of processors
        if (type == RenderingDevice.DeviceType.DiscreteGpu && graphics.Contains("Radeon")) power = Math.Max(power, 0.9);
        if (Regex.IsMatch(graphics, "Laptop|Mobile|Max-Q", RegexOptions.IgnoreCase)) power *= 0.8;
        // the smallest processors have a small part of what has the same name in large ones
        if (graphics.Contains("Intel") && !graphics.Contains("Arc") && Regex.IsMatch(processor, @"\bN\d{2,3}\b|Celeron|Pentium|Atom")) power = Math.Min(power, 0.3);
        return power;
    }

    /// <summary>
    /// Milliseconds for a frame at a power of 1, for a screen of some million pixels. Measured with "--speed" on two of the slowest
    /// presets at 1000 x 620 to 2560 x 1440.
    /// </summary>
    public static double Time(Quality.Levels level, double millions)
    {
        double drawn = Math.Min(millions, Quality.MostPixels(level) / 1e6);
        return level switch { Quality.Levels.UltraLow => 6 + 1.3 * millions, Quality.Levels.Low => 7 + 9.5 * drawn, Quality.Levels.Medium => 14 + 18 * drawn, _ => 30 + 28 * drawn };
    }

    /// <summary>The best quality that is fast enough.</summary>
    public static Quality.Levels Choose(double power, double millions) =>
        Enum.GetValues<Quality.Levels>().Where(level => Time(level, millions) / power <= Budget).DefaultIfEmpty(Quality.Levels.UltraLow).Max();

    /// <summary>The best quality for this computer, no better than one that turned out to be too slow.</summary>
    public static Quality.Levels Choose(Settings settings)
    {
        // the window can become as large as the screen at any time
        var screen = DisplayServer.ScreenGetSize(DisplayServer.WindowGetCurrentScreen());
        var level = Choose(PowerOf(Graphics, RenderingServer.GetVideoAdapterType(), OS.GetProcessorName()), Math.Max(screen.X * (double)screen.Y, 1e6) / 1e6);
        return settings.SlowGraphics == Graphics && settings.SlowPixels <= screen.X * (long)screen.Y && settings.SlowQuality < level ? settings.SlowQuality : level;
    }

    /// <summary>Remembers that the quality of now is too much for this computer, and takes the next lower one.</summary>
    public static void Lower(Settings settings)
    {
        var window = DisplayServer.WindowGetSize();
        (settings.SlowGraphics, settings.SlowQuality, settings.SlowPixels) = (Graphics, Quality.Level - 1, window.X * (long)window.Y);
        Quality.Set(Quality.Level - 1);
    }

    private static string Graphics => RenderingServer.GetVideoAdapterName();
}
