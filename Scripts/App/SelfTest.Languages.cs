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
            foreach (var type in new[] { typeof(TreeOptions), typeof(OrnamentLayer), typeof(LightString), typeof(Garland), typeof(TopperOptions), typeof(BaseOptions), typeof(SceneOptions), typeof(PhotoOptions), typeof(ModelOptions) })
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
                rest = Regex.Replace(rest, @"-?[\d.]+[ \u00a0]?(mm|m|cm|°/s)?(?!\w)|#[0-9a-f]{6}|\bF\d+\b|\b[A-Z]\b|Christmas trees|[\w-. ]+\.png", " ");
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
        // the tour is there: it goes on in the new language
        Hud.StartTour();
        Hud.ShowLanguages();
        await Frames();
        var item = Shown(Hud.Overlay).OfType<Button>().First(b => b.Text == "Deutsch");
        Click(item.GetGlobalRect().GetCenter());
        await Frames(4);
        Check(Texts.Current.Code == "de" && Hud != old && !GodotObject.IsInstanceValid(old), "a click on a language does not change it");
        Check(Hud.Panel.Current == DesignPanel.Section.Lights && Hud.Panel.LayersOf(DesignPanel.Section.Lights).Selected == 2 && Hud.Hang.Brush.Size == 17, "the interface does not go on where it was");
        string first = Texts.T("Turn the tree: press on it, hold, and slide.");
        Check(first.StartsWith("Dreh") && Shown(Hud.Tour).OfType<Label>().Any(l => l.Text == first), "the tour does not go on in the new language");
        Hud.Tour.Stop();
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        Hud.Panel.Open(DesignPanel.Section.Ornaments); Hud.Hang.Turn(true); await Frames();
        var brush = Hud.Panel.Brush.Rows;
        Check(Shown(brush.First(r => r.Property.Name == "Size")).OfType<NumberField>().Single().Value == 17 && !brush.First(r => r.Property.Name == "Pattern").Visible, "the options for hanging by hand show another ornament than the one that is hung");
        Hud.Hang.Turn(false); Hud.Panel.Open(DesignPanel.Section.Lights); await Frames();
        // as at the first start: at once, before anything was laid out
        _main.RemakeHud(); Hud.Settings.SeenTour = false; Hud.Welcome(); await Frames();
        Check(Welcome()?.GetParent().GetParent() is Control hint && new Rect2(Vector2.Zero, Hud.Size).Encloses(hint.GetGlobalRect()), "the hint of the first start is not in its place");
        _main.RemakeHud(); await Frames(3);
        Check(Welcome() != null, "the hint of the first start does not come again in another language");
        Hud.SeenTour(); await Frames();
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

    /// <summary>Names that are too long for one line are divided between their words, wherever that makes the lines most even.</summary>
    private async Task NamesInTwoLines()
    {
        _main.Speak(Texts.Find("it")); await Frames(1);
        Divided("Omino di pan di zenzero", 0.7f, "Omino di pan\ndi zenzero");
        Divided("Bastoncino di zucchero", 0.7f, "Bastoncino\ndi zucchero");
        Divided("Bastoncino di zucchero", 1, "Bastoncino di zucchero");
        Divided("Portacandele", 0.7f, "Portacandele");
        Divided("Bastoncini × 288", 0.7f, "Bastoncini × 288"); // the number does not stand alone
        Divided("Szkatułka z klejnotami", 0.8f, "Szkatułka\nz klejnotami");
        _main.Speak(Texts.Find("ja")); await Frames(1);
        Divided("蝶結びのリボン", 0.7f, "蝶結びの\nリボン");
        Divided("ジンジャーブレッドマン × 288", 0.98f, "ジンジャー\nブレッドマン × 288");
        Divided("🎄わたしの家のクリスマスツリー", 0.8f, "🎄わたしの家の\nクリスマスツリー");
        _main.Speak(Texts.Find("zh")); await Frames(1);
        Divided("玻璃尖顶装饰", 0.7f, "玻璃尖顶\n装饰", "玻璃\n尖顶装饰");
        _main.Speak(Texts.Find("en")); await Frames(1);

        void Divided(string name, float part, params string[] expected)
        {
            string lines = Skin.InLines(name, Skin.WidthOf(name) * part + 1);
            Check(expected.Contains(lines), $"\"{name}\" becomes \"{lines.Replace("\n", " / ")}\"");
        }
    }

    /// <summary>Every control that shows a name, with names longer than any language has now.</summary>
    private async Task RoomForLongNames()
    {
        string[] names = ["Omino di pan di zenzero", "Christbaumspitze aus Glas", "Star", "Bonhomme en pain d’épices", "Ball", "Bell"];
        var icons = Enum.GetValues<OrnamentType>().Take(names.Length).Select(type => Icons.NameOf(type)).ToArray();
        var rows = new VBoxContainer { CustomMinimumSize = new(Inspector.RowWidth, 0) };
        var tiles = Choices.Tiles(names, icons, Inspector.RowWidth, 4).Fill();
        rows.AddChild(tiles);
        foreach (string name in names)
        {
            var line = new HBoxContainer();
            line.AddChild(new Caption(name + " " + name[..4], "")); line.AddChild(new Dropdown([name]) { Index = 0 });
            rows.AddChild(line);
        }
        var cards = new HBoxContainer();
        foreach (string name in names) cards.AddChild(new PictureCard(name, "Wooden stars, red apples, and straw under a quiet sky", null, new()));
        Hud.AddChild(rows); Hud.AddChild(cards);
        await Frames(3);
        foreach (var control in Shown(rows).Concat(Shown(cards))) Check(Cut(control) is not { } problem, $"\"{TextOf(control)}\" {Cut(control)}");
        Check(Math.Abs(rows.Size.X - Inspector.RowWidth) <= 1, $"long names make a row {rows.Size.X} wide, not {Inspector.RowWidth}");
        Check(Shown(tiles).OfType<Button>().First().Text.Contains('\n'), "the name of a tile is not on two lines");
        foreach (var list in Shown(rows).OfType<Dropdown>().Where(list => Skin.LinesOf(list.Text) > 1)) Check(list.Size.Y <= list.CustomMinimumSize.Y + 0.5f, $"a list is {list.Size.Y} high, not {list.CustomMinimumSize.Y}: it jumps with a long name");
        rows.QueueFree(); cards.QueueFree();
        foreach (var language in _languages)
        {
            _main.Speak(language); await Frames(1);
            foreach (var type in Enum.GetValues<OrnamentType>())
                foreach (int width in new[] { 150, 180, 210 })
                    Check(new[] { 1, 9, 10, 11, 100, 288 }.Select(count => Skin.LinesOf(LayerSection.TitleIn(new OrnamentLayer { Type = type, Count = count }, width))).Distinct().Count() == 1, $"{language.Code}: the title of {type} changes its lines with the number");
        }
        _main.Speak(Texts.Find("en"));
        await Frames(1);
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
                        foreach (var text in list.Names) Check(Skin.WidthOf(text) <= Dropdown.TextWidth, $"{name}: \"{text}\" is {Skin.WidthOf(text):0} wide, there is room for {Dropdown.TextWidth}");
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
            float width = Skin.WidthOf(label.Text, label.GetThemeFontSize("font_size"), label.GetThemeFont("font"));
            return width > label.Size.X + 1 ? $"is {width:0} wide in {label.Size.X:0}" : label.GetVisibleLineCount() < label.GetLineCount() ? $"shows {label.GetVisibleLineCount()} lines of {label.GetLineCount()}" : null;
        }
        if (control is Button { Text: not "" } button)
        {
            var box = button.GetThemeStylebox("normal");
            float width = Skin.WidthOf(button.Text, button.GetThemeFontSize("font_size"), button.GetThemeFont("font")), room = button.Size.X - box.GetMargin(Side.Left) - box.GetMargin(Side.Right);
            if (button.Icon != null && button.VerticalIconAlignment != VerticalAlignment.Top) room -= button.GetThemeConstant("icon_max_width") + button.GetThemeConstant("h_separation");
            float high = Skin.LinesOf(button.Text) * button.GetThemeFont("font").GetHeight(button.GetThemeFontSize("font_size")), space = button.Size.Y - box.GetMargin(Side.Top) - box.GetMargin(Side.Bottom);
            if (button.Icon != null && button.VerticalIconAlignment == VerticalAlignment.Top) space -= button.GetThemeConstant("icon_max_width");
            if (high > space + 3) return $"is {high:0} high in {space:0}";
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
        Hud.SaySlow(); await Frames(3); check("slow");
        var palette = Hud.Panel.InspectorOf(DesignPanel.Section.Ornaments).Rows.OfType<PaletteRow>().First();
        var color = Hud.Panel.InspectorOf(DesignPanel.Section.Ornaments).Rows.OfType<ColorRow>().First();
        await Frames();
        foreach (var (name, show) in new (string, Action)[]
        {
            ("presets", Hud.ShowPresets), ("open", Hud.ShowOpen), ("save", Hud.ShowSave), ("help", Hud.ShowHelp), ("quality", Hud.ShowQuality), ("languages", Hud.ShowLanguages), ("export", Hud.ShowExport),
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
        Hud.SayLowered();
        Hud.SayWelcome(); await Frames(3); check("hint at the tutorial"); Hud.SeenTour();
        Hud.ShowTutorials(); await Frames(3); check("tutorials"); Hud.Overlay.CloseAll();
        Hud.Toasts.Show(Texts.F("Nothing pasted. {0}", Texts.T("This design has a part that cannot be read.")), "close", isProblem: true);
        await Frames(); check("messages");
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        Hud.Toasts.Show(Texts.F("Saved in Documents, {0}: {1} ({2} MB)", "Christmas trees", $"{Presets.Find("Midnight glass").Title} 2026-12-24 18.00.00.png", "45.6"), "model", Texts.T("Show", "file"), () => { });
        Hud.Toasts.Show(Texts.F("No 3D model. {0}", Texts.T("This design has a part that cannot be read.")), "close", isProblem: true);
        Hud.Toasts.Show(Texts.T("Making the 3D model…"), "model");
        await Frames(); check("messages about the model");
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        await Frames(1);
        Hud.Open(System.IO.Path.Combine(DesignFiles.Root, "no such file")); // not there
        Hud.Open(DesignFiles.Root); // a folder
        await Frames(); check("problems with files");
        foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
        await Frames(1);
        Hud.OpenPhoto();
        foreach (bool transparent in new[] { true, false })
        {
            Hud.Photo.Options.Transparent = transparent; Hud.Photo.Refresh();
            await Frames(3); check(transparent ? "photo without a background" : "photo");
            foreach (var row in Hud.Photo.Inspector.Rows)
            {
                Check(row.GetCombinedMinimumSize().X <= Inspector.RowWidth, $"photo: {row.Property.Name} needs {row.GetCombinedMinimumSize().X}, there is room for {Inspector.RowWidth}");
                foreach (var list in row.FindChildren("*", "", true, false).OfType<Dropdown>())
                    foreach (var text in list.Names) Check(Skin.WidthOf(text) <= Dropdown.TextWidth, $"photo: \"{text}\" is {Skin.WidthOf(text):0} wide, there is room for {Dropdown.TextWidth}");
            }
        }
        Hud.ClosePhoto();
        await Frames(1);
        await EveryStep(check);
    }

    /// <summary>All that the tour says, and where it says it.</summary>
    private async Task EveryStep(Action<string> check)
    {
        Hud.Tour.Begin();
        foreach (var (step, isDone, arrange) in new (TourStep, bool, Action)[]
        {
            (TourStep.Turn, false, null), (TourStep.New, false, null), (TourStep.Back, false, null), (TourStep.Back, true, null),
            (TourStep.Hang, false, () => Hud.Panel.Open(DesignPanel.Section.Tree)), (TourStep.Hang, false, () => Hud.Panel.Open(DesignPanel.Section.Ornaments)), (TourStep.Hang, false, () => Hud.Hang.Turn(true)), (TourStep.Hang, true, null),
            (TourStep.Picture, false, () => Hud.Hang.Turn(false)), (TourStep.Picture, false, Hud.OpenPhoto), (TourStep.End, false, Hud.ClosePhoto), (TourStep.End, false, () => Hud.Tour.State.Picture = "x"),
        })
        {
            Hud.Tour.Enter(step); Hud.Tour.State.IsDone = isDone;
            if (step == TourStep.Back) Hud.Tour.State.Before = "";
            arrange?.Invoke();
            await Frames(3);
            string at = $"tour, {step}{(isDone ? " done" : "")}{(Hud.Hang.On ? " hanging" : Hud.Photo != null ? " in the photo mode" : "")}";
            check(at);
            var card = Hud.Tour.Card.GetGlobalRect();
            Check(Hud.Tour.IsShown && Hud.Free.Grow(1).Encloses(card), $"{at}: the card {card} is not in the free part {Hud.Free}");
            if (Hud.Tour.Target is { } target) Check(target.IsVisibleInTree() && new Rect2(Vector2.Zero, Hud.Size).Encloses(target.GetGlobalRect()) && !card.Intersects(target.GetGlobalRect()), $"{at}: what it points at is hidden");
            else Check(step == TourStep.End || !card.HasPoint(Hud.Tour.HandPlace), $"{at}: the card covers the hand");
        }
        Hud.Tour.Stop();
        foreach (var section in Enum.GetValues<DesignPanel.Section>())
        {
            Hud.StartLesson(section);
            for (int i = 0; i <= Lessons.Of(section).Length; i++)
            {
                // the end with everything that can be on it
                if (i == Lessons.Of(section).Length) Hud.Tour.State.Before = Presets.BareTree.Design().ToJson();
                await Frames(4);
                string at = $"lesson, {section} {i + 1}"; check(at);
                var card = Hud.Tour.Card.GetGlobalRect();
                Check(Hud.Tour.IsShown && Hud.Free.Grow(1).Encloses(card), $"{at}: the card {card} is not in the free part {Hud.Free}");
                foreach (var target in Hud.Tour.Targets) Check(target.IsVisibleInTree() && Hud.Panel.Shows(target) && !card.Intersects(target.GetGlobalRect()), $"{at}: what it is about is hidden: {target.GetGlobalRect()}, seen {Hud.Panel.PartOf(target)}, card {card}");
                Hud.Tour.Turn(1);
            }
            Hud.Tour.Stop();
        }
        await Frames(3); check("after the tour");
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
