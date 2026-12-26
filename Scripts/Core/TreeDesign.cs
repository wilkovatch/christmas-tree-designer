using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

public enum TreeStyle { Fir, Spruce, Pine, Tinsel, Paper, Planks }
public enum OrnamentType { Ball, Teardrop, Icicle, Star, Heart, Snowflake, Bell, CandyCane, Pinecone, Bow, Gift, Gingerbread }
public enum Finish { Glossy, Satin, Matte, Glitter, Glass }
public enum Pattern { Plain, Stripes, Bands, Dots, Swirl, Diamonds, Snow }
public enum Placement { Even, Random, Spiral, Rows, Clusters }
public enum ColorOrder { Alternate, Random, BottomToTop }
public enum BulbType { Mini, Globe, Cone, Candle, Star, Snowflake }
public enum LightPath { Spiral, Vertical, Zigzag, Scattered }
public enum LightEffect { Steady, Twinkle, Blink, Chase, Fade, Wave, Sparkle, Candlelight }
public enum GarlandType { Tinsel, Beads, Ribbon, Popcorn, PaperChain, Stars }
public enum GarlandPath { Spiral, Swags }
public enum TopperType { None, Star, MoravianStar, Snowflake, Angel, Bow, Spire }
public enum StandType { None, Metal, Pot, Basket, Crate }
public enum SettingType { Room, Forest, Studio }

/// <summary>The tree itself. Lengths are metres.</summary>
public sealed class TreeOptions
{
    [Option("Type", Tip = "What the tree is made of")] public TreeStyle Style { get; set; } = TreeStyle.Fir;
    [Option("Height", 0.6, 4, 0.05, Unit = "m", Group = "Shape")] public float Height { get; set; } = 2.2f;
    [Option("Width", 0.3, 3, 0.05, Unit = "m")] public float Width { get; set; } = 1.4f;
    [Option("Fullness", -1, 1, 0.05, Tip = "Slender and flared at the bottom, or round and full")] public float Fullness { get; set; } = 0.1f;
    [Option("Bare trunk", 0.1, 1, 0.02, Unit = "m", Tip = "How high the lowest branches are")] public float Trunk { get; set; } = 0.3f;
    [Option("Layers", 5, 30, 1, Tip = "Levels of branches")] public int Layers { get; set; } = 15;
    [Option("Density", 0.3, 1.6, 0.05, Tip = "How many branches and twigs")] public float Density { get; set; } = 1f;
    [Option("Droop", -30, 45, 1, Unit = "°", Tip = "Branches point up or hang down")] [ShowIf(nameof(Style), TreeStyle.Planks, Not = true)]
    public float Droop { get; set; } = 5f;
    [Option("Irregularity", 0, 1, 0.05, Tip = "From perfectly regular to wild")] public float Irregularity { get; set; } = 0.35f;
    [Option("Needle length", 0.4, 2.5, 0.05, Unit = "×")] [ShowIf(nameof(Style), TreeStyle.Paper, TreeStyle.Planks, Not = true)]
    public float NeedleLength { get; set; } = 1f;
    [Option("Color", Group = "Colors")] public Color Color { get; set; } = TreeStyles.DefaultColor(TreeStyle.Fir);
    [Option("Tip color", Tip = "The young needles at the end of the branches")] public Color TipColor { get; set; } = TreeStyles.DefaultTipColor(TreeStyle.Fir);
    [Option("Trunk color")] public Color TrunkColor { get; set; } = new("5a4030");
    [Option("Snow", 0, 1, 0.05, Unit = "%", Group = "Frosting", Tip = "Snow lying on the branches")] public float Snow { get; set; } = 0f;
    [Option("Snow color")] public Color SnowColor { get; set; } = new("f2f6ff");
    [Option("Sparkle", 0, 1, 0.05, Unit = "%", Tip = "Glitter that flashes as you move")] public float Sparkle { get; set; } = 0f;
    [Option("Variation", IsSeed = true, Tip = "Another tree with the same options")] public int Seed { get; set; } = 1;
}

/// <summary>Colours a tree type starts with. Changing the type swaps them unless the user has picked others.</summary>
public static class TreeStyles
{
    public static Color DefaultColor(TreeStyle style) => style switch
    {
        TreeStyle.Fir => new Color("1f4a2c"),
        TreeStyle.Spruce => new Color("3b6468"),
        TreeStyle.Pine => new Color("3a5f2a"),
        TreeStyle.Tinsel => new Color("c9ced6"),
        TreeStyle.Paper => new Color("2f7d57"),
        _ => new Color("b98a5a"),
    };

    public static Color DefaultTipColor(TreeStyle style) => style switch
    {
        TreeStyle.Fir => new Color("4b7d3c"),
        TreeStyle.Spruce => new Color("8fb5b8"),
        TreeStyle.Pine => new Color("7d9c45"),
        TreeStyle.Tinsel => new Color("ffffff"),
        TreeStyle.Paper => new Color("7cc49a"),
        _ => new Color("d9b184"),
    };
}

/// <summary>A set of the same kind of ornament, hung automatically.</summary>
public sealed class OrnamentLayer
{
    [Option("Show")] public bool Enabled { get; set; } = true;
    [Option("Type")] public OrnamentType Type { get; set; } = OrnamentType.Ball;
    [Option("Count", 0, 300, 1)] public int Count { get; set; } = 40;
    [Option("Size", 2, 25, 0.5, Unit = "cm")] public float Size { get; set; } = 8f;
    [Option("Size variation", 0, 1, 0.05, Unit = "%")] public float SizeVariation { get; set; } = 0.2f;
    [Option("Colors", Group = "Look")] public List<Color> Colors { get; set; } = new() { new Color("c3141f") };
    [Option("Color order")] public ColorOrder ColorOrder { get; set; } = ColorOrder.Random;
    [Option("Finish")] public Finish Finish { get; set; } = Finish.Glossy;
    [Option("Pattern")] [ShowIf(nameof(Type), OrnamentType.CandyCane, Not = true)] public Pattern Pattern { get; set; } = Pattern.Plain;
    [Option("Second color", Tip = "Patterns, candy cane stripes, ribbons and icing")] public Color PatternColor { get; set; } = new("f7efe0");
    [Option("Placement", Group = "Placement")] public Placement Placement { get; set; } = Placement.Even;
    [Option("From", 0, 1, 0.01, Unit = "%", Tip = "Lowest height, from the bottom to the top of the tree")] public float From { get; set; } = 0f;
    [Option("To", 0, 1, 0.01, Unit = "%", Tip = "Greatest height")] public float To { get; set; } = 0.95f;
    [Option("Depth", 0, 1, 0.05, Unit = "%", Tip = "At the tips of the branches, or deep inside the tree")] public float Depth { get; set; } = 0.1f;
    [Option("Hanger length", 0, 20, 0.5, Unit = "cm")] public float Hanger { get; set; } = 2f;
    [Option("Variation", IsSeed = true)] public int Seed { get; set; } = 1;
}

/// <summary>An ornament hung by hand. Its place is relative to the tree, so that it follows the tree's shape.</summary>
public sealed class PlacedOrnament
{
    public OrnamentType Type { get; set; } = OrnamentType.Ball;
    public float Size { get; set; } = 9f;
    public Color Color { get; set; } = new("c3141f");
    public Finish Finish { get; set; } = Finish.Glossy;
    public Pattern Pattern { get; set; } = Pattern.Plain;
    public Color PatternColor { get; set; } = new("f7efe0");
    /// <summary>0 at the lowest branches, 1 at the top.</summary>
    public float Height { get; set; }
    /// <summary>Radians around the trunk, as in <see cref="TreeShape.Direction"/>.</summary>
    public float Angle { get; set; }
}

public sealed class LightString
{
    [Option("Show")] public bool Enabled { get; set; } = true;
    [Option("Bulb")] public BulbType Bulb { get; set; } = BulbType.Mini;
    [Option("Count", 5, 600, 1)] public int Count { get; set; } = 220;
    [Option("Size", 0.5, 8, 0.1, Unit = "cm")] public float Size { get; set; } = 1.4f;
    [Option("Colors", Group = "Light")] public List<Color> Colors { get; set; } = new() { new Color("ffbf69") };
    [Option("Color order")] public ColorOrder ColorOrder { get; set; } = ColorOrder.Alternate;
    [Option("Brightness", 0, 3, 0.05, Unit = "%")] public float Brightness { get; set; } = 1f;
    [Option("Effect")] public LightEffect Effect { get; set; } = LightEffect.Steady;
    [Option("Speed", 0.1, 4, 0.1, Unit = "×")] [ShowIf(nameof(Effect), LightEffect.Steady, Not = true)] public float Speed { get; set; } = 1f;
    [Option("Path", Group = "Placement")] public LightPath Path { get; set; } = LightPath.Spiral;
    [Option("Turns", 1, 24, 0.5, Tip = "Times around the tree, or strands")] [ShowIf(nameof(Path), LightPath.Scattered, Not = true)] public float Turns { get; set; } = 9f;
    [Option("From", 0, 1, 0.01, Unit = "%")] public float From { get; set; } = 0f;
    [Option("To", 0, 1, 0.01, Unit = "%")] public float To { get; set; } = 1f;
    [Option("Depth", 0, 1, 0.05, Unit = "%", Tip = "On the surface, or tucked into the branches")] public float Depth { get; set; } = 0.15f;
    [Option("Wire")] [ShowIf(nameof(Path), LightPath.Scattered, Not = true)] public bool Wire { get; set; } = true;
    [Option("Wire color")] [ShowIf(nameof(Wire), true)] public Color WireColor { get; set; } = new("14301d");
    [Option("Variation", IsSeed = true)] public int Seed { get; set; } = 1;
}

public sealed class Garland
{
    [Option("Show")] public bool Enabled { get; set; } = true;
    [Option("Type")] public GarlandType Type { get; set; } = GarlandType.Tinsel;
    [Option("Thickness", 0.5, 15, 0.5, Unit = "cm")] public float Thickness { get; set; } = 5f;
    [Option("Colors", Group = "Look")] public List<Color> Colors { get; set; } = new() { new Color("d9a441") };
    [Option("Shine", 0, 1, 0.05, Unit = "%")] public float Shine { get; set; } = 0.8f;
    [Option("Path", Group = "Placement")] public GarlandPath Path { get; set; } = GarlandPath.Spiral;
    [Option("Turns", 1, 14, 0.5, Tip = "Times around the tree, or rows of swags")] public float Turns { get; set; } = 5f;
    [Option("Start angle", 0, 360, 5, Unit = "°")] public float Phase { get; set; } = 0f;
    [Option("Other direction")] public bool Reverse { get; set; }
    [Option("Sag", 0, 1, 0.05, Unit = "%", Tip = "How much it hangs between the branches")] public float Sag { get; set; } = 0.4f;
    [Option("From", 0, 1, 0.01, Unit = "%")] public float From { get; set; } = 0.03f;
    [Option("To", 0, 1, 0.01, Unit = "%")] public float To { get; set; } = 0.95f;
    [Option("Depth", 0, 1, 0.05, Unit = "%")] public float Depth { get; set; } = 0.05f;
}

public sealed class TopperOptions
{
    [Option("Type")] public TopperType Type { get; set; } = TopperType.Star;
    [Option("Size", 5, 60, 1, Unit = "cm")] [ShowIf(nameof(Type), TopperType.None, Not = true)] public float Size { get; set; } = 24f;
    [Option("Color")] [ShowIf(nameof(Type), TopperType.None, Not = true)] public Color Color { get; set; } = new("ffcf5a");
    [Option("Second color")] [ShowIf(nameof(Type), TopperType.None, Not = true)] public Color SecondColor { get; set; } = new("fff3cf");
    [Option("Finish")] [ShowIf(nameof(Type), TopperType.None, Not = true)] public Finish Finish { get; set; } = Finish.Glossy;
    [Option("Glow", 0, 2, 0.05, Unit = "%", Tip = "Light from inside")] [ShowIf(nameof(Type), TopperType.None, Not = true)] public float Glow { get; set; } = 0.6f;
}

/// <summary>What the tree stands in and what lies under it.</summary>
public sealed class BaseOptions
{
    [Option("Stand")] public StandType Stand { get; set; } = StandType.Metal;
    [Option("Stand color")] [ShowIf(nameof(Stand), StandType.None, Not = true)] public Color StandColor { get; set; } = new("7c1f22");
    [Option("Tree skirt")] public bool Skirt { get; set; } = true;
    [Option("Skirt color")] [ShowIf(nameof(Skirt), true)] public Color SkirtColor { get; set; } = new("a3161f");
    [Option("Skirt trim")] [ShowIf(nameof(Skirt), true)] public Color SkirtTrim { get; set; } = new("f3eee4");
    [Option("Gifts", 0, 40, 1, Group = "Gifts")] public int Gifts { get; set; } = 9;
    [Option("Gift size", 0.4, 2, 0.05, Unit = "×")] public float GiftSize { get; set; } = 1f;
    [Option("Paper colors")] public List<Color> GiftColors { get; set; } = new() { new Color("b3202a"), new Color("1f5a3c"), new Color("e8dcc0") };
    [Option("Ribbon colors")] public List<Color> RibbonColors { get; set; } = new() { new Color("e2b653"), new Color("f7f3ea") };
    [Option("Variation", IsSeed = true)] public int Seed { get; set; } = 1;
    [Option("Toy train", Group = "Toy train")] public bool Train { get; set; }
    [Option("Train color")] [ShowIf(nameof(Train), true)] public Color TrainColor { get; set; } = new("b3202a");
    [Option("Train speed", 0, 3, 0.1, Unit = "×")] [ShowIf(nameof(Train), true)] public float TrainSpeed { get; set; } = 1f;
}

public sealed class SceneOptions
{
    [Option("Place")] public SettingType Setting { get; set; } = SettingType.Room;
    [Option("Room light", 0, 1, 0.02, Unit = "%", Tip = "Turn it down to see the tree's own lights")] public float Light { get; set; } = 0.35f;
    [Option("Wall color")] [ShowIf(nameof(Setting), SettingType.Forest, Not = true)] public Color BackdropColor { get; set; } = new("5d6f63");
    [Option("Fireplace")] [ShowIf(nameof(Setting), SettingType.Room)] public bool Fireplace { get; set; } = true;
    [Option("Snowfall", 0, 1, 0.05, Unit = "%", Tip = "In the living room it falls outside the window")] public float Snowfall { get; set; } = 0.4f;
    [Option("Light glow", 0, 2, 0.05, Unit = "%", Group = "Camera", Tip = "The halo around bright lights")] public float Bloom { get; set; } = 0.8f;
    [Option("Exposure", 0.4, 2, 0.05, Unit = "×")] public float Exposure { get; set; } = 1f;
    [Option("Background blur", 0, 1, 0.05, Unit = "%")] public float Blur { get; set; } = 0f;
    [Option("Turntable", -30, 30, 1, Unit = "°/s", Tip = "Turns the view around the tree")] public float Turntable { get; set; } = 0f;
}

/// <summary>Everything the user designs. Plain data: saved as JSON, compared by section to rebuild only what changed.</summary>
public sealed class TreeDesign
{
    public string Name { get; set; } = T("My tree");
    public TreeOptions Tree { get; set; } = new();
    public List<OrnamentLayer> Ornaments { get; set; } = new();
    public List<PlacedOrnament> Placed { get; set; } = new();
    public List<LightString> Lights { get; set; } = new();
    public List<Garland> Garlands { get; set; } = new();
    public TopperOptions Topper { get; set; } = new();
    public BaseOptions Base { get; set; } = new();
    public SceneOptions Scene { get; set; } = new();

    public const int MaxLayers = 12, MaxPlaced = 300, MaxColors = 12;

    private static readonly JsonSerializerOptions Compact = MakeOptions(false), Indented = MakeOptions(true);

    private static JsonSerializerOptions MakeOptions(bool indented) => new()
    {
        WriteIndented = indented,
        Converters = { new ColorConverter(), new JsonStringEnumConverter() },
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public string ToJson(bool indented = false) => JsonSerializer.Serialize(this, indented ? Indented : Compact);
    /// <summary>The JSON of any part of a design; two parts are the same exactly when their keys are.</summary>
    public static string Key(object part) => JsonSerializer.Serialize(part, part.GetType(), Compact);

    /// <summary>Reads a design, with every value brought into its range. Throws JsonException on anything else than a design.</summary>
    public static TreeDesign FromJson(string json)
    {
        var design = JsonSerializer.Deserialize<TreeDesign>(json, Compact) ?? throw new JsonException("Empty design");
        design.Sanitize();
        return design;
    }

    public TreeDesign Clone() => FromJson(ToJson());

    /// <summary>A copy of one part (layer, options...).</summary>
    public static T CloneOf<T>(T part) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(part, Compact), Compact);

    /// <summary>Replaces missing parts by defaults and clamps the numbers to their options' ranges (hand-edited files).</summary>
    public void Sanitize()
    {
        Name = string.IsNullOrWhiteSpace(Name) ? T("My tree") : Name.Trim();
        if (Name.Length > 60) Name = string.Concat(Name.EnumerateRunes().Take(60));
        Tree ??= new(); Topper ??= new(); Base ??= new(); Scene ??= new();
        Ornaments = Trim(Ornaments, MaxLayers); Lights = Trim(Lights, MaxLayers); Garlands = Trim(Garlands, MaxLayers); Placed = Trim(Placed, MaxPlaced);
        Fix(Tree); Fix(Topper); Fix(Base); Fix(Scene);
        foreach (var layer in Ornaments) { Fix(layer); if (layer.From > layer.To) (layer.From, layer.To) = (layer.To, layer.From); }
        foreach (var layer in Lights) { Fix(layer); if (layer.From > layer.To) (layer.From, layer.To) = (layer.To, layer.From); }
        foreach (var layer in Garlands) { Fix(layer); if (layer.From > layer.To) (layer.From, layer.To) = (layer.To, layer.From); }
        foreach (var o in Placed)
        {
            o.Size = Clean(o.Size, 2, 25, 9); o.Height = Clean(o.Height, 0, 1, 0.5f); o.Angle = Clean(o.Angle, -100, 100, 0);
            if (!Enum.IsDefined(o.Type)) o.Type = OrnamentType.Ball;
            if (!Enum.IsDefined(o.Finish)) o.Finish = Finish.Glossy;
            if (!Enum.IsDefined(o.Pattern)) o.Pattern = Pattern.Plain;
        }
    }

    private static List<T> Trim<T>(List<T> list, int max)
    {
        list ??= new();
        list.RemoveAll(item => item == null);
        if (list.Count > max) list.RemoveRange(max, list.Count - max);
        return list;
    }

    private static float Clean(float value, double min, double max, float fallback) => float.IsFinite(value) ? (float)Math.Clamp(value, min, max) : fallback;

    private static void Fix(object part)
    {
        foreach (var property in part.GetType().GetProperties())
        {
            if (Attribute.GetCustomAttribute(property, typeof(OptionAttribute)) is not OptionAttribute option) continue;
            object value = property.GetValue(part);
            if (value is float f) property.SetValue(part, Clean(f, option.Min, option.Max, (float)option.Min));
            else if (value is int i && !option.IsSeed) property.SetValue(part, (int)Math.Clamp(i, option.Min, option.Max));
            else if (value is Enum e && !Enum.IsDefined(property.PropertyType, e)) property.SetValue(part, Enum.GetValues(property.PropertyType).GetValue(0));
            else if (property.PropertyType == typeof(List<Color>))
            {
                var colors = (List<Color>)value ?? new();
                if (colors.Count == 0) colors.Add(Colors.White);
                if (colors.Count > MaxColors) colors.RemoveRange(MaxColors, colors.Count - MaxColors);
                property.SetValue(part, colors);
            }
        }
    }

    /// <summary>Colours as "#rrggbb".</summary>
    private sealed class ColorConverter : JsonConverter<Color>
    {
        public override Color Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            string text = reader.TokenType == JsonTokenType.String ? reader.GetString() : null;
            if (text == null || !Color.HtmlIsValid(text)) throw new JsonException("Not a colour: " + text);
            return new Color(text);
        }

        public override void Write(Utf8JsonWriter writer, Color value, JsonSerializerOptions options) => writer.WriteStringValue("#" + value.ToHtml(false));
    }
}
