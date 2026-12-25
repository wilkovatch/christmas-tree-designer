using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>
/// Makes a surprising design that still looks chosen: a mood decides which colours, materials and places can meet, chance
/// picks among them.
/// </summary>
public static class RandomDesign
{
    /// <summary>Things that go together. "Trees" are types with their main and tip colour.</summary>
    private sealed record Mood(string Name, string[] Palettes, string[] Lights, (TreeStyle Style, string Color, string Tip)[] Trees, OrnamentType[] Accents, Finish[] Finishes,
        GarlandType[] Garlands, TopperType[] Toppers, SettingType[] Places, string[] Walls, string Metal, float Snow = 0);

    private static readonly Mood[] Moods =
    [
        new("Cosy", ["Classic red & gold", "Forest", "Copper & rose"], ["Warm white"], [(TreeStyle.Fir, "1f4a2c", "4b7d3c"), (TreeStyle.Pine, "3a5f2a", "7d9c45")],
            [OrnamentType.Bow, OrnamentType.Bell, OrnamentType.Pinecone, OrnamentType.Teardrop], [Finish.Glossy, Finish.Satin], [GarlandType.Beads, GarlandType.Ribbon, GarlandType.Tinsel],
            [TopperType.Star, TopperType.Angel, TopperType.Bow], [SettingType.Room], ["52685a", "7a5344", "6b3a34", "5a6470"], "d9a93f"),
        new("Frosty", ["Ice blue & silver", "Midnight", "Cool white"], ["Cool white", "Warm white"], [(TreeStyle.Spruce, "3b6468", "8fb5b8"), (TreeStyle.Spruce, "1d3a4a", "46738a"), (TreeStyle.Fir, "9fb3ae", "e3ece9")],
            [OrnamentType.Icicle, OrnamentType.Snowflake, OrnamentType.Star, OrnamentType.Teardrop], [Finish.Glossy, Finish.Glass, Finish.Glitter], [GarlandType.Beads, GarlandType.Stars],
            [TopperType.Snowflake, TopperType.MoravianStar, TopperType.Spire], [SettingType.Room, SettingType.Forest], ["33425f", "6f8294", "8c9aa6"], "cfd6df", 0.5f),
        new("Natural", ["Nordic", "Forest", "Red & white"], ["Warm white", "Ember"], [(TreeStyle.Fir, "2c5638", "5f8a4d"), (TreeStyle.Pine, "3a5f2a", "7d9c45"), (TreeStyle.Planks, "b98a5a", "d9b184")],
            [OrnamentType.Pinecone, OrnamentType.Star, OrnamentType.Heart, OrnamentType.Gingerbread], [Finish.Matte, Finish.Satin], [GarlandType.Popcorn, GarlandType.Beads, GarlandType.PaperChain],
            [TopperType.Star, TopperType.Bow], [SettingType.Room, SettingType.Forest], ["b9b2a3", "8a7a68", "4a5a62"], "c9a775", 0.3f),
        new("Sweet", ["Candy", "Pastel", "Candy"], ["Warm white"], [(TreeStyle.Fir, "e88fb2", "ffcfe0"), (TreeStyle.Fir, "8fc7b8", "d6f0e6"), (TreeStyle.Fir, "e9e2da", "ffffff"), (TreeStyle.Paper, "f2a7bd", "fbd9e2")],
            [OrnamentType.CandyCane, OrnamentType.Heart, OrnamentType.Gingerbread, OrnamentType.Bow], [Finish.Glossy, Finish.Satin, Finish.Glitter], [GarlandType.PaperChain, GarlandType.Popcorn, GarlandType.Ribbon],
            [TopperType.Bow, TopperType.Star], [SettingType.Room, SettingType.Studio], ["e6b3c2", "a9cfcf", "cbb8dc"], "f7c873", 0.3f),
        new("Precious", ["Jewel", "Gold & cream", "Berry", "Midnight"], ["Warm white"], [(TreeStyle.Fir, "143d2c", "2f6b48"), (TreeStyle.Spruce, "23413c", "4f7a70"), (TreeStyle.Fir, "1b1f24", "3a424b")],
            [OrnamentType.Teardrop, OrnamentType.Bell, OrnamentType.Bow, OrnamentType.Snowflake], [Finish.Glossy, Finish.Satin, Finish.Glass], [GarlandType.Beads, GarlandType.Ribbon],
            [TopperType.Spire, TopperType.Star, TopperType.Angel], [SettingType.Room], ["27474a", "4a2f4e", "8a7a68", "35384a"], "e2b84f"),
        new("Party", ["Rainbow", "Candy", "Jewel"], ["Party lights"], [(TreeStyle.Fir, "1f5a34", "4f9a48"), (TreeStyle.Tinsel, "c9ced6", "ffffff"), (TreeStyle.Tinsel, "e0b04a", "ffe3a0"), (TreeStyle.Paper, "2b72d6", "8ab6f2")],
            [OrnamentType.Star, OrnamentType.CandyCane, OrnamentType.Gift, OrnamentType.Heart], [Finish.Glossy, Finish.Glitter], [GarlandType.Tinsel, GarlandType.Stars, GarlandType.PaperChain],
            [TopperType.MoravianStar, TopperType.Star], [SettingType.Room, SettingType.Studio], ["4a4478", "2f5a6e", "d9764a"], "f7d22e"),
    ];

    private static readonly string[] Second = ["evening", "wish", "morning", "surprise", "carol", "glow", "dream", "tale"];

    /// <summary>All the names a design can get, in English. They are translated whole: the parts do not fit together in every language.</summary>
    public static IEnumerable<string> Names => Moods.SelectMany(mood => Second.Select(second => NameOf(mood, second)));
    private static string NameOf(Mood mood, string second) => $"{mood.Name} {second}";

    public static TreeDesign Make(int seed)
    {
        var rng = new Rng(seed, 77);
        var mood = rng.Chance(0.15f) ? Moods[0] : rng.Pick(Moods); // cosy a little more often
        var colors = Palettes.Get(rng.Pick(mood.Palettes));
        var metal = new Color(mood.Metal);
        var tree = rng.Pick(mood.Trees);
        var design = new TreeDesign { Name = T(NameOf(mood, rng.Pick(Second)), "surprise") };

        float height = Step(rng.Range(1.7f, 2.7f), 0.05f), size = Mathf.Pow(height / 2.2f, 0.6f);
        design.Tree = new TreeOptions
        {
            Style = tree.Style, Color = new(tree.Color), TipColor = new(tree.Tip), Height = height, Width = Step(height * rng.Range(0.55f, 0.72f), 0.05f), Fullness = Step(rng.Range(-0.15f, 0.4f), 0.05f),
            Layers = 11 + rng.Index(8), Density = Step(rng.Range(0.8f, 1.2f), 0.05f), Droop = rng.Index(16) - 2, Irregularity = Step(rng.Range(0.1f, 0.5f), 0.05f), Seed = 1 + rng.Index(999),
            Snow = mood.Snow > 0 && TreeShape.HasNeedles(tree.Style) && rng.Chance(0.6f) ? Step(rng.Range(0.1f, mood.Snow), 0.05f) : 0, Sparkle = rng.Chance(0.4f) ? Step(rng.Range(0.2f, 0.6f), 0.05f) : 0,
            TrunkColor = tree.Style == TreeStyle.Tinsel ? new("a8adb5") : new("5a4030"),
        };

        // balls: the main colours large, the metal or a light colour smaller, sometimes a few special ones with a pattern
        var light = colors.OrderByDescending(c => c.Luminance).First();
        var main = colors.Where(c => c != light).DefaultIfEmpty(light).ToList();
        var finish = rng.Pick(mood.Finishes);
        design.Ornaments.Add(new() { Count = 40 + rng.Index(30), Size = Step(rng.Range(8, 10) * size, 0.5f), Colors = main, Finish = finish, Seed = 1 + rng.Index(999) });
        design.Ornaments.Add(new() { Count = 26 + rng.Index(20), Size = Step(rng.Range(5.5f, 7.5f) * size, 0.5f), Colors = [rng.Chance(0.6f) ? metal : light], Finish = finish == Finish.Matte ? Finish.Matte : Finish.Satin, Seed = 1 + rng.Index(999) });
        if (rng.Chance(0.6f))
            design.Ornaments.Add(new()
            {
                Count = 12 + rng.Index(12), Size = Step(rng.Range(8.5f, 11) * size, 0.5f), Colors = [rng.Pick(main)], Finish = finish == Finish.Glass ? Finish.Satin : finish,
                Pattern = rng.Pick([Pattern.Stripes, Pattern.Bands, Pattern.Dots, Pattern.Swirl, Pattern.Diamonds, Pattern.Snow]), PatternColor = light, Seed = 1 + rng.Index(999),
            });
        // one or two kinds of other things
        var accents = mood.Accents.OrderBy(_ => rng.Value).Take(rng.Chance(0.6f) ? 2 : 1);
        foreach (var type in accents)
            design.Ornaments.Add(new()
            {
                Type = type, Count = 12 + rng.Index(20), Size = Step((type is OrnamentType.Icicle or OrnamentType.CandyCane or OrnamentType.Gingerbread or OrnamentType.Bow ? 12.5f : 9) * size, 0.5f), Depth = 0,
                Colors = ColorsFor(type, main, light, metal, rng), Finish = type is OrnamentType.Pinecone or OrnamentType.Gingerbread ? Finish.Matte : type is OrnamentType.Icicle ? Finish.Glass : finish,
                Placement = rng.Chance(0.5f) ? Placement.Even : Placement.Random, Hanger = type is OrnamentType.Bow or OrnamentType.CandyCane ? 0 : 3, PatternColor = new("fff8ec"), Seed = 1 + rng.Index(999),
            });

        bool party = mood.Name == "Party", large = rng.Chance(party ? 0.4f : 0.15f);
        var bulbs = Palettes.Get(rng.Pick(mood.Lights));
        if (mood.Name == "Natural" && rng.Chance(0.4f))
            design.Lights.Add(new() { Bulb = BulbType.Candle, Count = 32, Size = 3.2f, Colors = [new("ffae52")], Effect = LightEffect.Candlelight, Path = LightPath.Scattered, Brightness = 1.3f, Depth = 0, To = 0.93f });
        else
            design.Lights.Add(new()
            {
                Bulb = large ? rng.Pick([BulbType.Globe, BulbType.Cone]) : BulbType.Mini, Count = large ? 70 + rng.Index(40) : 260 + rng.Index(160), Size = large ? 2.8f : 1.4f, Colors = bulbs,
                Effect = party ? rng.Pick([LightEffect.Blink, LightEffect.Chase, LightEffect.Wave, LightEffect.Twinkle]) : rng.Pick([LightEffect.Steady, LightEffect.Steady, LightEffect.Twinkle, LightEffect.Fade]),
                Speed = party ? 0.8f : 0.5f, Turns = large ? 7 : 11, WireColor = design.Tree.Color.Darkened(0.35f), Seed = 1 + rng.Index(999),
            });

        if (rng.Chance(0.75f))
        {
            var type = rng.Pick(mood.Garlands);
            design.Garlands.Add(new()
            {
                Type = type, Colors = type is GarlandType.PaperChain ? colors : type is GarlandType.Popcorn ? [new("fff3d6")] : [rng.Chance(0.6f) ? metal : light], Shine = finish == Finish.Matte ? 0.2f : 0.8f,
                Thickness = type switch { GarlandType.Beads => 1.6f, GarlandType.Popcorn => 2.8f, GarlandType.Ribbon => 7, GarlandType.PaperChain => 4, _ => 4.5f }, Path = rng.Chance(0.3f) ? GarlandPath.Swags : GarlandPath.Spiral,
                Turns = 4 + rng.Index(3), Sag = Step(rng.Range(0.3f, 0.6f), 0.05f), Phase = 5 * rng.Index(72), Reverse = rng.Chance(0.5f),
            });
        }

        var topper = rng.Pick(mood.Toppers);
        design.Topper = new() { Type = topper, Size = Mathf.Round(rng.Range(24, 32) * size), Color = topper == TopperType.Bow ? main[0] : topper == TopperType.Angel ? new("f6ead2") : metal, SecondColor = light, Finish = finish, Glow = topper == TopperType.Bow ? 0.1f : 0.6f };

        var place = rng.Pick(mood.Places);
        bool outdoors = place == SettingType.Forest;
        var wall = new Color(rng.Pick(mood.Walls));
        design.Base = new()
        {
            Stand = outdoors ? StandType.None : rng.Pick([StandType.Metal, StandType.Pot, StandType.Basket, StandType.Crate]), StandColor = finish == Finish.Matte ? new("a9825a") : metal.Darkened(0.25f),
            Skirt = !outdoors && rng.Chance(0.6f), SkirtColor = main[0], SkirtTrim = light, Gifts = outdoors ? 0 : 5 + rng.Index(12), GiftColors = colors.Take(4).ToList(), RibbonColors = [metal, light],
            Train = !outdoors && rng.Chance(party ? 0.6f : 0.15f), TrainColor = main[0], Seed = 1 + rng.Index(999),
        };
        design.Scene = new() { Setting = place, Light = Step(place == SettingType.Studio ? rng.Range(0.5f, 0.75f) : rng.Range(0.25f, 0.45f), 0.02f), BackdropColor = wall, Fireplace = rng.Chance(0.6f), Snowfall = place == SettingType.Studio ? 0 : Step(rng.Range(0.2f, 0.7f), 0.05f), Bloom = 0.8f };
        design.Sanitize();
        return design;
    }

    private static List<Color> ColorsFor(OrnamentType type, List<Color> main, Color light, Color metal, Rng rng) => type switch
    {
        OrnamentType.Pinecone => [new("6b4328"), new("82552f")],
        OrnamentType.Gingerbread => [new("a9652f"), new("b9753a")],
        OrnamentType.CandyCane => [new("d0202f")],
        OrnamentType.Icicle or OrnamentType.Snowflake => [light, new("eef4fb")],
        OrnamentType.Bell => [metal],
        _ => [rng.Pick(main)],
    };

    private static float Step(float value, float step) => MathF.Round(MathF.Round(value / step) * step, 3);
}
