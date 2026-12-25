using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Godot;

namespace ChristmasTree;

// the tests of the languages: every text is translated, used, and fits where it is shown
public sealed partial class SelfTest
{
    private IEnumerable<Language> Foreign => _languages.Where(l => l.Code != "en");

    private void Translations()
    {
        var entries = TextList.All();
        Check(entries.Count > (TextList.HasSources ? 300 : 150), $"only {entries.Count} texts are found in the code");
        var known = entries.SelectMany(e => new[] { e.Text, e.Text + "|" + e.Context }).ToHashSet();
        foreach (var language in Foreign)
        {
            var table = Texts.Table(language);
            Check(table.Count > 0, $"{language.Name} has no texts");
            foreach (var text in entries.Where(e => !table.ContainsKey(e.Text) && !table.ContainsKey(e.Text + "|" + e.Context)).Select(e => $"{e.Text}|{e.Context}").Distinct())
                Check(false, $"{language.Code}: \"{text}\" is not translated");
            Texts.Use(language);
            // Japanese and Chinese need a font of the system, which not every computer has
            bool hasFont = language.Fonts.Length == 0 || OS.GetSystemFonts().Intersect(language.Fonts).Any();
            foreach (var (key, text) in table)
            {
                Check(!TextList.HasSources || known.Contains(key), $"{language.Code}: \"{key}\" is translated but not used");
                Check(text.Trim() == text && text != "", $"{language.Code}: \"{key}\" is empty or has spaces around it");
                Check(Slots(key) == Slots(text), $"{language.Code}: \"{key}\" has other values in it: \"{text}\"");
                foreach (var font in new[] { Skin.Regular, Skin.Bold, Skin.Serif })
                    Check(!hasFont || text.EnumerateRunes().All(rune => font.HasChar(rune.Value)), $"{language.Code}: no font has all the characters of \"{text}\"");
            }
            string date = new DateTime(2026, 12, 24, 18, 5, 0).ToString(Texts.T("d MMM yyyy, HH:mm", "date"), Texts.Culture);
            Check(new[] { "24", "2026", "18:05" }.All(date.Contains), $"{language.Code}: a date is written {date}");
            foreach (var type in new[] { typeof(TreeOptions), typeof(OrnamentLayer), typeof(LightString), typeof(Garland), typeof(TopperOptions), typeof(BaseOptions), typeof(SceneOptions) })
                foreach (var enumType in DesignRules.OptionsOf(type).Select(o => o.Property.PropertyType).Where(t => t.IsEnum))
                {
                    var names = Enum.GetValues(enumType).Cast<Enum>().Select(Texts.T).ToList();
                    Check(names.Distinct().Count() == names.Count, $"{language.Code}: two values of {enumType.Name} have the same name");
                }
            var titles = Presets.All.Append(Presets.BareTree).Select(p => p.Title).ToList();
            Check(titles.Distinct().Count() == titles.Count, $"{language.Code}: two designs have the same name");
        }

        // numbers and dates
        var metres = new OptionAttribute("m", 0.6, 4, 0.05) { Unit = "m" };
        Texts.Use(Texts.Find("de"));
        Check(NumberField.Format(metres, 3.1, false) == "3,1\u00a0m" && NumberField.Format(new("%", 0, 1, 0.05) { Unit = "%" }, 0.4, false) == "40\u00a0%" && NumberField.TryParse(metres, "3,1 m", false, out double read) && Math.Abs(read - 3.1) < 1e-6, "a German number");
        Check(Texts.Keys("Ctrl+S") == "Strg+S", "the German keys");
        Texts.Use(Texts.Find("ja"));
        Check(NumberField.Format(metres, 3.1, false) == "3.1\u00a0m", "a Japanese number");
        foreach (var (locale, code) in new[] { ("pt_BR", "pt"), ("pt_PT", "pt"), ("zh_Hans_CN", "zh"), ("it_IT", "it"), ("DE", "de"), ("sv_SE", null), ("", null), (null, null) })
            Check(Texts.Find(locale)?.Code == code, $"the locale {locale} gives {Texts.Find(locale)?.Code}");

        // a design is the same in every language but for its name
        foreach (var language in Texts.Languages)
        {
            Texts.Use(Texts.Find("en"));
            var english = RandomDesign.Make(5); var classic = Presets.All[0].Design();
            Texts.Use(language);
            var other = RandomDesign.Make(5);
            other.Name = english.Name;
            Check(other.ToJson() == english.ToJson(), $"{language.Code}: a random design is another one");
            var session = new Session(TreeDesign.FromJson(classic.ToJson()));
            session.Restore(null);
            Check(!session.IsDirty, $"{language.Code}: an unchanged preset from an English run counts as unsaved");
            Check(Presets.Find("winter-forest") != null, $"{language.Code}: a preset is not found by its English name");
        }
        Texts.Use(Texts.Find("en"));

        static string Slots(string text) => string.Join(" ", Regex.Matches(text, @"\{\d\}").Select(m => m.Value).Order());
    }

    // every text put through T() is in «»: one that shows without them was forgotten
    private async Task NothingForgotten()
    {
        Session.Load(Decorated());
        Texts.Pretend();
        _main.RemakeHud();
        await Frames();
        Session.Load(Presets.All[0].Design());
        await Everywhere(where =>
        {
            foreach (var control in Shown(Hud))
            {
                bool typed = control is LineEdit and not NumberField; // names of designs, colours
                if (!typed) Say(TextOf(control));
                Say(control.TooltipText);
                if (control is Dropdown list) foreach (var name in list.Names) Say(name);
                if (control is LineEdit line) Say(line.PlaceholderText);
            }

            // what is left without the marked texts, numbers with their units, colours, single keys and names of files
            void Say(string text)
            {
                string rest = text;
                while (Regex.Replace(rest, "«[^«»]*»", " ") is var less && less != rest) rest = less;
                rest = Regex.Replace(rest, @"-?[\d.]+[ \u00a0]?(m|cm|°/s)?(?!\w)|#[0-9a-f]{6}|\bF\d+\b|\b[A-Z]\b|Christmas trees|[\w-. ]+\.png", " ");
                if (Texts.Languages.Any(l => l.Name == text)) return;
                Check(!rest.Any(char.IsLetter), $"{where}: \"{text}\" is not put through T()");
            }
        });
        Texts.Use(Texts.Find("en"));
        _main.RemakeHud();
        await Frames();
    }

    private async Task SwitchLanguage()
    {
        Session.Load(Decorated());
        string json = Session.Json;
        var old = Hud;
        Hud.Panel.Open(DesignPanel.Section.Lights);
        Hud.Panel.LayersOf(DesignPanel.Section.Lights).Select(2);
        (Hud.Hang.Brush.Type, Hud.Hang.Brush.Size) = (OrnamentType.CandyCane, 17);
        // the hint of the first start is there: it comes again in the new language
        Hud.Settings.SeenHint = false; Hud.Welcome();
        Hud.ShowLanguages();
        await Frames();
        var item = Shown(Hud.Overlay).OfType<Button>().First(b => b.Text == "Deutsch");
        Click(item.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(Texts.Current.Code == "de" && Hud != old && !GodotObject.IsInstanceValid(old), "a click on a language does not change it");
        Check(Hud.Panel.Current == DesignPanel.Section.Lights && Hud.Panel.LayersOf(DesignPanel.Section.Lights).Selected == 2 && Hud.Hang.Brush.Size == 17, "the interface does not go on where it was");
        string hint = Texts.F("Drag to turn the tree, wheel to come closer. {0} shows all the keys.", "F1");
        Check(Shown(Hud.Toasts).OfType<Label>().Count(l => l.Text == hint && l.AutowrapMode == TextServer.AutowrapMode.Off) == 1, "the hint of the first start does not come again in the new language");
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        Hud.Panel.Open(DesignPanel.Section.Ornaments); Hud.Hang.Turn(true); await Frames();
        var brush = Hud.Panel.Brush.Rows;
        Check(Shown(brush.First(r => r.Property.Name == "Size")).OfType<NumberField>().Single().Value == 17 && !brush.First(r => r.Property.Name == "Pattern").Visible, "the options for hanging by hand show another ornament than the one that is hung");
        Hud.Hang.Turn(false); Hud.Panel.Open(DesignPanel.Section.Lights); await Frames();
        // as at the first start: at once, before anything was laid out
        _main.RemakeHud(); Hud.Settings.SeenHint = false; Hud.Welcome(); await Frames();
        Check(Shown(Hud.Toasts).OfType<Label>().Single() is { AutowrapMode: TextServer.AutowrapMode.Off }, "the hint of the first start is broken into lines");
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        Check(Session.Json == json && Session.CanUndo, "another language changes the design or forgets the undo steps");
        Check(Shown(Hud).OfType<Label>().Any(l => l.Text == Texts.T("Brightness", "LightString")) && Texts.T("Brightness", "LightString") != "Brightness", "the options do not speak German");
        // the old interface must not listen any more, the new one must
        for (int i = 0; i < 3; i++) { _main.Speak(Texts.Languages[i]); await Frames(1); }
        Session.Design.Scene.Turntable = 3; Session.Edited(); Session.Undo();
        Check(Session.Json == json, "undo after changing the language");
        Hud.Panel.Open(DesignPanel.Section.Ornaments); Hud.Hang.Turn(true);
        Hud.Panel.Toggle();
        _main.Speak(Texts.Find("ja")); await Frames();
        Check(Hud.Hang.On && !Hud.Panel.IsOpen, "hanging by hand or the closed panel is forgotten");
        Hud.Panel.Toggle(); Hud.Hang.Turn(false);
        _main.Speak(Texts.Find("en")); await Frames();
        // a picture that is being taken while the language changes
        string pictures = Photographer.Folder;
        Photographer.Folder = System.IO.Path.Combine(DesignFiles.Root, "pictures");
        Hud.TakePhoto(); _main.Speak(Texts.Find("fr"));
        await Frames(12);
        Photographer.Folder = pictures;
        _main.Speak(Texts.Find("en")); await Frames();
        Check(DesignFiles.LoadSettings().Language == null, "a test writes the settings");
        DesignFiles.SaveSettings(new Settings { Language = "pl" });
        Check(DesignFiles.LoadSettings().Language == "pl", "the language is not kept");
    }

    /// <summary>Looks for texts that are cut and panes that do not fit, in every language, in a usual window and in the smallest one.</summary>
    private async Task RoomForTexts()
    {
        var window = _main.GetWindow(); var usual = window.Size;
        Session.Load(Decorated());
        foreach (var size in new[] { usual, new Vector2I(1000, 620) })
        {
            window.Size = size;
            foreach (var language in _languages)
            {
                _main.Speak(language);
                await Frames(3);
                foreach (var row in Enum.GetValues<DesignPanel.Section>().SelectMany(s => Hud.Panel.InspectorOf(s).Rows))
                {
                    string name = $"{language.Code}: {row.Property.DeclaringType.Name}.{row.Property.Name}";
                    Check(row.GetCombinedMinimumSize().X <= Inspector.RowWidth, $"{name} needs {row.GetCombinedMinimumSize().X}, there is room for {Inspector.RowWidth}");
                    Check(Skin.WidthOf(row.Caption.Text) <= Inspector.LabelWidth - Caption.ArrowWidth, $"{name}: \"{row.Caption.Text}\" is {Skin.WidthOf(row.Caption.Text):0} wide, there is room for {Inspector.LabelWidth - Caption.ArrowWidth}");
                    foreach (var list in row.FindChildren("*", "", true, false).OfType<Dropdown>())
                        foreach (var text in list.Names) Check(Skin.WidthOf(text) <= Inspector.ControlWidth - 46, $"{name}: \"{text}\" is {Skin.WidthOf(text):0} wide, there is room for {Inspector.ControlWidth - 46}");
                }
                await Everywhere(where =>
                {
                    string at = $"{language.Code}, {size.X} wide, {where}";
                    foreach (var control in Shown(Hud)) if (Cut(control) is { } problem) Check(false, $"{at}: \"{TextOf(control)}\" {problem}"); else _checks++;
                    var view = new Rect2(Vector2.Zero, Hud.Size).Grow(0.5f);
                    var panes = Shown(Hud).OfType<Glass>().ToList();
                    foreach (var pane in panes) Check(view.Encloses(pane.GetGlobalRect()), $"{at}: a pane is outside the window, {pane.GetGlobalRect()} in {Hud.Size}");
                    Check(!Hud.Panel.IsOpen || Hud.Panel.Size.X <= DesignPanel.OpenWidth + 0.5f, $"{at}: the panel is {Hud.Panel.Size.X} wide, not {DesignPanel.OpenWidth}");
                    Check(!Hud.Panel.IsOpen || Hud.Panel.InspectorOf(Hud.Panel.Current) is var shown && (!shown.IsVisibleInTree() || Math.Abs(shown.Size.X - Inspector.RowWidth) <= 1), $"{at}: a row is not {Inspector.RowWidth} wide");
                    // the bars and the panel lie side by side; what is in the overlay lies on top
                    var fixedPanes = panes.Where(p => !Hud.Overlay.IsAncestorOf(p) && !Hud.Toasts.IsAncestorOf(p)).ToList();
                    for (int i = 0; i < fixedPanes.Count; i++) for (int j = 0; j < i; j++) Check(!fixedPanes[i].GetGlobalRect().Intersects(fixedPanes[j].GetGlobalRect()), $"{at}: two panes overlap");
                    foreach (var scroll in Shown(Hud).OfType<ScrollContainer>())
                    {
                        var content = scroll.GetChild<Control>(0);
                        Check(content.GetCombinedMinimumSize().X <= scroll.Size.X + 0.5f, $"{at}: what scrolls is {content.GetCombinedMinimumSize().X} wide in {scroll.Size.X}");
                    }
                });
            }
        }
        window.Size = usual;
        _main.Speak(Texts.Find("en"));
        await Frames(3);
    }

    /// <summary>How a text does not fit its control, or null.</summary>
    private static string Cut(Control control)
    {
        if (control is Label label && label.Text != "")
        {
            if (label.AutowrapMode != TextServer.AutowrapMode.Off) return label.MaxLinesVisible > 0 && label.GetLineCount() > label.MaxLinesVisible ? $"takes {label.GetLineCount()} lines of {label.MaxLinesVisible}" : null;
            float width = label.Text.Split('\n').Max(line => Skin.WidthOf(line, label.GetThemeFontSize("font_size"), label.GetThemeFont("font")));
            return width > label.Size.X + 1 ? $"is {width:0} wide in {label.Size.X:0}" : null;
        }
        if (control is Button { Text: not "" } button)
        {
            var box = button.GetThemeStylebox("normal");
            float width = Skin.WidthOf(button.Text, button.GetThemeFontSize("font_size"), button.GetThemeFont("font")), room = button.Size.X - box.GetMargin(Side.Left) - box.GetMargin(Side.Right);
            if (button.Icon != null && button.VerticalIconAlignment != VerticalAlignment.Top) room -= button.GetThemeConstant("icon_max_width") + button.GetThemeConstant("h_separation");
            // a button that clips needs a little more than the text
            return width > room + (button.ClipText ? -3 : 1) ? $"is {width:0} wide in {room:0}" : null;
        }
        if (control is NumberField field) return Skin.WidthOf(field.Text, 13) > field.Size.X - 15 ? $"is {Skin.WidthOf(field.Text, 13):0} wide in {field.Size.X - 16:0}" : null;
        return null;
    }

    /// <summary>Opens every section, layer and dialog of the interface in turn, and calls a check in each.</summary>
    private async Task Everywhere(Action<string> check)
    {
        foreach (var section in Enum.GetValues<DesignPanel.Section>())
        {
            Hud.Panel.Open(section);
            await Frames();
            check(section.ToString());
            if (Hud.Panel.LayersOf(section) is not { } layers) continue;
            int count = layers.FindChildren("*", "", true, false).OfType<LayerCard>().Count();
            for (int i = 1; i < count; i++) { layers.Select(i); await Frames(1); check($"{section} {i}"); }
        }
        Hud.Panel.Open(DesignPanel.Section.Ornaments);
        Hud.Hang.Turn(true); await Frames(3); check("hanging");
        // only the panel sees these: hanging them on the tree has its own test
        for (int i = 0; i < 288; i++) Session.Design.Placed.Add(new());
        Hud.Panel.Open(DesignPanel.Section.Ornaments); await Frames(); check("hanging many");
        Session.Design.Placed.Clear();
        Hud.Hang.Turn(false);
        var palette = Hud.Panel.InspectorOf(DesignPanel.Section.Ornaments).Rows.OfType<PaletteRow>().First();
        var color = Hud.Panel.InspectorOf(DesignPanel.Section.Ornaments).Rows.OfType<ColorRow>().First();
        await Frames();
        foreach (var (name, show) in new (string, Action)[]
        {
            ("presets", Hud.ShowPresets), ("open", Hud.ShowOpen), ("save", Hud.ShowSave), ("help", Hud.ShowHelp), ("quality", Hud.ShowQuality), ("languages", Hud.ShowLanguages),
            ("palettes", palette.OpenPalettes), ("color of a set", () => palette.Editor.Open(0)), ("color", color.Open),
        })
        {
            if (name == "open") Check(DesignFiles.List().Count == 0, "an earlier test left a saved design");
            show();
            await Frames(3);
            check(name);
            if (name == "open")
            {
                // first there was nothing saved, now there is
                Hud.Overlay.CloseAll();
                string file = DesignFiles.Save(Presets.All[0].Design());
                show(); await Frames(3); check("open a saved one");
                DesignFiles.Delete(file);
                Shown(Hud.Overlay).OfType<Button>().First(b => b.TooltipText == Texts.T("Delete")).EmitSignal(BaseButton.SignalName.Pressed);
                await Frames(); check("delete");
                Hud.Overlay.CloseAll();
                // one that is damaged and one that another program has locked
                string damaged = DesignFiles.PathOf("1"), locked = DesignFiles.PathOf("2");
                System.IO.File.WriteAllText(damaged, "{ \"Tree\": 5 }");
                using (System.IO.File.Open(locked, System.IO.FileMode.Create, System.IO.FileAccess.ReadWrite, System.IO.FileShare.None))
                {
                    show(); await Frames(3); check("open a damaged one");
                    Check(Shown(Hud.Overlay).OfType<PictureCard>().Count(card => card.TooltipText != "") == 2, "a design that cannot be opened does not say why");
                }
                DesignFiles.Delete(damaged); DesignFiles.Delete(locked);
            }
            Hud.Overlay.CloseAll();
        }
        Hud.Toasts.Show(Texts.F("Saved in Pictures, {0}: {1}", "Christmas trees", $"{Presets.Find("Midnight glass").Title} {new string('8', 30)} 2026-12-24 18.00.00.png"), "photo", Texts.T("Show", "file"), () => { });
        Hud.Toasts.Show(Texts.F("Drag to turn the tree, wheel to come closer. {0} shows all the keys.", "F1"), "help", Texts.T("Got it"), () => { });
        Hud.Toasts.Show(Texts.F("Nothing pasted. {0}", Texts.T("This design has a part that cannot be read.")), "close", isProblem: true);
        await Frames(); check("messages");
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        await Frames(1);
        Hud.Open(System.IO.Path.Combine(DesignFiles.Root, "no such file")); // not there
        Hud.Open(DesignFiles.Root); // a folder
        await Frames(); check("problems with files");
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        await Frames(1);
    }

    /// <summary>Something of every kind, so that all the names show.</summary>
    private static TreeDesign Decorated()
    {
        var design = new TreeDesign { Name = "1", Base = { Train = true } };
        foreach (var type in Enum.GetValues<OrnamentType>()) design.Ornaments.Add(new() { Type = type, Count = 288, Size = 12.5f, Finish = (Finish)((int)type % 5), Pattern = (Pattern)((int)type % 7), Placement = (Placement)((int)type % 5) });
        foreach (var bulb in Enum.GetValues<BulbType>()) design.Lights.Add(new() { Bulb = bulb, Count = 288, Path = (LightPath)((int)bulb % 4), Effect = (LightEffect)(7 - (int)bulb) });
        foreach (var type in Enum.GetValues<GarlandType>()) design.Garlands.Add(new() { Type = type, Thickness = 12.5f, Path = (GarlandPath)((int)type % 2) });
        return design;
    }

    private static IEnumerable<Control> Shown(Node root)
    {
        foreach (var child in root.GetChildren())
        {
            if (child is Control { Visible: false } || child.IsQueuedForDeletion()) continue;
            if (child is Control control) yield return control;
            foreach (var deeper in Shown(child)) yield return deeper;
        }
    }

    private static string TextOf(Control control) => control switch { Label label => label.Text, Button button => button.Text, LineEdit line => line.Text, _ => "" };
}
