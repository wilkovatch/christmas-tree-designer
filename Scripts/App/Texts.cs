using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Godot;

namespace ChristmasTree;

/// <summary>A language of the interface: its code (also the name of its file), its own name for itself, its culture (numbers, dates) and the fonts for what the Latin ones lack.</summary>
public sealed record Language(string Code, string Name, string Culture, params string[] Fonts);

/// <summary>
/// The texts of the interface in the language of the user. The code holds them in English; Languages/*.json holds the
/// others, by their English text: { "Save": "Speichern" }. Where one English word needs different ones, the key also names
/// the context: { "Star|TopperType": "..." } goes before { "Star": "..." }. What is missing shows in English.
/// </summary>
public static class Texts
{
    public static readonly Language[] Languages =
    [
        new("de", "Deutsch", "de-DE"),
        new("en", "English", "en-US"),
        new("es", "Español", "es-ES"),
        new("fr", "Français", "fr-FR"),
        new("it", "Italiano", "it-IT"),
        new("nl", "Nederlands", "nl-NL"),
        new("pl", "Polski", "pl-PL"),
        new("pt", "Português (Brasil)", "pt-BR"),
        new("ja", "日本語", "ja-JP", "Yu Gothic UI", "Meiryo UI", "Meiryo", "Hiragino Sans", "Noto Sans CJK JP", "Noto Sans JP", "MS UI Gothic"),
        new("zh", "简体中文", "zh-CN", "Microsoft YaHei UI", "Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", "Noto Sans SC", "SimSun"),
    ];

    private static readonly Dictionary<string, Dictionary<string, string>> Tables = new();
    private static Dictionary<string, string> _table = new();
    private static bool _pretends;

    public static Language Current { get; private set; } = Find("en");
    /// <summary>How the current language writes numbers and dates.</summary>
    public static CultureInfo Culture { get; private set; } = CultureInfo.InvariantCulture;

    /// <summary>The language of a code or a locale such as "pt_BR", or null when there is none.</summary>
    public static Language Find(string locale) => Languages.FirstOrDefault(l => l.Code == (locale ?? "").ToLowerInvariant().Split('_', '-', '.')[0]);

    /// <summary>Everything made from now on speaks this language. What is already on the screen has to be made again (see <see cref="Main.Speak"/>).</summary>
    public static void Use(Language language)
    {
        Current = language;
        _pretends = false;
        _table = TableOf(language);
        // English keeps the plain way to write numbers and dates
        Culture = language.Code == "en" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(language.Culture);
        TranslationServer.SetLocale(language.Culture.Replace('-', '_'));
        Skin.UseFonts(language);
    }

    /// <summary>For the tests: puts every text in «», which shows the ones that were forgotten.</summary>
    public static void Pretend() { Use(Find("en")); _pretends = true; }

    /// <summary>A text in the current language. The context tells apart uses of the same English word.</summary>
    public static string T(string english, string context = null)
    {
        if (_pretends) return $"«{english}»";
        return context != null && _table.TryGetValue(english + "|" + context, out var special) ? special : _table.GetValueOrDefault(english, english);
    }

    /// <summary>A text with values in it, for {0}, {1}...</summary>
    public static string F(string english, params object[] values)
    {
        try { return string.Format(Culture, T(english), values); }
        catch (FormatException) { return string.Format(Culture, english, values); }
    }

    /// <summary>The name of a value of an enum.</summary>
    public static string T(Enum value) => T(Skin.Words(value.ToString()), value.GetType().Name);

    /// <summary>What a text can be in any of the languages.</summary>
    public static IEnumerable<string> InEvery(string english, string context) =>
        Languages.Select(TableOf).Select(table => table.GetValueOrDefault(english + "|" + context) ?? table.GetValueOrDefault(english, english));

    /// <summary>Keys as they are written on the keyboards of the language: "Ctrl+S" is "Strg+S" in German.</summary>
    public static string Keys(string keys) => string.Join("+", keys.Split('+').Select(key => key switch
    {
        "Ctrl" => T("Ctrl", "key"), "Shift" => T("Shift", "key"), "Space" => T("Space", "key"), "Home" => T("Home", "key"), "Tab" => T("Tab", "key"), "Esc" => T("Esc", "key"), _ => key,
    }));

    /// <summary>A tooltip that also tells the key: "Undo (Ctrl+Z)".</summary>
    public static string Tip(string text, string keys) => $"{text} ({Keys(keys)})";

    /// <summary>The translations into a language, by English text or "English text|context".</summary>
    public static IReadOnlyDictionary<string, string> Table(Language language) => TableOf(language);

    private static Dictionary<string, string> TableOf(Language language)
    {
        if (Tables.TryGetValue(language.Code, out var table)) return table;
        table = new();
        if (language.Code != "en")
        {
            // a file that somebody has broken while correcting a word must not keep the program from starting
            try { table = JsonSerializer.Deserialize<Dictionary<string, string>>(FileAccess.GetFileAsString(PathOf(language)), new JsonSerializerOptions { AllowTrailingCommas = true, ReadCommentHandling = JsonCommentHandling.Skip }) ?? table; }
            catch (JsonException e) { GD.PushWarning($"{PathOf(language)} cannot be read: {e.Message}"); }
        }
        return Tables[language.Code] = table;
    }

    public static string PathOf(Language language) => $"res://Languages/{language.Code}.json";
}
