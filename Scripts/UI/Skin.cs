using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>The look of the interface: colours, fonts and the theme, all made in code.</summary>
public static class Skin
{
    public static readonly Color Gold = new("e2b566"), GoldBright = new("f6d596"), Text = new("f1eadf"), Muted = new("aea696"), Dim = new("847e73"),
        Night = new("101317"), Field = new(0, 0, 0, 0.28f), Line = new(1, 0.95f, 0.85f, 0.10f), Hover = new(1, 0.95f, 0.85f, 0.09f), Danger = new("f0846c");

    // Theme type variations of Button
    public const string Primary = "PrimaryButton", Ghost = "GhostButton", Tile = "TileButton", Segment = "SegmentButton", Rail = "RailButton", Card = "CardButton", Item = "ItemButton";

    // on Linux often only DejaVu Sans is there, too wide for the panel: Godot's own font, which stands in for all of these, fits better
    private static readonly string[] Common = ["Inter", "Noto Sans", "Helvetica Neue"], Sans = ["Segoe UI Variable Text", "Segoe UI"];
    public static Font Regular { get; private set; }
    public static Font Bold { get; private set; }
    public static Font Serif { get; private set; }

    /// <summary>
    /// Makes the fonts for a language. Where it has its own, they are also for its Latin letters and quotation marks, which are
    /// wider there. Chinese and Japanese write some of the same characters differently, so one cannot stand in for the other.
    /// An interface that was made before keeps its old fonts and theme.
    /// </summary>
    public static void UseFonts(Language language)
    {
        string[] sans = [.. language.Fonts, .. Sans];
        Regular = MakeFont(400, sans); Bold = MakeFont(600, sans); Serif = MakeFont(400, "Georgia", "Constantia", "DejaVu Serif", "Times New Roman");
        if (language.Fonts.Length > 0) Serif.Fallbacks = new() { MakeFont(400, language.Fonts) };
        _theme = null;
    }

    /// <summary>A font for the name of a language in its own writing, whatever the current one is.</summary>
    public static Font FontOf(Language language) => language.Fonts.Length == 0 ? Regular : MakeFont(400, language.Fonts);

    /// <summary>The width of a text, of its longest line when it has several.</summary>
    public static float WidthOf(string text, int size = 14, Font font = null) => text.Split('\n').Max(line => (font ?? Regular).GetStringSize(line, fontSize: size).X);

    public static int LinesOf(string text) => text.Count(c => c == '\n') + 1;

    // what belongs to the word before it, so that no line begins with it
    private const string Trailing = "×·のをにはがとでもへや、。・ー：）」";

    /// <summary>A name as it is when it fits in a width, otherwise in two lines that are as even as its words allow.</summary>
    public static string InLines(string text, float width, int size = 14, Font font = null)
    {
        if (WidthOf(text, size, font) <= width) return text;
        string best = text; float least = WidthOf(text, size, font);
        foreach (int at in BreaksOf(text))
        {
            if (at <= 0 || at >= text.Length || Trailing.Contains(text[at])) continue;
            // the × stays with its number, and a word of one letter with the word after it
            string first = text[..at].TrimEnd(' ');
            if (first.EndsWith('×') || first.Length > 1 && first[^2] == ' ' && char.IsLetter(first[^1])) continue;
            string lines = text[..at].TrimEnd(' ') + "\n" + text[at..]; float wide = WidthOf(lines, size, font);
            if (wide < least) { best = lines; least = wide; }
        }
        return best;
    }

    /// <summary>Where a line can begin: after spaces and hyphens, and between the words of languages that write without spaces.</summary>
    private static IEnumerable<int> BreaksOf(string text)
    {
        for (int i = 1; i < text.Length; i++) if (text[i - 1] is ' ' or '-') yield return i;
        if (Texts.Current.Fonts.Length == 0) yield break;
        // the start and the end of every word; Godot counts an emoji as one character, C# as two
        var starts = new List<int> { 0 };
        foreach (var rune in text.EnumerateRunes()) starts.Add(starts[^1] + rune.Utf16SequenceLength);
        var words = TextServerManager.GetPrimaryInterface().StringGetWordBreaks(text, Texts.Current.Code).Select(at => starts[at]).ToArray();
        for (int i = 2; i + 1 < words.Length; i += 2)
        {
            int at = words[i];
            // foreign words that the dictionary does not know fall into pieces, some of a single letter: the best place is after a long vowel
            bool isPiece = IsKatakana(text[at]) && IsKatakana(text[at - 1]) && text[at - 1] != 'ー' && (text.Contains('ー') || at - words[i - 2] == 1 || words[i + 1] - at == 1);
            if (!isPiece) yield return at;
        }

        static bool IsKatakana(char c) => c is >= 'ァ' and <= 'ー';
    }

    /// <summary>The largest size at which all the texts fit in a width, at least the smallest one given.</summary>
    public static int SizeToFit(string[] texts, float width, int size, int smallest)
    {
        while (size > smallest && texts.Any(text => WidthOf(text, size) > width)) size--;
        return size;
    }

    static Skin() => UseFonts(Texts.Current);

    private static Theme _theme;
    public static Theme Theme => _theme ??= MakeTheme();

    private static SystemFont MakeFont(int weight, params string[] names) => new()
    {
        FontNames = [.. names, .. Common], FontWeight = weight, MultichannelSignedDistanceField = false,
        SubpixelPositioning = TextServer.SubpixelPositioning.Auto, Hinting = TextServer.Hinting.Light,
    };

    public static StyleBoxFlat Box(Color fill, int radius = 8, float x = 10, float y = 5, Color? border = null, int width = 1)
    {
        var box = new StyleBoxFlat { BgColor = fill, ContentMarginLeft = x, ContentMarginRight = x, ContentMarginTop = y, ContentMarginBottom = y, CornerDetail = 8 };
        box.SetCornerRadiusAll(radius);
        if (border is Color color) { box.BorderColor = color; box.SetBorderWidthAll(width); }
        return box;
    }

    /// <summary>For buttons with the picture above the text, which sits a little too low otherwise.</summary>
    private static StyleBoxFlat TopHeavy(Color fill, int radius, Color? border = null) { var box = Box(fill, radius, 0, 9, border); box.ContentMarginBottom = 3; return box; }

    private static Theme MakeTheme()
    {
        var theme = new Theme { DefaultFont = Regular, DefaultFontSize = 14 };
        theme.SetColor("font_color", "Label", Text);

        // plain button; the variations only say what is different
        Style(theme, "Button", Box(new(1, 0.95f, 0.85f, 0.075f), 9, 12, 6), Box(new(1, 0.95f, 0.85f, 0.15f), 9, 12, 6), Box(new(Gold, 0.24f), 9, 12, 6), Text, Colors.White, GoldBright);
        Style(theme, Primary, Box(Gold, 9, 16, 6), Box(GoldBright, 9, 16, 6), Box(new("c99a4a"), 9, 16, 6), new("22180a"), new("22180a"), new("22180a"));
        Style(theme, Ghost, Box(Colors.Transparent, 8, 6, 5), Box(Hover, 8, 6, 5), Box(new(Gold, 0.2f), 8, 6, 5), new(Text, 0.85f), Colors.White, GoldBright);
        Style(theme, Tile, TopHeavy(new(1, 0.95f, 0.85f, 0.045f), 10), TopHeavy(new(1, 0.95f, 0.85f, 0.11f), 10), TopHeavy(new(Gold, 0.17f), 10, new(Gold, 0.75f)), Muted, Text, GoldBright);
        Style(theme, Segment, Box(Colors.Transparent, 7, 4, 3), Box(Hover, 7, 4, 3), Box(new(Gold, 0.26f), 7, 4, 3), Muted, Text, GoldBright);
        Style(theme, Rail, TopHeavy(Colors.Transparent, 12), TopHeavy(Hover, 12), TopHeavy(new(Gold, 0.16f), 12), Muted, Text, GoldBright);
        Style(theme, Card, Box(new(1, 0.95f, 0.85f, 0.045f), 11, 8, 6), Box(new(1, 0.95f, 0.85f, 0.10f), 11, 8, 6), Box(new(Gold, 0.13f), 11, 8, 6, new(Gold, 0.6f)), Text, Text, Text);
        Style(theme, Item, Box(Colors.Transparent, 7, 10, 5), Box(new(1, 0.95f, 0.85f, 0.11f), 7, 10, 5), Box(new(Gold, 0.18f), 7, 10, 5), Text, Colors.White, GoldBright);
        theme.SetFontSize("font_size", Tile, 12); theme.SetFontSize("font_size", Segment, 13); theme.SetFontSize("font_size", Rail, 11);
        theme.SetFont("font", Primary, Bold);
        theme.SetConstant("icon_max_width", Tile, 30); theme.SetConstant("icon_max_width", Rail, 27);
        theme.SetConstant("h_separation", Tile, 3); theme.SetConstant("h_separation", Rail, 3);

        theme.SetStylebox("normal", "LineEdit", Box(Field, 7, 8, 3, Line));
        theme.SetStylebox("focus", "LineEdit", Box(new(0, 0, 0, 0.12f), 7, 8, 3, Gold));
        theme.SetStylebox("read_only", "LineEdit", Box(Field, 7, 8, 3));
        theme.SetColor("font_color", "LineEdit", Text); theme.SetColor("font_placeholder_color", "LineEdit", Dim);
        theme.SetColor("caret_color", "LineEdit", GoldBright); theme.SetColor("selection_color", "LineEdit", new(Gold, 0.35f)); theme.SetColor("font_selected_color", "LineEdit", Colors.White);
        theme.SetConstant("minimum_character_width", "LineEdit", 0);

        theme.SetStylebox("scroll", "VScrollBar", Box(Colors.Transparent, 3, 3, 0));
        theme.SetStylebox("scroll_focus", "VScrollBar", Box(Colors.Transparent, 3, 3, 0));
        theme.SetStylebox("grabber", "VScrollBar", Box(new(1, 0.95f, 0.85f, 0.16f), 3, 3, 12));
        theme.SetStylebox("grabber_highlight", "VScrollBar", Box(new(1, 0.95f, 0.85f, 0.3f), 3, 3, 12));
        theme.SetStylebox("grabber_pressed", "VScrollBar", Box(new(Gold, 0.7f), 3, 3, 12));
        foreach (var state in new[] { "panel", "focus" }) theme.SetStylebox(state, "ScrollContainer", new StyleBoxEmpty());

        theme.SetStylebox("panel", "TooltipPanel", Box(new(0.09f, 0.1f, 0.12f, 0.97f), 8, 10, 6, new(Gold, 0.3f)));
        theme.SetColor("font_color", "TooltipLabel", Text); theme.SetFont("font", "TooltipLabel", Regular); theme.SetFontSize("font_size", "TooltipLabel", 13);
        foreach (var box in new[] { "HBoxContainer", "VBoxContainer" }) theme.SetConstant("separation", box, 6);
        return theme;
    }

    private static void Style(Theme theme, string type, StyleBox normal, StyleBox hover, StyleBox pressed, Color color, Color hoverColor, Color pressedColor)
    {
        if (type != "Button") theme.SetTypeVariation(type, "Button");
        theme.SetStylebox("normal", type, normal); theme.SetStylebox("hover", type, hover); theme.SetStylebox("pressed", type, pressed);
        theme.SetStylebox("hover_pressed", type, pressed); theme.SetStylebox("focus", type, new StyleBoxEmpty());
        var off = (StyleBoxFlat)normal.Duplicate(); off.BgColor = new(off.BgColor, off.BgColor.A * 0.5f); theme.SetStylebox("disabled", type, off);
        foreach (var part in new[] { "font", "icon" })
        {
            theme.SetColor($"{part}{(part == "icon" ? "_normal" : "")}_color", type, color);
            theme.SetColor($"{part}_hover_color", type, hoverColor); theme.SetColor($"{part}_pressed_color", type, pressedColor);
            theme.SetColor($"{part}_hover_pressed_color", type, pressedColor); theme.SetColor($"{part}_focus_color", type, color);
            theme.SetColor($"{part}_disabled_color", type, new(color, 0.3f));
        }
        theme.SetConstant("icon_max_width", type, 20); theme.SetConstant("h_separation", type, 7);
    }

    // --- small makers used by all the panels ---

    public static Button Button(string text, string icon = null, string variation = null, string tip = "")
    {
        var button = new Button { Text = text, ThemeTypeVariation = variation ?? "", TooltipText = tip, FocusMode = Control.FocusModeEnum.None };
        if (icon != null) button.Icon = Icons.Get(icon);
        return button;
    }

    public static Button IconButton(string icon, string tip, float size = 32)
    {
        var button = Button("", icon, Ghost, tip);
        button.CustomMinimumSize = new(size, size);
        button.IconAlignment = HorizontalAlignment.Center;
        button.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        return button;
    }

    public static Label Label(string text, int size = 14, Color? color = null, Font font = null)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Text);
        if (font != null) label.AddThemeFontOverride("font", font);
        return label;
    }

    /// <summary>The name of a group of options, with a fine line after it.</summary>
    public static Control Heading(string text)
    {
        var row = new HBoxContainer { CustomMinimumSize = new(0, 30) };
        row.AddThemeConstantOverride("separation", 10);
        row.AddChild(Label(text, 13, Gold, Bold));
        row.AddChild(new ColorRect { Color = Line, CustomMinimumSize = new(0, 1), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore });
        return row;
    }

    public static T Fill<T>(this T control) where T : Control { control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; return control; }
    public static T Gap<T>(this T container, int separation) where T : BoxContainer { container.AddThemeConstantOverride("separation", separation); return container; }

    /// <summary>"CandyCane" to "Candy cane".</summary>
    public static string Words(string name)
    {
        var text = new System.Text.StringBuilder();
        foreach (char c in name) if (char.IsUpper(c) && text.Length > 0) text.Append(' ').Append(char.ToLowerInvariant(c)); else text.Append(c);
        return text.ToString();
    }
}

/// <summary>A pane of frosted glass that holds one child.</summary>
public partial class Glass : PanelContainer
{
    private const float Margin = 28;
    private static Shader _shader;
    private readonly ShaderMaterial _material;

    public Glass(float padding = 12, float radius = 16, float opacity = 0.8f)
    {
        AddThemeStyleboxOverride("panel", Skin.Box(Colors.Transparent, 0, padding, padding));
        _shader ??= GD.Load<Shader>("res://Shaders/ui_glass.gdshader");
        Material = _material = new ShaderMaterial { Shader = _shader };
        _material.SetShaderParameter("margin", Margin); _material.SetShaderParameter("radius", radius);
        _material.SetShaderParameter("tint", new Color(0.063f, 0.072f, 0.085f, opacity));
        MouseFilter = MouseFilterEnum.Stop;
    }

    public override void _Draw()
    {
        _material.SetShaderParameter("size", Size);
        DrawRect(new Rect2(Vector2.Zero, Size).Grow(Margin), Colors.White);
    }
}
