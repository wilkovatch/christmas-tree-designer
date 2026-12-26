using System;
using Section = ChristmasTree.DesignPanel.Section;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>One thing that a lesson explains: a sentence or two, the options it is about, and what to show with them.</summary>
public sealed record LessonStep(string Text, params string[] Options)
{
    /// <summary>Where to look: at the options, only at the number or the name of the first one, or at something else.</summary>
    public enum Places { Options, Number, Name, Sets, Add, LightsOut }

    public Places Place { get; init; }
    /// <summary>What "Show me" does with some options at the same time.</summary>
    public Act[] Acts { get; init; } = [];
    /// <summary>Seconds for each of the values.</summary>
    public double Each { get; init; } = 1.2;
}

/// <summary>Values that an option takes one after the other: numbers glide from one to the next, everything else changes at once.</summary>
public sealed record Act(string Option, params object[] Values);

/// <summary>
/// The lessons about the options, one for each section of the panel. They explain the user's own tree, so every step has to make
/// sense with any design. The names of the options stand above the text and are not repeated in it.
/// </summary>
public static class Lessons
{
    /// <summary>The steps of a section in the current language.</summary>
    public static LessonStep[] Of(Section section) => section switch
    {
        Section.Tree =>
        [
            new(T("What the tree is made of."), "Style") { Acts = [new("Style", TreeStyle.Fir, TreeStyle.Tinsel, TreeStyle.Paper, TreeStyle.Planks)], Each = 1.5 },
            new(T("Most options have a slider. Drag it and watch the tree."), "Height") { Acts = [new("Height", 1.2f, 3.2f)] },
            new(T("For an exact value, click the number and type another one."), "Height") { Place = LessonStep.Places.Number },
            new(T("Changed too much? Double-click the name of an option, and the usual value is back."), "Height") { Place = LessonStep.Places.Name },
            new(T("Together they make the outline: slender and flared at the bottom, or round and full."), "Width", "Fullness") { Acts = [new("Fullness", -1f, 1f)] },
            new(T("How many levels the tree has, and how dense it is."), "Layers", "Density") { Acts = [new("Density", 0.3f, 1.6f)] },
            new(T("The branches can point up or hang down."), "Droop") { Acts = [new("Droop", -25f, 35f)] },
            new(T("A little irregularity makes the tree look natural."), "Irregularity") { Acts = [new("Irregularity", 0f, 1f)] },
            new(T("Click a color to choose another one. The tip color is the second, usually lighter one."), "Color", "TipColor"),
            new(T("Snow lies on the branches. Sparkle is glitter that flashes as you turn the tree."), "Snow", "SnowColor", "Sparkle") { Acts = [new("Snow", 1f, 0f)] },
            new(T("Not quite right? The dice grow another tree with the same options."), "Seed") { Acts = [new("Seed", 11, 22, 33)] },
        ],
        Section.Ornaments =>
        [
            new(T("Ornaments hang in sets. Click a set to see its options below. The eye hides it.")) { Place = LessonStep.Places.Sets },
            new(T("Several sets look better than one: large balls, for example, and some small stars.")) { Place = LessonStep.Places.Add },
            new(T("Each set has one kind of ornament."), "Type") { Acts = [new("Type", OrnamentType.Ball, OrnamentType.Star, OrnamentType.Bell, OrnamentType.CandyCane)] },
            new(T("How many there are, how large, and how much they differ in size."), "Count", "Size", "SizeVariation") { Acts = [new("Count", 10, 150)] },
            new(F("Click a color to change it, or the plus sign to add one. “{0}” has colors that go together.", T("Palettes")), "Colors"),
            new(T("With several colors: in turn, at random, or from the bottom of the tree to the top."), "ColorOrder") { Acts = [new("ColorOrder", ColorOrder.Alternate, ColorOrder.Random, ColorOrder.BottomToTop)] },
            new(T("The surface can be shiny, matte, glittering or like glass. A pattern is painted on it in the second color."), "Finish", "Pattern", "PatternColor")
                { Acts = [new("Finish", Finish.Glossy, Finish.Matte, Finish.Glitter, Finish.Glass), new("Pattern", Pattern.Plain, Pattern.Stripes, Pattern.Dots, Pattern.Swirl)] },
            new(T("How they are spread over the tree: evenly, at random, in a spiral, in rows or in groups."), "Placement") { Acts = [new("Placement", Placement.Even, Placement.Random, Placement.Spiral, Placement.Rows, Placement.Clusters)] },
            new(T("Which part of the tree they hang in: 0% is the bottom, 100% the top."), "From", "To") { Acts = [new("From", 0f, 0.65f), new("To", 0.35f, 1f)], Each = 1.6 },
            new(T("With little depth they hang at the tips of the branches, with more of it deep inside the tree."), "Depth", "Hanger") { Acts = [new("Depth", 0f, 1f)] },
        ],
        Section.Lights =>
        [
            new(T("Lights look best in the dark. This button turns the room lights out, and on again.")) { Place = LessonStep.Places.LightsOut },
            new(T("The kind of bulbs on this string. As with the ornaments, there can be several strings."), "Bulb") { Acts = [new("Bulb", BulbType.Mini, BulbType.Globe, BulbType.Candle, BulbType.Star)] },
            new(T("How many bulbs there are, and how large they are."), "Count", "Size") { Acts = [new("Count", 40, 400)] },
            new(T("The bulbs really shine on the branches and into the room."), "Brightness") { Acts = [new("Brightness", 0f, 2.5f)] },
            new(T("They can twinkle, blink, fade or run around the tree, slowly or fast."), "Effect", "Speed") { Acts = [new("Effect", LightEffect.Twinkle, LightEffect.Chase, LightEffect.Wave)], Each = 2.5 },
            new(T("How the string goes: around the tree, up and down or in a zigzag. Scattered bulbs have no wire."), "Path") { Acts = [new("Path", LightPath.Spiral, LightPath.Vertical, LightPath.Zigzag, LightPath.Scattered)] },
            new(T("How many times it goes around the tree, or how many strands there are."), "Turns") { Acts = [new("Turns", 3f, 16f)] },
            new(T("As with the ornaments: which part of the tree, and how deep in the branches."), "From", "To", "Depth") { Acts = [new("From", 0f, 0.65f), new("To", 0.35f, 1f)], Each = 1.6 },
        ],
        Section.Garlands =>
        [
            new(T("What the garland is made of, and how thick it is."), "Type", "Thickness") { Acts = [new("Type", GarlandType.Tinsel, GarlandType.Beads, GarlandType.Ribbon, GarlandType.PaperChain)] },
            new(T("Wound around the tree, or in rows of swags."), "Path") { Acts = [new("Path", GarlandPath.Spiral, GarlandPath.Swags)], Each = 1.8 },
            new(T("How many times it goes around the tree, or how many rows of swags there are."), "Turns") { Acts = [new("Turns", 2f, 10f)] },
            // backwards, swags look the same
            new(T("Where it begins, and which way around it goes. Two spirals in different directions cross each other."), "Phase", "Reverse") { Acts = [new("Path", GarlandPath.Spiral), new("Reverse", true, false, true)] },
            new(T("Pulled tight, or hanging loosely between the branches."), "Sag") { Acts = [new("Sag", 0f, 1f)] },
        ],
        Section.Topper =>
        [
            new(T("What is at the very top of the tree."), "Type") { Acts = [new("Type", TopperType.Star, TopperType.Angel, TopperType.Bow, TopperType.Spire)] },
            new(T("How large it is, and its colors and surface."), "Size", "Color", "SecondColor", "Finish") { Acts = [new("Size", 10f, 50f)] },
            new(T("Light from inside. It shows best in a dark room."), "Glow") { Acts = [new("Glow", 0f, 2f)] },
        ],
        Section.Base =>
        [
            // the gifts and the cloth hide it
            new(T("What the tree stands in."), "Stand", "StandColor") { Acts = [new("Stand", StandType.Metal, StandType.Pot, StandType.Basket, StandType.Crate), new("Gifts", 0, 0, 0), new("Skirt", false)], Each = 1.5 },
            new(T("A round cloth on the floor under the tree."), "Skirt", "SkirtColor", "SkirtTrim") { Acts = [new("Skirt", false, true)] },
            new(T("How many gifts lie under the tree, and how large they are."), "Gifts", "GiftSize") { Acts = [new("Gifts", 0, 30)] },
            new(T("The gifts are wrapped in these colors."), "GiftColors", "RibbonColors"),
            new(T("A toy train that goes around the tree."), "Train", "TrainColor", "TrainSpeed") { Acts = [new("Train", true)], Each = 5 },
        ],
        _ =>
        [
            new(T("Where the tree stands: in a living room, in a winter forest or in a photo studio."), "Setting") { Acts = [new("Setting", SettingType.Room, SettingType.Forest, SettingType.Studio)], Each = 2 },
            new(T("How bright it is there. Turn it down to see the tree's own lights."), "Light") { Acts = [new("Light", 0f, 1f)] },
            new(T("Falling snow. In the living room it falls outside the window."), "Snowfall") { Acts = [new("Snowfall", 0f, 1f)], Each = 1.6 },
            new(T("The glow is the halo around the lights. Exposure makes the whole picture lighter or darker."), "Bloom", "Exposure") { Acts = [new("Bloom", 0f, 2f)] },
            new(T("Blur leaves only the tree sharp."), "Blur") { Acts = [new("Blur", 1f, 0f)], Each = 1.6 },
            new(T("The turntable moves the view around the tree by itself."), "Turntable") { Acts = [new("Turntable", 30f)], Each = 2 },
        ],
    };
}
