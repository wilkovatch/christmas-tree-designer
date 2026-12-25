using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

public sealed record Palette(string Name, params string[] Hex)
{
    /// <summary>The name in the current language.</summary>
    public string Title => Texts.T(Name, "palette");
    public List<Color> Colors => Hex.Select(h => new Color(h)).ToList();
}

/// <summary>Colours that go together.</summary>
public static class Palettes
{
    public static readonly Palette[] All =
    [
        new("Classic red & gold", "b3121d", "d4a437", "7c1020", "f1dfae"),
        new("Red & white", "c3141f", "f6f1e7"),
        new("Ice blue & silver", "dfe6ee", "8fb8dc", "3d6fa8", "c3c9d2"),
        new("Midnight", "1d2f66", "3f5fb0", "c9d2e4", "7a86a8"),
        new("Gold & cream", "d4a94a", "f3e8cf", "b98b3c", "e9cf9a"),
        new("Copper & rose", "b8704a", "e0a68c", "f0d6c8", "8a4636"),
        new("Nordic", "b3262b", "f2ece0", "c9a775", "6f7f73"),
        new("Forest", "2f5a3c", "8a9a5b", "7a4b2e", "d9c9a3"),
        new("Jewel", "8d1238", "4a2378", "0e6b5c", "1c4fa0", "c8922a"),
        new("Candy", "f28db4", "fbe3ec", "8fd6d2", "f7c873", "e2506f"),
        new("Pastel", "f4bccb", "c9b6e4", "b5dcef", "bfe3c4", "fbe6b0"),
        new("Rainbow", "e02d2d", "f28a1e", "f7d22e", "2fa84f", "2b72d6", "8a3fc0"),
        new("Berry", "6e1238", "a81f4e", "d76a8b", "3a1530"),
        new("Warm white", "ffbf69", "ffd394"),
        new("Cool white", "dce9ff", "ffffff"),
        new("Party lights", "ff3b30", "ffb020", "35d04a", "2e7bff", "d14bff"),
        new("Ember", "ff7a2a", "ffb052", "ff4d1c"),
    ];

    public static List<Color> Get(string name) => All.First(p => p.Name == name).Colors;
}
