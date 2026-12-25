using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace ChristmasTree;

/// <summary>
/// All the texts that need a translation, for the tests and for translators (--texts). They come from the options, the
/// values of their enums, the named lists, and the T("...") and F("...") in the source code, which only the project has:
/// the exported program knows only the others.
/// </summary>
public static partial class TextList
{
    /// <summary>A text and one of the places where it is used.</summary>
    public sealed record Entry(string Text, string Context, string Where);

    private static readonly Type[] Options = [typeof(TreeOptions), typeof(OrnamentLayer), typeof(LightString), typeof(Garland), typeof(TopperOptions), typeof(BaseOptions), typeof(SceneOptions), typeof(HangBrush), typeof(PhotoOptions), typeof(ModelOptions)];

    private static string SourceFolder => ProjectSettings.GlobalizePath("res://Scripts");

    /// <summary>Whether the source code is there: not in the exported program.</summary>
    public static bool HasSources => OS.HasFeature("editor") && Directory.Exists(SourceFolder);

    public static List<Entry> All()
    {
        var all = new List<Entry>();
        foreach (var section in Enum.GetValues<DesignPanel.Section>()) all.Add(new(section.ToString(), nameof(DesignPanel.Section), "tab at the left edge"));
        var enums = new List<Type>();
        foreach (var type in Options)
            foreach (var (property, option) in DesignRules.OptionsOf(type))
            {
                if (property.Name == nameof(OrnamentLayer.Enabled)) continue; // the eye of the card
                string context = DesignRules.ContextOf(type);
                if (option.Group != null) all.Add(new(option.Group, context, "heading of a group of options"));
                all.Add(new(option.Label, context, $"name of an option ({property.PropertyType.Name.Replace("Single", "number").Replace("Int32", "number").Replace("List`1", "colors")})"));
                if (option.Tip != "") all.Add(new(option.Tip, context, $"tooltip of \"{option.Label}\""));
                if (property.PropertyType.IsEnum && !enums.Contains(property.PropertyType)) enums.Add(property.PropertyType);
            }
        foreach (var type in enums)
            foreach (Enum value in Enum.GetValues(type)) all.Add(new(Skin.Words(value.ToString()), type.Name, "one of the values of an option"));
        foreach (var preset in Presets.All.Append(Presets.BareTree)) { all.Add(new(preset.Name, "preset", "name of a finished design")); all.Add(new(preset.About, "preset", $"about the design \"{preset.Name}\"")); }
        foreach (var palette in Palettes.All) all.Add(new(palette.Name, "palette", "name of a set of colors"));
        foreach (var name in RandomDesign.Names) all.Add(new(name, "surprise", "name of a random design"));
        if (!HasSources) return all.Distinct().ToList();
        foreach (var file in Directory.GetFiles(SourceFolder, "*.cs", SearchOption.AllDirectories).Order())
        {
            string code = File.ReadAllText(file);
            if (Path.GetFileName(file) is not "Texts.cs" and var name && (name.StartsWith("TextList") || !code.Contains("using static ChristmasTree.Texts;"))) continue;
            foreach (Match match in Call().Matches(code))
                all.Add(new(Regex.Unescape(match.Groups["text"].Value), match.Groups["context"].Success ? match.Groups["context"].Value : null, Path.GetFileNameWithoutExtension(file)));
        }
        return all.Distinct().ToList();
    }

    // T("text"), T("text", "context") or F("text", values)
    [GeneratedRegex("""(?<![\w.])(?:T\("(?<text>(?:[^"\\]|\\.)*)"(?:, "(?<context>\w+)")?|F\("(?<text>(?:[^"\\]|\\.)*)")""")]
    private static partial Regex Call();

    /// <summary>One line for each text: the text, its contexts and where it is.</summary>
    public static string Describe() => !HasSources ? throw new InvalidOperationException("--texts needs the source code: run it in the project") : string.Join("\n", All().GroupBy(e => e.Text).Select(g =>
        $"{g.Key}\t{string.Join(", ", g.Select(e => e.Context).Where(c => c != null).Distinct())}\t{string.Join("; ", g.Select(e => e.Where).Distinct())}"));
}
