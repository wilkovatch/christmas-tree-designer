using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>What the options mean together: which show, what they start with, what follows from changing one, how layers are called.</summary>
public static class DesignRules
{
    public static IEnumerable<(PropertyInfo Property, OptionAttribute Option)> OptionsOf(Type type)
    {
        foreach (var property in type.GetProperties())
            if (property.GetCustomAttribute<OptionAttribute>() is { } option) yield return (property, option);
    }

    /// <summary>The context of the texts of a type's options. The brush has those of the ornaments it hangs.</summary>
    public static string ContextOf(Type type) => type == typeof(HangBrush) ? nameof(OrnamentLayer) : type.Name;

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

    /// <summary>The value an option is reset to. The colours of a tree depend on its type, the view of a picture on the one before.</summary>
    public static object DefaultOf(object target, PropertyInfo property)
    {
        if (target is TreeOptions tree && property.Name == nameof(TreeOptions.Color)) return TreeStyles.DefaultColor(tree.Style);
        if (target is TreeOptions leaves && property.Name == nameof(TreeOptions.TipColor)) return TreeStyles.DefaultTipColor(leaves.Style);
        if (target is PhotoOptions { Start: { } start }) return property.GetValue(start);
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

    /// <summary>What a layer is, e.g. "Balls × 40". Names and numbers side by side, not a sentence: those need another grammar in every language.</summary>
    public static string TitleOf(object layer) => layer switch
    {
        OrnamentLayer o => $"{NameOf(o.Type)} × {o.Count}",
        LightString l => $"{NameOf(l.Bulb)} × {l.Count}",
        Garland g => g.Type switch
        {
            GarlandType.Beads => T("Bead garland"), GarlandType.Popcorn => T("Popcorn string"), GarlandType.PaperChain => T("Paper chain"), GarlandType.Stars => T("Star garland"),
            GarlandType.Ribbon => T("Ribbon"), _ => T("Tinsel garland"),
        },
        _ => "",
    };

    private static string NameOf(OrnamentType type) => type switch
    {
        OrnamentType.Ball => T("Balls"), OrnamentType.Teardrop => T("Teardrops"), OrnamentType.Icicle => T("Icicles"), OrnamentType.Star => T("Stars", "ornaments"), OrnamentType.Heart => T("Hearts"),
        OrnamentType.Snowflake => T("Snowflakes"), OrnamentType.Bell => T("Bells"), OrnamentType.CandyCane => T("Candy canes"), OrnamentType.Pinecone => T("Pinecones"), OrnamentType.Bow => T("Bows"),
        OrnamentType.Gift => T("Gifts", "ornaments"), _ => T("Gingerbread men"),
    };

    private static string NameOf(BulbType type) => type switch
    {
        BulbType.Mini => T("Mini lights"), BulbType.Globe => T("Globe lights"), BulbType.Cone => T("Cone lights"), BulbType.Candle => T("Candles"), BulbType.Star => T("Star lights"), _ => T("Snowflake lights"),
    };

    /// <summary>The next most telling facts of a layer.</summary>
    public static string DetailOf(object layer) => layer switch
    {
        OrnamentLayer o => Listed(Centimetres(o.Size), T(o.Finish), o.Type == OrnamentType.CandyCane || o.Pattern == Pattern.Plain ? null : T(o.Pattern)),
        LightString l => Listed(T(l.Effect), T(l.Path)),
        Garland g => Listed(Centimetres(g.Thickness), T(g.Path)),
        _ => "",
    };

    public static List<Color> ColorsOf(object layer) => (List<Color>)layer.GetType().GetProperty("Colors").GetValue(layer);
    public static Enum KindOf(object layer) => layer switch { OrnamentLayer o => o.Type, LightString l => l.Bulb, _ => ((Garland)layer).Type };

    private static string Listed(params string[] facts) => string.Join(" · ", facts.Where(fact => fact != null));
    private static string Centimetres(float length) => length.ToString("0.#", Culture) + " cm";
}
