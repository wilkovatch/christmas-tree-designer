using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The interface's icons: vector drawings on a 24 × 24 grid, written here as SVG and turned into textures when first
/// used. They are white, controls colour them. The kinds of things have the names of their enum values ("OrnamentType.Bell").
/// </summary>
public static class Icons
{
    private static readonly Dictionary<string, Texture2D> Cache = new();

    public static bool Has(string name) => Drawings.ContainsKey(name);
    public static string NameOf(Enum value) => value.GetType().Name + "." + value;

    public static Texture2D Get(string name)
    {
        if (Cache.TryGetValue(name, out var texture)) return texture;
        string svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"24\" height=\"24\" viewBox=\"0 0 24 24\" fill=\"none\" stroke=\"#fff\" stroke-width=\"1.6\" "
            + "stroke-linecap=\"round\" stroke-linejoin=\"round\">" + Drawings[name] + "</svg>";
        var image = new Image();
        image.LoadSvgFromString(svg, 4);
        image.GenerateMipmaps();
        return Cache[name] = ImageTexture.CreateFromImage(image);
    }

    // P: an outline, F: an outline with a faint fill, S: a solid shape
    private static string P(string path) => $"<path d=\"{path}\"/>";
    private static string F(string path) => $"<path d=\"{path}\" fill=\"#fff\" fill-opacity=\"0.22\"/>";
    private static string S(string path) => $"<path d=\"{path}\" fill=\"#fff\" stroke=\"none\"/>";
    private static string Ring(double x, double y, double r) => FormattableString.Invariant($"<circle cx=\"{x}\" cy=\"{y}\" r=\"{r}\" fill=\"#fff\" fill-opacity=\"0.22\"/>");
    private static string Dot(double x, double y, double r) => FormattableString.Invariant($"<circle cx=\"{x}\" cy=\"{y}\" r=\"{r}\" fill=\"#fff\" stroke=\"none\"/>");

    private static string Star(double x, double y, int points, double outer, double inner)
    {
        var path = new StringBuilder();
        for (int i = 0; i < 2 * points; i++)
        {
            double a = Math.PI * i / points - Math.PI / 2, r = i % 2 == 0 ? outer : inner;
            path.Append(i == 0 ? 'M' : 'L').Append(string.Create(CultureInfo.InvariantCulture, $"{x + r * Math.Cos(a):0.##} {y + r * Math.Sin(a):0.##}"));
        }
        return path + "z";
    }

    private static string Flake(double x, double y, double size)
    {
        var path = new StringBuilder();
        for (int i = 0; i < 6; i++)
        {
            double a = Math.PI * i / 3 - Math.PI / 2;
            path.Append(string.Create(CultureInfo.InvariantCulture, $"M{x:0.##} {y:0.##}L{x + size * Math.Cos(a):0.##} {y + size * Math.Sin(a):0.##}"));
            foreach (int side in new[] { -1, 1 })
                path.Append(string.Create(CultureInfo.InvariantCulture,
                    $"M{x + 0.55 * size * Math.Cos(a):0.##} {y + 0.55 * size * Math.Sin(a):0.##}L{x + 0.9 * size * Math.Cos(a + side * 0.38):0.##} {y + 0.9 * size * Math.Sin(a + side * 0.38):0.##}"));
        }
        return path.ToString();
    }

    private const string Fir = "M12 2.6 7.8 8.4h2L5.8 13.6h2.4L3.8 19h16.4l-4.4-5.4h2.4l-4-5.2h2z", Eye = "M2.5 12S6 5.8 12 5.8 21.5 12 21.5 12 18 18.2 12 18.2 2.5 12 2.5 12z",
        Clip = "M8.5 4.8H6v15.7h12V4.8h-2.5M8.5 3.2h7v3.2h-7z", BowShape = "M12 11C9 6.2 4 5.4 3.6 7.6v6.6c.4 2.2 5.4 1.4 8.4-3.2 3 4.600 8 5.400 8.400 3.200V7.600C20 5.400 15 6.200 12 11z",
        GiftShape = "M4.500 11.500h15v8.700h-15zM3.300 7.700h17.400v3.800H3.300z", GiftRibbon = "M12 7.700v12.500M12 7.700C8.500 7.700 6.800 6.200 7.400 4.700 8.100 3 11.400 3.800 12 7.700c.6-3.900 3.900-4.700 4.600-3 .6 1.500-1.100 3-4.600 3";

    private static readonly Dictionary<string, string> Drawings = new()
    {
        // sections
        ["tree"] = F(Fir) + P("M12 19v2.600"),
        ["ornaments"] = Ring(12, 14, 7) + P("M10.300 6.900V5h3.400v1.900M12 5V2.800M8.300 13a4 4 0 0 1 2.300-2.700"),
        ["lights"] = F("M12 21.300c2.900-2.500 4.700-5 4.700-7.700a4.700 4.700 0 0 0-9.400 0c0 2.700 1.800 5.200 4.700 7.700z") + P("M9.800 9.200V6h4.400v3.200M2.800 3.400C7 6.400 17 6.400 21.200 3.400"),
        ["garlands"] = P("M2.800 5c1.800 5 7 5 9.200 0 2.200 5 7.400 5 9.200 0") + Ring(4.800, 14.500, 1.900) + Ring(9.400, 17.300, 1.900) + Ring(14.600, 17.300, 1.900) + Ring(19.200, 14.500, 1.900),
        ["topper"] = F(Star(12, 12.4, 5, 9.6, 4.2)),
        ["base"] = F(GiftShape) + P(GiftRibbon),
        ["scene"] = F("M4.500 20V9.500a7.500 7 0 0 1 15 0V20z") + P("M12 2.700V20M4.500 11.500h15M3 20h18"),

        // actions
        ["eye"] = P(Eye) + Ring(12, 12, 2.8), ["eye-off"] = P(Eye + "M4.500 4l15 16"),
        ["duplicate"] = F("M9 9h11v11H9z") + P("M5.500 15H4V4h11v1.500"),
        ["trash"] = P("M4.500 6.500h15M9 6.500V4h6v2.500M6.200 6.500l.9 13.700h9.800l.9-13.700M10.200 10.500v6M13.800 10.500v6"),
        ["up"] = P("M12 19V5M6 11l6-6 6 6"), ["down"] = P("M12 5v14M6 13l6 6 6-6"), ["left"] = P("M19 12H5M11 6l-6 6 6 6"), ["right"] = P("M5 12h14M13 6l6 6-6 6"),
        ["plus"] = P("M12 5v14M5 12h14"), ["close"] = P("M6 6l12 12M18 6 6 18"), ["check"] = P("M4.500 12.500l5 5L19.500 7"),
        ["chevron-down"] = P("M6.500 9.500 12 15l5.500-5.500"), ["collapse"] = P("M13 6l-6 6 6 6M19 6l-6 6 6 6"), ["expand"] = P("M11 6l6 6-6 6M5 6l6 6-6 6"),
        ["dice"] = F("M7 4h10a3 3 0 0 1 3 3v10a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3V7a3 3 0 0 1 3-3z") + Dot(8.6, 8.6, 1.4) + Dot(15.4, 8.6, 1.4) + Dot(12, 12, 1.4) + Dot(8.6, 15.4, 1.4) + Dot(15.4, 15.4, 1.4),
        ["undo"] = P("M8.500 4.500 4 9l4.500 4.500M4 9h10.200a5.300 5.300 0 0 1 0 10.600H9"), ["redo"] = P("M15.500 4.500 20 9l-4.500 4.500M20 9H9.800a5.300 5.300 0 0 0 0 10.600H15"),
        ["open"] = F("M3.500 19V5.300h5.800l2.200 2.800h9V19z"), ["save"] = F("M4 4h12.300L20 7.700V20H4z") + P("M8 4v4.600h7V4M7.500 20v-6.500h9V20"),
        ["copy"] = P(Clip + "M12 17.200v-7M9.200 12.700 12 10l2.800 2.700"), ["paste"] = P(Clip + "M12 10v7M9.200 14.500l2.800 2.700 2.800-2.700"),
        ["model"] = F("M12 3l8 4.5v9L12 21l-8-4.5v-9z") + P("M4 7.5l8 4.5 8-4.5M12 12v9"),
        ["photo"] = F("M3.500 7.600h4L9 5h6l1.500 2.600h4V19h-17z") + Ring(12, 13, 3.4),
        ["moon"] = F("M20 14.300A8.300 8.300 0 1 1 9.700 4 6.700 6.700 0 0 0 20 14.300z"),
        ["help"] = Ring(12, 12, 8.8) + P("M9.500 9.600a2.600 2.600 0 1 1 3.800 2.300c-.9.450-1.300 1-1.300 1.900") + Dot(12, 16.7, 1.1),
        ["language"] = Ring(12, 12, 8.8) + P("M3.200 12h17.600M12 3.200c-5 5.200-5 12.400 0 17.600M12 3.200c5 5.200 5 12.400 0 17.600"),
        ["surprise"] = F(Star(10, 13, 4, 8.5, 2.6)) + P("M18.500 3v5M16 5.500h5"),
        ["presets"] = F("M4 4h6.500v6.500H4zM13.500 4H20v6.500h-6.500zM4 13.500h6.500V20H4zM13.500 13.500H20V20h-6.500z"),
        ["reset"] = P("M4.300 4.500v5h5M4.800 9.500a7.900 7.900 0 1 1-.6 4"),
        ["hang"] = F("M9 13V4.700a1.700 1.700 0 0 1 3.400 0V10a1.650 1.650 0 0 1 3.300.200v.8a1.600 1.600 0 0 1 3.200.200v4a6.200 6.200 0 0 1-6.200 6.200c-2.600 0-4.100-1.100-5.300-3.200l-2.900-4.600c-1-1.800 1.200-3 2.500-1.600z"),
        ["quality"] = P("M4 7.500h9M18.500 7.500H20M4 16.500h1.500M11 16.500h9") + Ring(15.800, 7.500, 2.600) + Ring(8.200, 16.500, 2.600),
        ["fullscreen"] = P("M4 9V4h5M15 4h5v5M20 15v5h-5M9 20H4v-5"), ["turntable"] = P("M19.800 12.500a7.800 7.800 0 1 1-2.300-6M20 3v4.500h-4.500"),
        ["palette"] = Ring(9, 9.2, 5) + Ring(15, 9.2, 5) + Ring(12, 14.8, 5), ["folder-out"] = P("M10 5H4.500v14.500H19V14M14 4.500h5.500V10M19.500 4.500 11 13"),

        // trees
        ["TreeStyle.Fir"] = F(Fir) + P("M12 19v2.600"),
        ["TreeStyle.Spruce"] = F("M12 2.500c-.5 3-1.800 5-3.800 6.400l1.500.2c-.6 2-2.100 3.700-4 5l1.800.3C7 16.600 5.500 18.200 3.800 19.500c5 .6 11.400.6 16.400 0-1.700-1.300-3.200-2.900-3.700-5.100l1.800-.3c-1.900-1.300-3.400-3-4-5l1.500-.2C13.800 7.500 12.500 5.500 12 2.500z") + P("M12 19.800v2"),
        ["TreeStyle.Pine"] = P("M12 3v18.500M12 8 8.500 4.500M12 8l3.500-3.500M12 12.500 6.800 7.700M12 12.500l5.200-4.800M12 17l-7.200-5M12 17l7.200-5M12 20.500l-7-3.500M12 20.500l7-3.500"),
        ["TreeStyle.Tinsel"] = P("M12 2.800v18.700M10 6h4M8.500 9h7M7.200 12h9.600M5.800 15h12.400M4.500 18h15M9 4.500l.8 3M15 4.500l-.8 3M7 10.500l.8 3M17 10.500l-.8 3M5 16.500l.8 3M19 16.500l-.8 3"),
        ["TreeStyle.Paper"] = F("M12 2.500 8 9h8zM9.200 9 6 14.500h12L14.800 9M7.300 14.500 4 20.500h16l-3.300-6"),
        ["TreeStyle.Planks"] = "<g stroke-width=\"2.4\">" + P("M10.800 4h2.400M9.200 7.700h5.600M7.600 11.400h8.800M6 15.100h12M4.400 18.800h15.200") + "</g>" + P("M12 2v20"),

        // ornaments
        ["OrnamentType.Ball"] = Ring(12, 14, 7) + P("M10.300 6.900V5h3.400v1.900M12 5V2.800M8.300 13a4 4 0 0 1 2.300-2.700"),
        ["OrnamentType.Teardrop"] = F("M12 21.500c-1-3-5.500-6.200-5.500-10a5.500 5.500 0 0 1 11 0c0 3.800-4.500 7-5.500 10z") + P("M10.500 6V4.200h3V6M12 4.200V2.400"),
        ["OrnamentType.Icicle"] = F("M9 5.500h6l-.6 4.500.3 1.500L12 22 9.300 11.500l.3-1.500z") + P("M12 5.500v-3M9.600 10h4.800"),
        ["OrnamentType.Star"] = F(Star(12, 13.4, 5, 8.6, 3.8)) + P("M12 4.800V2.400"),
        ["OrnamentType.Heart"] = F("M12 21C5.500 16.200 4 13 4 10.500 4 5.800 10 5 12 9.200 14 5 20 5.800 20 10.500c0 2.500-1.500 5.700-8 10.500z") + P("M12 9.200V3"),
        ["OrnamentType.Snowflake"] = P(Flake(12, 12, 9.4)),
        ["OrnamentType.Bell"] = F("M5 18c1.700-1.800 1.900-3.600 2-7 .1-3.600 2-5.800 5-5.800s4.900 2.200 5 5.800c.1 3.400.3 5.200 2 7z") + P("M12 5.200V2.800M10 18.300a2 2 0 0 0 4 0"),
        ["OrnamentType.CandyCane"] = P("M7 9.500V8a4.500 4.500 0 0 1 9 0v13.500h-3.200V8.200a1.300 1.300 0 0 0-2.600 0v1.300zM12.800 12.500l3.200-2.200M12.800 17l3.200-2.200M7.800 5.600l2.900 1.300M12.200 3.600l-.4 3"),
        ["OrnamentType.Pinecone"] = F("M12 21.500c-4-2-6-5.500-5.700-9C6.600 8.500 9 6 12 5.500c3 .5 5.400 3 5.700 7 .3 3.500-1.700 7-5.700 9z") + P("M12 5.500V2.800M6.800 10.500 12 14l5.200-3.500M6.500 14.500 12 18l5.500-3.500M9 7l3 2.500L15 7"),
        ["OrnamentType.Bow"] = F(BowShape) + P("M11 12.500 7.500 20.500M13 12.500l3.500 8"),
        ["OrnamentType.Gift"] = F("M5.500 10h13v10.500h-13z") + P("M12 10v10.500M5.500 15h13M12 10C8.500 10 7 8.200 7.700 6.900 8.500 5.500 11.500 6.500 12 10c.5-3.500 3.500-4.500 4.300-3.100.7 1.300-.8 3.100-4.300 3.100M12 6.500V2.800"),
        ["OrnamentType.Gingerbread"] = F("M12 3a3.400 3.400 0 0 1 2.600 5.600c.4.500 1 .8 1.700.8h2a1.900 1.900 0 0 1 0 3.800h-2.500c0 1.700.6 3 1.700 4.800a2 2 0 0 1-3.500 2L12 17l-2 3a2 2 0 0 1-3.500-2c1.100-1.800 1.700-3.100 1.700-4.800H5.700a1.900 1.900 0 0 1 0-3.800h2c.7 0 1.300-.3 1.700-.8A3.400 3.400 0 0 1 12 3z") + Dot(12, 11.200, 0.9) + Dot(12, 14.200, 0.9),

        // bulbs
        ["BulbType.Mini"] = F("M12 20.500 9.500 14v-4h5v4z") + P("M10 10V6.500h4V10M12 6.500V3"),
        ["BulbType.Globe"] = Ring(12, 14.500, 6.300) + P("M10 8.500V5h4v3.500M12 5V2.700"),
        ["BulbType.Cone"] = F("M12 21.800c3-3 4.900-6 4.900-8.700a4.900 4.900 0 0 0-9.800 0c0 2.700 1.900 5.700 4.900 8.700z") + P("M9.800 8.600V4.800h4.400v3.800M12 4.800V2.500"),
        ["BulbType.Candle"] = F("M9.500 11.500h5V20h-5z") + P("M7 20.200h10M12 11.500V10") + S("M12 2.500c1.800 2.300 2.300 3.400 2.300 4.600a2.300 2.300 0 0 1-4.600 0c0-1.200.5-2.300 2.300-4.600z"),
        ["BulbType.Star"] = F(Star(12, 12.8, 5, 8.6, 3.8)) + P("M12 1.500v2.700M3 9.500 5 11M21 9.500 19 11"),
        ["BulbType.Snowflake"] = P(Flake(12, 12, 8.8)) + Dot(12, 12, 2.4),

        // garlands
        ["GarlandType.Tinsel"] = P("M2.500 8c4 8 15 8 19 0") + P("M4 7 2.600 11.500M6.500 9l-1.300 5.500M9.500 10.500 9 17M12.500 11l.5 6.500M15.500 10l1.200 6M18.200 8.500l2 4.500M8 13.500l3.500-1M14 14.500l3-3"),
        ["GarlandType.Beads"] = Ring(4, 8, 2) + Ring(7.500, 12, 2) + Ring(12, 13.800, 2) + Ring(16.500, 12, 2) + Ring(20, 8, 2),
        ["GarlandType.Ribbon"] = F("M2.500 8.500c4-4 7-2 9.500.5s5.500 4.500 9.500.5v5.500c-4 4-7 2-9.500-.5S6.500 10 2.500 14z"),
        ["GarlandType.Popcorn"] = Ring(5, 9.500, 2.600) + Ring(12, 14, 2.600) + Ring(19, 9.500, 2.600) + Dot(8.700, 12.500, 1.4) + Dot(15.300, 12.500, 1.4) + P("M3.300 7.600a1.700 1.700 0 0 1 2.700-.5M10.300 12.100a1.700 1.700 0 0 1 2.700-.5M17.300 7.600a1.700 1.700 0 0 1 2.700-.5"),
        ["GarlandType.PaperChain"] = P("M3 10.500a3.300 2.600 0 1 0 6.600 0 3.300 2.600 0 1 0-6.600 0M8.700 13.500a3.300 2.600 0 1 0 6.600 0 3.300 2.600 0 1 0-6.600 0M14.400 10.500a3.300 2.600 0 1 0 6.600 0 3.300 2.600 0 1 0-6.600 0"),
        ["GarlandType.Stars"] = P("M2.500 6.500c4 7 15 7 19 0") + F(Star(5, 11, 5, 3, 1.3)) + F(Star(12, 14.300, 5, 3.400, 1.500)) + F(Star(19, 11, 5, 3, 1.3)),

        // toppers
        ["TopperType.None"] = Ring(12, 12, 8) + P("M6.400 17.600 17.600 6.400"),
        ["TopperType.Star"] = F(Star(12, 11, 5, 8.6, 3.7)) + P("M12 16.500v5"),
        ["TopperType.MoravianStar"] = F(Star(12, 12, 8, 9.6, 3.6)) + P("M12 12 9.700 6.500M12 12l5.500-2.300M12 12l2.300 5.500M12 12l-5.500 2.300"),
        ["TopperType.Snowflake"] = P(Flake(12, 10.800, 8.400) + "M12 19v3"),
        ["TopperType.Angel"] = F("M12 9.500 7 21h10z") + Ring(12, 7, 2.200) + P("M10.500 13C6.500 14 3.500 12 3 7.500c3.500 0 6 1.500 7.800 4M13.500 13c4 1 7-1 7.500-5.500-3.500 0-6 1.500-7.800 4M9.800 3.200c1.200-.9 3.200-.9 4.400 0"),
        ["TopperType.Bow"] = F(BowShape) + P("M11 12.500 7.500 20.500M13 12.500l3.500 8"),
        ["TopperType.Spire"] = F("M12 1.800 10.700 8.500h2.600z") + Ring(12, 11.500, 3) + Ring(12, 17, 2.300) + P("M10.500 19.200 10 22h4l-.5-2.800"),
    };
}
