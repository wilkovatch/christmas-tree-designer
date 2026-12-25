using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>A complete design to start from. Name and About are in English; the user sees Title and Description.</summary>
public sealed record Preset(string Name, string About, Func<TreeDesign> Make)
{
    /// <summary>The name in lower case with dashes, e.g. "winter-forest": the name of its picture in Previews.</summary>
    public string Id => Presets.IdOf(Name);
    public string Title => T(Name, "preset");
    public string Description => T(About, "preset");
    public TreeDesign Design() { var design = Make(); design.Name = Title; return design; }

    /// <summary>Whether a design is this one, unchanged. Its name may be in another language than the current one.</summary>
    public bool Is(TreeDesign design)
    {
        if (!InEvery(Name, "preset").Contains(design.Name)) return false;
        var own = Design();
        own.Name = design.Name;
        return own.ToJson() == design.ToJson();
    }
}

public static class Presets
{
    public static readonly Preset[] All =
    [
        new("Classic", "Red and gold by the fire", Classic),
        new("Winter forest", "A snowy spruce under the stars", WinterForest),
        new("Nordic", "Straw stars, red hearts, candles", Nordic),
        new("Candy", "Pink, sweet and fluffy", Candy),
        new("Midnight glass", "Ice, silver and deep blue", MidnightGlass),
        new("Gold & cream", "Ribbons, pearls and warm light", GoldAndCream),
        new("Retro aluminium", "A silver tree from the sixties", RetroAluminium),
        new("Paper craft", "Cut, folded and glued", PaperCraft),
        new("Driftwood", "Slats, sea glass, glowing globes", Driftwood),
        new("Gingerbread", "Fresh from the oven", Gingerbread),
        new("Little one", "All it needs is a little love", LittleOne),
        new("Grand hall", "Four metres, thirty gifts, a train", GrandHall),
        new("Rainbow party", "Every color, all blinking", RainbowParty),
        new("White Christmas", "Nothing but snow and crystal", WhiteChristmas),
        new("Jewel box", "Peacock colors on velvet green", JewelBox),
    ];

    /// <summary>Nothing on it: to decorate it yourself.</summary>
    public static readonly Preset BareTree = new("Bare tree", "Decorate it yourself", Bare);

    public static string IdOf(string name) => string.Join("-", new string(name.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : ' ').ToArray()).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    public static Preset Find(string name) => All.Append(BareTree).FirstOrDefault(p => p.Id == IdOf(name));

    private static List<Color> C(params string[] hex) => hex.Select(h => new Color(h)).ToList();

    private static TreeDesign Bare() => new() { Topper = { Type = TopperType.None }, Base = { Skirt = false, Gifts = 0 } };

    private static TreeDesign Classic() => new()
    {
        Tree = { Height = 2.2f, Width = 1.45f, Fullness = 0.15f, Droop = 6 },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 48, Size = 8.5f, Colors = C("c3141f", "8e0f1a"), Finish = Finish.Glossy },
            new() { Type = OrnamentType.Ball, Count = 38, Size = 7, Colors = C("d9a93f"), Finish = Finish.Satin, Seed = 2 },
            new() { Type = OrnamentType.Ball, Count = 20, Size = 7.5f, Colors = C("b3121d"), Finish = Finish.Glossy, Pattern = Pattern.Snow, PatternColor = new("f7efe0"), Seed = 3 },
            new() { Type = OrnamentType.Teardrop, Count = 16, Size = 11, Colors = C("e0b450"), Finish = Finish.Glitter, Placement = Placement.Random, Seed = 4 },
            new() { Type = OrnamentType.Bow, Count = 12, Size = 12, Colors = C("a80f1c"), Finish = Finish.Satin, Depth = 0, Hanger = 0, Seed = 5 },
        },
        Lights = { new() { Count = 340, Size = 1.4f, Colors = C("ffbf69"), Turns = 11 } },
        Garlands = { new() { Type = GarlandType.Beads, Thickness = 1.6f, Colors = C("d9a93f"), Turns = 6, Sag = 0.5f } },
        Topper = { Type = TopperType.Star, Size = 25, Color = new("ffcf5a"), Glow = 0.7f },
        Base = { Stand = StandType.Metal, StandColor = new("6e1a1d"), SkirtColor = new("9c121c"), SkirtTrim = new("f3eee4"), Gifts = 10, GiftColors = C("b3202a", "1f5a3c", "e8dcc0"), RibbonColors = C("e2b653", "f7f3ea") },
        Scene = { Setting = SettingType.Room, Light = 0.36f, BackdropColor = new("52685a"), Fireplace = true, Snowfall = 0.4f },
    };

    private static TreeDesign WinterForest() => new()
    {
        Tree = { Style = TreeStyle.Spruce, Height = 3, Width = 1.9f, Fullness = 0, Layers = 19, Density = 1.1f, Droop = 13, Irregularity = 0.5f, Trunk = 0.35f, Color = new("2c4f49"), TipColor = new("5f8c84"), Snow = 0.28f, Sparkle = 0.35f, Seed = 4 },
        Ornaments =
        {
            new() { Type = OrnamentType.Pinecone, Count = 34, Size = 11, SizeVariation = 0.35f, Colors = C("6b4328", "82552f"), Finish = Finish.Matte, Pattern = Pattern.Snow, PatternColor = new("f2f6ff"), Placement = Placement.Random },
            new() { Type = OrnamentType.Ball, Count = 54, Size = 4.5f, SizeVariation = 0.3f, Colors = C("b3121d", "d4242c"), Finish = Finish.Glossy, Placement = Placement.Clusters, Hanger = 1, Seed = 2 },
        },
        Lights = { new() { Count = 320, Size = 1.5f, Colors = C("ffb65c", "ffcf8f"), Effect = LightEffect.Twinkle, Speed = 0.6f, Turns = 11, Depth = 0.25f } },
        Topper = { Type = TopperType.None },
        Base = { Stand = StandType.None, Skirt = false, Gifts = 0 },
        Scene = { Setting = SettingType.Forest, Light = 0.3f, Snowfall = 0.55f, Bloom = 1 },
    };

    private static TreeDesign Nordic() => new()
    {
        Tree = { Height = 2.1f, Width = 1.2f, Fullness = -0.1f, Layers = 11, Density = 0.65f, Droop = 8, Irregularity = 0.35f, Color = new("2c5638"), TipColor = new("5f8a4d"), Seed = 3 },
        Ornaments =
        {
            new() { Type = OrnamentType.Star, Count = 26, Size = 10, Colors = C("d9b678", "c9a164"), Finish = Finish.Matte, Depth = 0.05f, Hanger = 4 },
            new() { Type = OrnamentType.Heart, Count = 22, Size = 7.5f, Colors = C("b3262b"), Finish = Finish.Matte, Pattern = Pattern.Dots, PatternColor = new("f7efe0"), Hanger = 4, Seed = 2 },
            new() { Type = OrnamentType.Ball, Count = 24, Size = 5, Colors = C("f2ece0", "c9a775"), Finish = Finish.Matte, Placement = Placement.Random, Seed = 3 },
            new() { Type = OrnamentType.Snowflake, Count = 12, Size = 9, Colors = C("f6f1e7"), Finish = Finish.Matte, Placement = Placement.Random, Hanger = 5, Seed = 4 },
        },
        Lights = { new() { Bulb = BulbType.Candle, Count = 34, Size = 3.2f, Colors = C("ffae52"), Effect = LightEffect.Candlelight, Path = LightPath.Scattered, Brightness = 1.3f, Depth = 0, To = 0.93f } },
        Garlands = { new() { Type = GarlandType.Beads, Thickness = 1.5f, Colors = C("b3262b", "b3262b", "e6d3ac"), Shine = 0.25f, Path = GarlandPath.Swags, Turns = 5, Sag = 0.6f } },
        Topper = { Type = TopperType.Star, Size = 24, Color = new("d9b678"), SecondColor = new("b98f52"), Finish = Finish.Matte, Glow = 0.1f },
        Base = { Stand = StandType.Crate, StandColor = new("a9825a"), Skirt = false, Gifts = 6, GiftColors = C("c4a27a", "efe7d8", "b3262b"), RibbonColors = C("b3262b", "f7f3ea") },
        Scene = { Setting = SettingType.Room, Light = 0.46f, BackdropColor = new("b9b2a3"), Fireplace = true, Snowfall = 0.5f },
    };

    private static TreeDesign Candy() => new()
    {
        Tree = { Height = 2, Width = 1.45f, Fullness = 0.35f, Layers = 16, Density = 1.15f, Droop = 3, Irregularity = 0.2f, Color = new("e88fb2"), TipColor = new("ffcfe0"), TrunkColor = new("d9b8a8"), Snow = 0.35f, SnowColor = new("ffffff"), Sparkle = 0.4f },
        Ornaments =
        {
            new() { Type = OrnamentType.CandyCane, Count = 26, Size = 14, SizeVariation = 0.1f, Colors = C("d8263f"), Finish = Finish.Glossy, Depth = 0, Hanger = 0 },
            new() { Type = OrnamentType.Ball, Count = 44, Size = 8.5f, Colors = C("e2506f", "6fcac6", "f7c45f"), Finish = Finish.Glossy, Pattern = Pattern.Swirl, PatternColor = new("fff6f2"), Seed = 2 },
            new() { Type = OrnamentType.Ball, Count = 34, Size = 5.5f, Colors = C("fbe3ec", "bfe9e4"), Finish = Finish.Satin, Seed = 3 },
            new() { Type = OrnamentType.Heart, Count = 16, Size = 8, Colors = C("d9365e"), Finish = Finish.Glitter, Placement = Placement.Random, Seed = 4 },
        },
        Lights = { new() { Count = 280, Size = 1.6f, Colors = C("ffe2c4", "ff9ec4"), Brightness = 0.7f, Effect = LightEffect.Twinkle, WireColor = new("f0b7cc"), Turns = 10 } },
        Garlands = { new() { Type = GarlandType.PaperChain, Thickness = 4, Colors = C("e2506f", "fbe3ec", "6fcac6", "f7c45f"), Shine = 0.2f, Turns = 5, Sag = 0.5f } },
        Topper = { Type = TopperType.Bow, Size = 34, Color = new("d9365e"), SecondColor = new("ffd9e6"), Finish = Finish.Satin, Glow = 0.1f },
        Base = { Stand = StandType.Pot, StandColor = new("fbf0ee"), SkirtColor = new("f7cfdd"), SkirtTrim = new("ffffff"), Gifts = 13, GiftColors = C("f28db4", "8fd6d2", "fff1f4", "f7c873"), RibbonColors = C("ffffff", "e2506f") },
        Scene = { Setting = SettingType.Room, Light = 0.55f, BackdropColor = new("e6b3c2"), Fireplace = false, Snowfall = 0.3f, Bloom = 0.6f },
    };

    private static TreeDesign MidnightGlass() => new()
    {
        Tree = { Style = TreeStyle.Spruce, Height = 2.4f, Width = 1.4f, Layers = 17, Density = 1.05f, Droop = 8, Irregularity = 0.25f, Color = new("1d3a4a"), TipColor = new("46738a"), Snow = 0.12f, Sparkle = 0.6f, Seed = 2 },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 46, Size = 8.5f, Colors = C("1d2f7a", "3558b8"), Finish = Finish.Glossy },
            new() { Type = OrnamentType.Ball, Count = 32, Size = 7, Colors = C("cfd6df"), Finish = Finish.Glossy, Seed = 2 },
            new() { Type = OrnamentType.Ball, Count = 18, Size = 9, Colors = C("b9d7f0"), Finish = Finish.Glass, Seed = 3 },
            new() { Type = OrnamentType.Icicle, Count = 44, Size = 15, SizeVariation = 0.4f, Colors = C("e6f1fb", "b9d7f0"), Finish = Finish.Glass, Placement = Placement.Random, Depth = 0, Seed = 4 },
            new() { Type = OrnamentType.Snowflake, Count = 26, Size = 10, SizeVariation = 0.3f, Colors = C("e9f0f8"), Finish = Finish.Glitter, Placement = Placement.Random, Depth = 0, Seed = 5 },
        },
        Lights = { new() { Count = 420, Size = 1.2f, Colors = C("dce9ff", "a9c8ff"), Effect = LightEffect.Twinkle, Speed = 0.7f, Turns = 13, WireColor = new("16242e") } },
        Garlands = { new() { Type = GarlandType.Beads, Thickness = 1.2f, Colors = C("d5dce6"), Shine = 1, Turns = 7, Sag = 0.5f } },
        Topper = { Type = TopperType.Snowflake, Size = 30, Color = new("dfeaf6"), SecondColor = new("8fb8f0"), Finish = Finish.Glitter, Glow = 0.8f },
        Base = { Stand = StandType.Metal, StandColor = new("8f99a8"), SkirtColor = new("1b2a5c"), SkirtTrim = new("cfd6df"), Gifts = 9, GiftColors = C("1d2f66", "cfd6df", "5d86c4"), RibbonColors = C("e6ebf2", "9fb9dd") },
        Scene = { Setting = SettingType.Room, Light = 0.24f, BackdropColor = new("33425f"), Fireplace = false, Snowfall = 0.6f, Bloom = 1 },
    };

    private static TreeDesign GoldAndCream() => new()
    {
        Tree = { Height = 2.3f, Width = 1.5f, Fullness = 0.2f, Layers = 17, Density = 1.1f, Droop = 5, Irregularity = 0.25f, Color = new("23462f"), TipColor = new("4c7347"), Seed = 5 },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 46, Size = 8, Colors = C("f3e8cf", "e9d9b8"), Finish = Finish.Satin },
            new() { Type = OrnamentType.Ball, Count = 42, Size = 7, Colors = C("d4a437", "b98b3c"), Finish = Finish.Glossy, Seed = 2 },
            new() { Type = OrnamentType.Ball, Count = 20, Size = 10, Colors = C("e3c078"), Finish = Finish.Satin, Pattern = Pattern.Diamonds, PatternColor = new("fff6e0"), Seed = 3 },
            new() { Type = OrnamentType.Snowflake, Count = 18, Size = 9, Colors = C("f0d695"), Finish = Finish.Glitter, Placement = Placement.Random, Seed = 4 },
            new() { Type = OrnamentType.Teardrop, Count = 14, Size = 12, Colors = C("f7eedb"), Finish = Finish.Glass, Seed = 5 },
        },
        Lights = { new() { Count = 460, Size = 1.2f, Colors = C("ffc67a"), Turns = 14 } },
        Garlands = { new() { Type = GarlandType.Ribbon, Thickness = 7, Colors = C("e0b966"), Shine = 0.7f, Turns = 4.5f, Sag = 0.35f } },
        Topper = { Type = TopperType.Bow, Size = 36, Color = new("e0b966"), SecondColor = new("f3e8cf"), Finish = Finish.Satin, Glow = 0.1f },
        Base = { Stand = StandType.Basket, StandColor = new("b8935f"), SkirtColor = new("efe4cc"), SkirtTrim = new("d4a94a"), Gifts = 12, GiftColors = C("f3e8cf", "d4a94a", "ffffff"), RibbonColors = C("d4a94a", "fff8ea") },
        Scene = { Setting = SettingType.Room, Light = 0.42f, BackdropColor = new("8a7a68"), Fireplace = true, Snowfall = 0.35f },
    };

    private static TreeDesign RetroAluminium() => new()
    {
        Tree = { Style = TreeStyle.Tinsel, Height = 1.9f, Width = 1.25f, Fullness = 0.25f, Layers = 13, Density = 0.9f, Droop = -6, Irregularity = 0.1f, NeedleLength = 1.2f, Color = new("c9ced6"), TipColor = new("ffffff"), TrunkColor = new("a8adb5"), Sparkle = 0.5f },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 56, Size = 8.5f, SizeVariation = 0, Colors = C("0f8f9c"), Finish = Finish.Satin, Placement = Placement.Even, Depth = 0 },
            new() { Type = OrnamentType.Teardrop, Count = 16, Size = 13, SizeVariation = 0, Colors = C("0f8f9c"), Finish = Finish.Glossy, Pattern = Pattern.Bands, PatternColor = new("eef3f4"), Depth = 0, Seed = 2 },
        },
        Lights = { new() { Bulb = BulbType.Cone, Count = 80, Size = 3.6f, Colors = C("ff4a2e", "ffb020", "34c759", "2e7bff"), Turns = 7, Brightness = 0.8f, WireColor = new("d5d8dc"), Depth = 0.1f } },
        Topper = { Type = TopperType.Spire, Size = 30, Color = new("0f8f9c"), SecondColor = new("eef3f4"), Glow = 0.1f },
        Base = { Stand = StandType.Metal, StandColor = new("b4bac2"), Skirt = false, Gifts = 7, GiftColors = C("e8743b", "0f8f9c", "f2c14e", "f4efe4"), RibbonColors = C("ffffff", "c8432b") },
        Scene = { Setting = SettingType.Studio, Light = 0.6f, BackdropColor = new("d98a62"), Snowfall = 0, Bloom = 0.6f },
    };

    private static TreeDesign PaperCraft() => new()
    {
        Tree = { Style = TreeStyle.Paper, Height = 2, Width = 1.3f, Fullness = 0.05f, Layers = 14, Droop = 0, Irregularity = 0.15f, Trunk = 0.28f, Color = new("2f7d57"), TipColor = new("8fd0a6"), TrunkColor = new("a9764c") },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 34, Size = 8, Colors = C("e4572e", "f2b134", "f7efe0"), Finish = Finish.Matte, Pattern = Pattern.Dots, PatternColor = new("ffffff"), Depth = 0 },
            new() { Type = OrnamentType.Star, Count = 24, Size = 9, Colors = C("f2b134", "f7efe0"), Finish = Finish.Matte, Depth = 0, Seed = 2 },
            new() { Type = OrnamentType.Heart, Count = 14, Size = 7.5f, Colors = C("e4572e"), Finish = Finish.Matte, Depth = 0, Seed = 3 },
        },
        Lights = { new() { Bulb = BulbType.Globe, Count = 70, Size = 2.2f, Colors = C("ffd79a"), Turns = 6, Brightness = 0.8f, WireColor = new("f4efe4"), Depth = 0 } },
        Garlands = { new() { Type = GarlandType.PaperChain, Thickness = 4.5f, Colors = C("e4572e", "f7efe0", "f2b134"), Shine = 0, Path = GarlandPath.Swags, Turns = 4, Sag = 0.6f, Depth = 0 } },
        Topper = { Type = TopperType.Star, Size = 28, Color = new("f2b134"), SecondColor = new("fbe3a6"), Finish = Finish.Matte, Glow = 0.1f },
        Base = { Stand = StandType.Pot, StandColor = new("e4572e"), Skirt = false, Gifts = 8, GiftColors = C("f2b134", "e4572e", "f7efe0", "3f8f8a"), RibbonColors = C("ffffff", "2f7d57") },
        Scene = { Setting = SettingType.Studio, Light = 0.78f, BackdropColor = new("e6d3b8"), Snowfall = 0, Bloom = 0.5f },
    };

    private static TreeDesign Driftwood() => new()
    {
        Tree = { Style = TreeStyle.Planks, Height = 1.9f, Width = 1.3f, Fullness = -0.05f, Layers = 14, Density = 0.9f, Irregularity = 0.12f, Trunk = 0.18f, Color = new("9c7f62"), TipColor = new("cdb497"), TrunkColor = new("6d5642"), Seed = 6 },
        Ornaments =
        {
            new() { Type = OrnamentType.Teardrop, Count = 22, Size = 8, SizeVariation = 0.4f, Colors = C("8fc0b2", "cfe4dc", "5f9ea0"), Finish = Finish.Glass, Hanger = 5, Depth = 0.05f },
            new() { Type = OrnamentType.Star, Count = 16, Size = 8, Colors = C("f1e8d8"), Finish = Finish.Matte, Hanger = 6, Depth = 0.1f, Seed = 2 },
            new() { Type = OrnamentType.Pinecone, Count = 12, Size = 8, Colors = C("7a5638"), Finish = Finish.Matte, Hanger = 3, Seed = 3 },
        },
        Lights = { new() { Bulb = BulbType.Globe, Count = 90, Size = 2.4f, Colors = C("ff9a3d", "ffb866"), Effect = LightEffect.Fade, Speed = 0.3f, Turns = 7, WireColor = new("2a2018"), Depth = 0.05f } },
        Garlands = { new() { Type = GarlandType.Beads, Thickness = 2.2f, Colors = C("e8dcc6", "c4a884"), Shine = 0.1f, Turns = 4, Sag = 0.5f } },
        Topper = { Type = TopperType.Star, Size = 22, Color = new("e6d5b8"), SecondColor = new("b0926c"), Finish = Finish.Matte, Glow = 0.15f },
        Base = { Stand = StandType.None, Skirt = false, Gifts = 5, GiftColors = C("d8c6a8", "7fa8a0", "f1e8d8"), RibbonColors = C("6d5642", "f7f3ea") },
        Scene = { Setting = SettingType.Room, Light = 0.28f, BackdropColor = new("4a5a62"), Fireplace = true, Snowfall = 0.2f },
    };

    private static TreeDesign Gingerbread() => new()
    {
        Tree = { Height = 2.05f, Width = 1.4f, Fullness = 0.25f, Droop = 8, Irregularity = 0.3f, Color = new("28522f"), TipColor = new("5b8743"), Snow = 0.22f, SnowColor = new("fffaf2"), Seed = 7 },
        Ornaments =
        {
            new() { Type = OrnamentType.Gingerbread, Count = 38, Size = 12, SizeVariation = 0.15f, Colors = C("a9652f", "b9753a"), Finish = Finish.Matte, PatternColor = new("fff8ec"), Depth = 0, Hanger = 3 },
            new() { Type = OrnamentType.CandyCane, Count = 22, Size = 13, SizeVariation = 0.1f, Colors = C("c81e2b"), Finish = Finish.Glossy, Depth = 0, Hanger = 0, Seed = 2 },
            new() { Type = OrnamentType.Ball, Count = 32, Size = 6.5f, Colors = C("c81e2b", "f8f1e4"), Finish = Finish.Glossy, Pattern = Pattern.Swirl, PatternColor = new("f8f1e4"), Seed = 3 },
            new() { Type = OrnamentType.Heart, Count = 14, Size = 9, Colors = C("a9652f"), Finish = Finish.Matte, Pattern = Pattern.Dots, PatternColor = new("fff8ec"), Placement = Placement.Random, Seed = 4 },
        },
        Lights = { new() { Count = 300, Size = 1.5f, Colors = C("ffb65c"), Turns = 11 } },
        Garlands = { new() { Type = GarlandType.Popcorn, Thickness = 3, Colors = C("fff3d6", "fff3d6", "c81e2b"), Shine = 0.1f, Path = GarlandPath.Swags, Turns = 6, Sag = 0.55f } },
        Topper = { Type = TopperType.Star, Size = 26, Color = new("c98a48"), SecondColor = new("fff8ec"), Finish = Finish.Matte, Glow = 0.15f },
        Base = { Stand = StandType.Basket, StandColor = new("a57a48"), SkirtColor = new("f4ead8"), SkirtTrim = new("c81e2b"), Gifts = 9, GiftColors = C("c89a66", "c81e2b", "f8f1e4"), RibbonColors = C("ffffff", "c81e2b") },
        Scene = { Setting = SettingType.Room, Light = 0.42f, BackdropColor = new("a06a4c"), Fireplace = true, Snowfall = 0.5f },
    };

    private static TreeDesign LittleOne() => new()
    {
        Tree = { Style = TreeStyle.Pine, Height = 0.85f, Width = 0.66f, Fullness = -0.1f, Layers = 7, Density = 0.4f, Droop = 20, Irregularity = 0.9f, Trunk = 0.2f, NeedleLength = 0.8f, Color = new("46692f"), TipColor = new("86a34f"), Seed = 5 },
        // one ball, near the top in front, too heavy for its branch
        Placed = { new() { Type = OrnamentType.Ball, Size = 7, Color = new("d3121e"), Finish = Finish.Glossy, Height = 0.5f, Angle = 1.15f } },
        Topper = { Type = TopperType.None },
        Base = { Stand = StandType.None, SkirtColor = new("4f86c6"), SkirtTrim = new("7fabdd"), Gifts = 0 },
        Scene = { Setting = SettingType.Forest, Light = 0.62f, Snowfall = 0.35f },
    };

    private static TreeDesign GrandHall() => new()
    {
        Tree = { Height = 4, Width = 2.5f, Fullness = 0.1f, Layers = 26, Density = 1.15f, Droop = 7, Irregularity = 0.25f, Trunk = 0.45f, Color = new("1f4a2c"), TipColor = new("467a3c"), Seed = 8 },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 110, Size = 12, Colors = C("b3121d", "7c1020"), Finish = Finish.Glossy },
            new() { Type = OrnamentType.Ball, Count = 100, Size = 10, Colors = C("d4a437", "e6c46a"), Finish = Finish.Satin, Seed = 2 },
            new() { Type = OrnamentType.Teardrop, Count = 40, Size = 17, Colors = C("e0b450"), Finish = Finish.Glitter, Seed = 3 },
            new() { Type = OrnamentType.Bell, Count = 36, Size = 12, Colors = C("e2b84f"), Finish = Finish.Glossy, Placement = Placement.Random, Seed = 4 },
            new() { Type = OrnamentType.Bow, Count = 26, Size = 20, Colors = C("a80f1c"), Finish = Finish.Satin, Depth = 0, Hanger = 0, Seed = 5 },
        },
        Lights =
        {
            new() { Count = 600, Size = 1.8f, Colors = C("ffbf69"), Turns = 17 },
            new() { Bulb = BulbType.Globe, Count = 90, Size = 3.5f, Colors = C("ffd394"), Effect = LightEffect.Twinkle, Speed = 0.5f, Path = LightPath.Scattered, Seed = 2 },
        },
        Garlands =
        {
            new() { Type = GarlandType.Ribbon, Thickness = 10, Colors = C("a80f1c"), Shine = 0.6f, Turns = 5, Sag = 0.4f },
            new() { Type = GarlandType.Beads, Thickness = 2.4f, Colors = C("e0b450"), Turns = 7, Phase = 180, Reverse = true, Sag = 0.55f },
        },
        Topper = { Type = TopperType.Angel, Size = 48, Color = new("f6ead2"), SecondColor = new("e2b84f"), Finish = Finish.Satin, Glow = 0.4f },
        Base = { Stand = StandType.Pot, StandColor = new("7a5a2e"), SkirtColor = new("8a101a"), SkirtTrim = new("e2b84f"), Gifts = 30, GiftSize = 1.3f, GiftColors = C("b3202a", "1f5a3c", "e8dcc0", "c99a3c", "2c3f6e"), RibbonColors = C("e2b653", "f7f3ea", "a80f1c"), Train = true, TrainColor = new("b3202a") },
        Scene = { Setting = SettingType.Room, Light = 0.42f, BackdropColor = new("6b3a34"), Fireplace = true, Snowfall = 0.4f },
    };

    private static TreeDesign RainbowParty() => new()
    {
        Tree = { Height = 2.2f, Width = 1.5f, Fullness = 0.3f, Layers = 16, Density = 1.1f, Irregularity = 0.2f, Color = new("1f5a34"), TipColor = new("4f9a48"), Seed = 3 },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 120, Size = 8.5f, Colors = C("e02d2d", "f28a1e", "f7d22e", "2fa84f", "2b72d6", "8a3fc0"), ColorOrder = ColorOrder.BottomToTop, Finish = Finish.Glossy, Depth = 0.05f },
            new() { Type = OrnamentType.Star, Count = 26, Size = 8, Colors = C("ffffff"), Finish = Finish.Glitter, Placement = Placement.Random, Depth = 0, Seed = 2 },
        },
        Lights =
        {
            new() { Count = 260, Size = 1.6f, Colors = C("ff3b30", "ffb020", "35d04a", "2e7bff", "d14bff"), Effect = LightEffect.Blink, Speed = 0.7f, Turns = 10 },
            new() { Bulb = BulbType.Globe, Count = 60, Size = 2.8f, Colors = C("ffb020", "ff4fa3", "35c8ff"), Effect = LightEffect.Chase, Turns = 5, Depth = 0, Seed = 2 },
        },
        Garlands = { new() { Type = GarlandType.Tinsel, Thickness = 5, Colors = C("e6e9ee", "f04f9a", "35c8ff"), Shine = 1, Turns = 4, Sag = 0.45f } },
        Topper = { Type = TopperType.MoravianStar, Size = 32, Color = new("fff2c4"), SecondColor = new("ff9ecb"), Finish = Finish.Glass, Glow = 1.2f },
        Base = { Stand = StandType.Pot, StandColor = new("2b72d6"), SkirtColor = new("8a3fc0"), SkirtTrim = new("f7d22e"), Gifts = 16, GiftColors = C("e02d2d", "f28a1e", "f7d22e", "2fa84f", "2b72d6", "8a3fc0"), RibbonColors = C("ffffff", "f7d22e"), Train = true, TrainColor = new("2b72d6") },
        Scene = { Setting = SettingType.Room, Light = 0.3f, BackdropColor = new("4a4478"), Fireplace = false, Snowfall = 0.3f, Bloom = 1 },
    };

    private static TreeDesign WhiteChristmas() => new()
    {
        Tree = { Height = 2.3f, Width = 1.45f, Fullness = 0.1f, Layers = 17, Density = 1.1f, Droop = 10, Color = new("7f9a96"), TipColor = new("c9d8d6"), Snow = 0.7f, SnowColor = new("f4f8ff"), Sparkle = 0.6f, TrunkColor = new("8d8178"), Seed = 9 },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 46, Size = 8.5f, Colors = C("ccd5e0", "7d9ac2"), Finish = Finish.Glossy },
            new() { Type = OrnamentType.Ball, Count = 26, Size = 9.5f, Colors = C("a9c6e4"), Finish = Finish.Glass, Seed = 2 },
            new() { Type = OrnamentType.Snowflake, Count = 34, Size = 11, SizeVariation = 0.4f, Colors = C("ffffff", "d8e6f2"), Finish = Finish.Glitter, Depth = 0, Seed = 3 },
            new() { Type = OrnamentType.Icicle, Count = 40, Size = 14, SizeVariation = 0.4f, Colors = C("eaf3fb"), Finish = Finish.Glass, Placement = Placement.Random, Depth = 0, Seed = 4 },
        },
        Lights = { new() { Count = 380, Size = 1.3f, Colors = C("fff1dc", "ffe2b8"), Effect = LightEffect.Sparkle, Speed = 0.8f, Turns = 12, WireColor = new("e8ecef") } },
        Topper = { Type = TopperType.MoravianStar, Size = 32, Color = new("ffffff"), SecondColor = new("dcebf8"), Finish = Finish.Glass, Glow = 0.9f },
        Base = { Stand = StandType.Metal, StandColor = new("c3cad3"), SkirtColor = new("f4f6f8"), SkirtTrim = new("c3cad3"), Gifts = 10, GiftColors = C("ffffff", "d3dae2", "aebccb"), RibbonColors = C("c3cad3", "ffffff") },
        Scene = { Setting = SettingType.Room, Light = 0.34f, BackdropColor = new("6f8093"), Fireplace = false, Snowfall = 0.8f },
    };

    private static TreeDesign JewelBox() => new()
    {
        Tree = { Height = 2.25f, Width = 1.5f, Fullness = 0.3f, Layers = 17, Density = 1.2f, Droop = 4, Irregularity = 0.25f, Color = new("143d2c"), TipColor = new("2f6b48"), Seed = 11 },
        Ornaments =
        {
            new() { Type = OrnamentType.Ball, Count = 60, Size = 8.5f, Colors = C("b0186e", "5f2fb8", "0f9482", "2460d0"), Finish = Finish.Glossy },
            new() { Type = OrnamentType.Ball, Count = 26, Size = 9.5f, Colors = C("0e7b6c", "8d1258"), Finish = Finish.Satin, Pattern = Pattern.Diamonds, PatternColor = new("e2b84f"), Seed = 2 },
            new() { Type = OrnamentType.Teardrop, Count = 24, Size = 13, Colors = C("4a2390", "1c4fb0"), Finish = Finish.Glass, Seed = 3 },
            new() { Type = OrnamentType.Ball, Count = 34, Size = 5, Colors = C("d9a93f"), Finish = Finish.Glitter, Placement = Placement.Random, Seed = 4 },
        },
        Lights = { new() { Count = 380, Size = 1.3f, Colors = C("ffbf69"), Effect = LightEffect.Wave, Speed = 0.4f, Turns = 12 } },
        Garlands = { new() { Type = GarlandType.Beads, Thickness = 1.8f, Colors = C("d9a93f"), Path = GarlandPath.Swags, Turns = 6, Sag = 0.7f } },
        Topper = { Type = TopperType.Spire, Size = 34, Color = new("d9a93f"), SecondColor = new("8d1258"), Finish = Finish.Glossy, Glow = 0.2f },
        Base = { Stand = StandType.Pot, StandColor = new("3a1f4a"), SkirtColor = new("4a1a5c"), SkirtTrim = new("d9a93f"), Gifts = 11, GiftColors = C("4a2390", "0e7b6c", "8d1258", "e8d6a8"), RibbonColors = C("e2b84f") },
        Scene = { Setting = SettingType.Room, Light = 0.44f, BackdropColor = new("2f5a5c"), Fireplace = true, Snowfall = 0.3f },
    };
}
