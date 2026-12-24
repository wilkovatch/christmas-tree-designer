using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;

namespace ChristmasTree;

/// <summary>What the options mean together: which show, what they start with, what follows from changing one, how layers are called.</summary>
public static class DesignRules
{
    public static IEnumerable<(PropertyInfo Property, OptionAttribute Option)> OptionsOf(Type type)
    {
        foreach (var property in type.GetProperties())
            if (property.GetCustomAttribute<OptionAttribute>() is { } option) yield return (property, option);
    }

    /// <summary>Whether an option matters now. One that depends on a hidden option is hidden too.</summary>
    public static bool IsShown(object target, PropertyInfo property)
    {
        foreach (var condition in property.GetCustomAttributes<ShowIfAttribute>())
        {
            var other = target.GetType().GetProperty(condition.Property);
            object value = other.GetValue(target);
            if (condition.Values.Any(v => Equals(v, value)) == condition.Not || !IsShown(target, other)) return false;
        }
        return true;
    }

    /// <summary>The value an option is reset to. The colours of a tree depend on its type.</summary>
    public static object DefaultOf(object target, PropertyInfo property)
    {
        if (target is TreeOptions tree && property.Name == nameof(TreeOptions.Color)) return TreeStyles.DefaultColor(tree.Style);
        if (target is TreeOptions leaves && property.Name == nameof(TreeOptions.TipColor)) return TreeStyles.DefaultTipColor(leaves.Style);
        return property.GetValue(Activator.CreateInstance(target.GetType()));
    }

    /// <summary>Called after the user has changed an option, with its value before.</summary>
    public static void AfterEdit(object target, string property, object before)
    {
        if (target is TreeOptions tree && property == nameof(TreeOptions.Style))
        {
            var old = (TreeStyle)before;
            if (Same(tree.Color, TreeStyles.DefaultColor(old))) tree.Color = TreeStyles.DefaultColor(tree.Style);
            if (Same(tree.TipColor, TreeStyles.DefaultTipColor(old))) tree.TipColor = TreeStyles.DefaultTipColor(tree.Style);
        }
        // the lower and the upper end push each other
        if (property is not ("From" or "To")) return;
        PropertyInfo from = target.GetType().GetProperty("From"), to = target.GetType().GetProperty("To");
        float low = (float)from.GetValue(target), high = (float)to.GetValue(target);
        if (low > high) { if (property == "From") to.SetValue(target, low); else from.SetValue(target, high); }
    }

    public static bool Same(Color a, Color b) => a.ToHtml(false) == b.ToHtml(false);

    /// <summary>All the colours of a design, those of its decorations first.</summary>
    public static IEnumerable<Color> ColorsOf(TreeDesign design)
    {
        foreach (var layer in design.Ornaments) foreach (var c in layer.Colors) yield return c;
        foreach (var layer in design.Garlands) foreach (var c in layer.Colors) yield return c;
        foreach (var layer in design.Lights) foreach (var c in layer.Colors) yield return c;
        yield return design.Topper.Color; yield return design.Topper.SecondColor;
        foreach (var c in design.Base.GiftColors) yield return c;
        foreach (var c in design.Base.RibbonColors) yield return c;
        foreach (var o in design.Placed) yield return o.Color;
        yield return design.Tree.Color; yield return design.Tree.TipColor; yield return design.Base.SkirtColor;
    }

    /// <summary>What a layer is, in a few words, e.g. "40 glossy balls".</summary>
    public static string TitleOf(object layer) => layer switch
    {
        OrnamentLayer o => Counted(o.Count, $"{(o.Type == OrnamentType.CandyCane ? "" : PatternWord(o.Pattern))}{FinishWord(o.Finish)}{Skin.Words(o.Type.ToString()).ToLowerInvariant()}"),
        LightString l => Counted(l.Count, l.Bulb is BulbType.Mini or BulbType.Globe or BulbType.Cone ? $"{l.Bulb.ToString().ToLowerInvariant()} light" : l.Bulb == BulbType.Candle ? "candle" : $"{l.Bulb.ToString().ToLowerInvariant()} light"),
        Garland g => g.Type switch { GarlandType.Beads => "Bead garland", GarlandType.Popcorn => "Popcorn string", GarlandType.PaperChain => "Paper chain", GarlandType.Stars => "Star garland", GarlandType.Ribbon => "Ribbon", _ => "Tinsel garland" },
        _ => "",
    };

    /// <summary>The next most telling facts of a layer.</summary>
    public static string DetailOf(object layer) => layer switch
    {
        OrnamentLayer o => FormattableString.Invariant($"{o.Size:0.#} cm, {o.Placement.ToString().ToLowerInvariant()}"),
        LightString l => $"{l.Effect.ToString().ToLowerInvariant()}, {l.Path.ToString().ToLowerInvariant()}",
        Garland g => FormattableString.Invariant($"{g.Thickness:0.#} cm, {g.Path.ToString().ToLowerInvariant()}"),
        _ => "",
    };

    public static List<Color> ColorsOf(object layer) => (List<Color>)layer.GetType().GetProperty("Colors").GetValue(layer);
    public static Enum KindOf(object layer) => layer switch { OrnamentLayer o => o.Type, LightString l => l.Bulb, _ => ((Garland)layer).Type };

    private static string Counted(int count, string thing) => $"{count} {thing}{(count == 1 || thing.EndsWith("gingerbread") ? "" : "s")}";
    private static string FinishWord(Finish finish) => finish == Finish.Glitter ? "glittery " : finish.ToString().ToLowerInvariant() + " ";
    private static string PatternWord(Pattern pattern) => pattern switch
    {
        Pattern.Stripes => "striped ", Pattern.Bands => "banded ", Pattern.Dots => "dotted ", Pattern.Swirl => "swirled ", Pattern.Diamonds => "diamond ", Pattern.Snow => "snowy ", _ => "",
    };
}
