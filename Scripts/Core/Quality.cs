using System;

namespace ChristmasTree;

/// <summary>How much detail this computer draws. A setting of the program, not of the design.</summary>
public static class Quality
{
    public enum Levels { Low, Medium, High }

    public static Levels Level { get; private set; } = Levels.High;
    /// <summary>The stage rebuilds everything on it.</summary>
    public static event Action Changed;

    public static void Set(Levels level)
    {
        if (level == Level) return;
        Level = level;
        Changed?.Invoke();
    }

    /// <summary>Needles per twig, as a share of the full number.</summary>
    public static float Needles => Level switch { Levels.Low => 0.35f, Levels.Medium => 0.65f, _ => 1f };
    /// <summary>Real light sources standing for the bulbs of all the strings together (each stands for a group of bulbs near each other).</summary>
    public static int BulbLights => Level switch { Levels.Low => 24, Levels.Medium => 80, _ => 200 };
    /// <summary>Share of the snowflakes and other particles.</summary>
    public static float Particles => Level switch { Levels.Low => 0.3f, Levels.Medium => 0.6f, _ => 1f };
    public static int Msaa => Level switch { Levels.Low => 0, Levels.Medium => 1, _ => 2 };
}
