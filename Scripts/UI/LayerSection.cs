using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>A list of layers (ornaments, lights or garlands) as cards, and the options of the one that is selected.</summary>
public partial class LayerSection : VBoxContainer
{
    public Inspector Inspector { get; }
    public int Selected { get; private set; }

    /// <summary>The list, and the button under it.</summary>
    public Control Cards => _cards;
    public Button AddButton => _add;

    private readonly Session _session;
    private readonly Func<TreeDesign, IList> _listOf;
    private readonly VBoxContainer _cards = new VBoxContainer().Gap(5);
    private readonly Control _options;
    private readonly Label _title, _empty;
    private readonly Button _add, _up, _down, _copy;

    public LayerSection(Session session, Type type, Func<TreeDesign, IList> listOf, Func<int, object> make, string addText, string emptyText)
    {
        _session = session; _listOf = listOf;
        this.Gap(8);
        AddChild(_empty = Skin.Label(emptyText, 14, Skin.Muted));
        _empty.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(_cards);
        _add = Skin.Button(addText, "plus");
        _add.Alignment = HorizontalAlignment.Left; _add.CustomMinimumSize = new(0, 34);
        _add.Pressed += () => { List.Add(make(List.Count)); Selected = List.Count - 1; _session.Edited(); };
        AddChild(_add);

        var options = new VBoxContainer().Gap(6);
        var bar = new HBoxContainer { CustomMinimumSize = new(0, 34) }.Gap(1);
        bar.AddChild(_title = Skin.Label("", 15, Skin.GoldBright, Skin.Bold).Fill());
        _title.AddThemeConstantOverride("line_spacing", -3);
        _title.ClipText = true; _title.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        bar.AddChild(_up = Tool("up", T("Move up"), () => Move(-1)));
        bar.AddChild(_down = Tool("down", T("Move down"), () => Move(1)));
        bar.AddChild(_copy = Tool("duplicate", T("Duplicate"), Duplicate));
        bar.AddChild(Tool("trash", T("Delete"), () => Remove(Selected)));
        options.AddChild(bar);
        Inspector = new Inspector(type, "Enabled") { ColorsInUse = () => DesignRules.ColorsOf(session.Design) };
        Inspector.Edited += (name, done) => { session.Edited($"{type.Name}.{name}"); if (done) session.EndStep(); };
        options.AddChild(Inspector);
        AddChild(_options = options);

        static Button Tool(string icon, string tip, Action act) { var button = Skin.IconButton(icon, tip, 30); button.Pressed += act; return button; }
    }

    private IList List => _listOf(_session.Design);

    public void Select(int index) { Selected = index; Refresh(); }

    private void Move(int by)
    {
        int to = Selected + by;
        if (to < 0 || to >= List.Count) return;
        var layer = List[Selected];
        List.RemoveAt(Selected); List.Insert(to, layer);
        Selected = to;
        _session.Edited();
        Refresh();
    }

    private void Duplicate()
    {
        object copy = List[Selected] switch { OrnamentLayer o => TreeDesign.CloneOf(o), LightString l => TreeDesign.CloneOf(l), Garland g => TreeDesign.CloneOf(g), var other => throw new NotSupportedException(other.GetType().Name) };
        if (copy.GetType().GetProperty("Seed") is { } seed) seed.SetValue(copy, (int)seed.GetValue(copy) + 1);
        List.Insert(++Selected, copy);
        _session.Edited();
    }

    private void Remove(int index)
    {
        List.RemoveAt(index);
        if (Selected >= index && Selected > 0) Selected--;
        _session.Edited();
    }

    public void Refresh()
    {
        var list = List;
        Selected = Math.Clamp(Selected, 0, Math.Max(list.Count - 1, 0));
        while (_cards.GetChildCount() > list.Count) { var last = _cards.GetChild(-1); _cards.RemoveChild(last); last.QueueFree(); }
        while (_cards.GetChildCount() < list.Count)
        {
            var card = new LayerCard();
            card.Pressed += () => Select(card.GetIndex());
            card.EyePressed += () => { Flip(List[card.GetIndex()]); _session.Edited(); };
            _cards.AddChild(card);
        }
        for (int i = 0; i < list.Count; i++) ((LayerCard)_cards.GetChild(i)).Show(list[i], i == Selected);
        bool full = list.Count >= TreeDesign.MaxLayers;
        _empty.Visible = list.Count == 0; _cards.Visible = _options.Visible = list.Count > 0;
        _add.Disabled = _copy.Disabled = full;
        _add.TooltipText = full ? F("There can be {0} sets", TreeDesign.MaxLayers) : "";
        if (list.Count == 0) return;
        _title.Text = TitleIn(list[Selected], Inspector.RowWidth - 4 * 33, 15, Skin.Bold);
        _up.Disabled = Selected == 0; _down.Disabled = Selected == list.Count - 1;
        if (Inspector.Target != list[Selected]) Inspector.Bind(list[Selected]); else Inspector.Refresh();
    }

    /// <summary>
    /// The title of a set in one or two lines, as many as it takes with any number: otherwise the panel would jump while the
    /// number is dragged.
    /// </summary>
    public static string TitleIn(object layer, float width, int size = 14, Font font = null)
    {
        string title = DesignRules.TitleOf(layer);
        int number = title.LastIndexOf('×');
        if (number < 0) return Skin.InLines(title, width, size, font);
        string widest = Skin.InLines(title[..number] + "× 888", width, size, font);
        return widest[..widest.LastIndexOf('×')] + title[number..];
    }

    public static bool IsOn(object layer) => (bool)layer.GetType().GetProperty("Enabled").GetValue(layer);
    private static void Flip(object layer) => layer.GetType().GetProperty("Enabled").SetValue(layer, !IsOn(layer));
}

/// <summary>One layer in the list: what it is, its colours, and an eye to hide it.</summary>
public partial class LayerCard : Button
{
    public event Action EyePressed;

    private readonly TextureRect _icon;
    private readonly Control _chips;
    private readonly Label _title, _detail;
    private readonly Button _eye;
    private List<Color> _colors = new();

    public LayerCard()
    {
        ThemeTypeVariation = Skin.Card; ToggleMode = true; FocusMode = FocusModeEnum.None; CustomMinimumSize = new(0, 48);
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore }.Gap(10);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        row.OffsetLeft = 11; row.OffsetRight = -6;
        AddChild(row);
        row.AddChild(_icon = new TextureRect { CustomMinimumSize = new(26, 26), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore });
        var text = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore }.Gap(-2).Fill();
        text.AddChild(_title = Skin.Label("")); text.AddChild(_detail = Skin.Label("", 12, Skin.Muted));
        foreach (var label in new[] { _title, _detail }) { label.AddThemeConstantOverride("line_spacing", -3); label.ClipText = true; label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; }
        row.AddChild(text);
        _chips = new Control { CustomMinimumSize = new(50, 0), MouseFilter = MouseFilterEnum.Ignore };
        _chips.Draw += () =>
        {
            int count = Math.Min(_colors.Count, 5);
            for (int i = count - 1; i >= 0; i--) ChipGrid.Paint(_chips, new(_chips.Size.X - 9 - (count - 1 - i) * 9, _chips.Size.Y / 2), 7.5f, _colors[i]);
        };
        row.AddChild(_chips);
        row.AddChild(_eye = Skin.IconButton("eye", "", 28));
        _eye.Pressed += () => EyePressed?.Invoke();
    }

    public void Show(object layer, bool selected)
    {
        SetPressedNoSignal(selected);
        bool on = LayerSection.IsOn(layer);
        _colors = DesignRules.ColorsOf(layer);
        _icon.Texture = Icons.Get(Icons.NameOf(DesignRules.KindOf(layer)));
        // the picture in the layer's colour, light enough to be seen
        var tint = _colors[0];
        while (tint.Luminance < 0.22f) tint = tint.Lightened(0.15f);
        _icon.Modulate = tint;
        // all but the margins, the picture, the colours, the eye and the gaps between them
        float room = Inspector.RowWidth - 11 - 6 - 26 - 50 - 32 - 3 * 10;
        _title.Text = LayerSection.TitleIn(layer, room); _detail.Text = Skin.InLines(DesignRules.DetailOf(layer), room, 12);
        CustomMinimumSize = new(0, 48 + 16 * (Skin.LinesOf(_title.Text) + Skin.LinesOf(_detail.Text) - 2));
        _eye.Icon = Icons.Get(on ? "eye" : "eye-off"); _eye.TooltipText = on ? T("Hide") : T("Show", "layer");
        foreach (var part in new CanvasItem[] { _title, _detail, _chips, _icon }) part.SelfModulate = new(1, 1, 1, on ? 1 : 0.4f);
        _chips.QueueRedraw();
    }
}
