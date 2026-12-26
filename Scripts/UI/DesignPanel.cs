using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>The panel on the left: a rail of sections, and the options of the one that is open. Closed, only the rail stays.</summary>
public partial class DesignPanel : Glass
{
    public enum Section { Tree, Ornaments, Lights, Garlands, Topper, Base, Scene }

    public const float ClosedWidth = 82;
    /// <summary>What the rail and the options take, with the names as wide as the language needs.</summary>
    public static float OpenWidth => 308 + Inspector.LabelWidth;

    public Section Current { get; private set; }
    public bool IsOpen { get; private set; } = true;
    /// <summary>After it was opened or closed.</summary>
    public event Action Toggled;

    private readonly Session _session;
    private readonly HangTool _hang;
    private readonly Control _body;
    private readonly LineEdit _name;
    private readonly Label _unsaved;
    private readonly ScrollContainer _scroll;
    private readonly VBoxContainer _pages = new VBoxContainer().Fill();
    private readonly Dictionary<Section, Button> _tabs = new();
    private readonly Dictionary<Section, Control> _page = new();
    private readonly Dictionary<Section, Inspector> _inspectors = new();
    private readonly Dictionary<Section, LayerSection> _layers = new();
    private readonly Dictionary<Section, Func<TreeDesign, object>> _partOf = new();
    private readonly Button _hangButton, _removeAll, _toggle;
    private readonly Inspector _brush;
    /// <summary>The options of the ornaments hung by hand.</summary>
    public Inspector Brush => _brush;
    private readonly Control _hangOptions;
    private readonly Label _hangCount;

    public DesignPanel(Session session, HangTool hang) : base(8, 18)
    {
        _session = session; _hang = hang;
        Inspector.Measure(typeof(TreeOptions), typeof(OrnamentLayer), typeof(LightString), typeof(Garland), typeof(TopperOptions), typeof(BaseOptions), typeof(SceneOptions), typeof(PhotoOptions), typeof(ModelOptions));
        var columns = new HBoxContainer().Gap(8);
        AddChild(columns);

        // the rail
        var rail = new VBoxContainer { CustomMinimumSize = new(ClosedWidth - 16, 0) }.Gap(3);
        columns.AddChild(rail);
        foreach (var section in Enum.GetValues<Section>())
        {
            // on two lines rather than in tiny letters
            var tab = Skin.Button(Skin.InLines(T(section), ClosedWidth - 16, 10), section.ToString().ToLowerInvariant(), Skin.Rail);
            tab.AddThemeFontSizeOverride("font_size", Skin.SizeToFit([tab.Text], ClosedWidth - 16, 11, 9));
            tab.ToggleMode = true; tab.CustomMinimumSize = new(0, Skin.LinesOf(tab.Text) > 1 ? 72 : 60);
            tab.IconAlignment = HorizontalAlignment.Center; tab.VerticalIconAlignment = VerticalAlignment.Top;
            tab.Pressed += () => { Open(section); if (!IsOpen) Toggle(); };
            _tabs[section] = tab;
            rail.AddChild(tab);
        }
        rail.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        _toggle = Skin.IconButton("collapse", "");
        _toggle.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        _toggle.Pressed += Toggle;
        rail.AddChild(_toggle);

        // the open section
        var body = new VBoxContainer().Gap(4).Fill();
        columns.AddChild(_body = body);
        var top = new HBoxContainer { CustomMinimumSize = new(0, 44) }.Gap(4);
        _name = new LineEdit { MaxLength = 60, TooltipText = T("The name of this design: click to change it"), ContextMenuEnabled = false }.Fill();
        _name.AddThemeFontOverride("font", Skin.Serif); _name.AddThemeFontSizeOverride("font_size", 20);
        _name.AddThemeColorOverride("font_color", Skin.GoldBright);
        _name.AddThemeStyleboxOverride("normal", Skin.Box(Colors.Transparent, 8, 6, 3));
        _name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _name.TextSubmitted += _ => _name.ReleaseFocus();
        _name.FocusExited += Rename;
        _name.GuiInput += input => { if (input is InputEventKey { Pressed: true, Keycode: Key.Escape }) { _name.Text = _session.Design.Name; _name.ReleaseFocus(); _name.AcceptEvent(); } };
        top.AddChild(_name);
        top.AddChild(_unsaved = Skin.Label(T("not saved") + "  ", 12, Skin.Dim));
        body.AddChild(top);
        body.AddChild(new ColorRect { Color = Skin.Line, CustomMinimumSize = new(0, 1) });
        _scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        body.AddChild(_scroll);
        var margin = new MarginContainer().Fill();
        margin.AddThemeConstantOverride("margin_right", 8); margin.AddThemeConstantOverride("margin_left", 4); margin.AddThemeConstantOverride("margin_top", 8); margin.AddThemeConstantOverride("margin_bottom", 14);
        margin.AddChild(_pages);
        _scroll.AddChild(margin);

        AddOptions(Section.Tree, typeof(TreeOptions), d => d.Tree, d => d.Tree = new());
        AddOptions(Section.Topper, typeof(TopperOptions), d => d.Topper, d => d.Topper = new());
        AddOptions(Section.Base, typeof(BaseOptions), d => d.Base, d => d.Base = new());
        AddOptions(Section.Scene, typeof(SceneOptions), d => d.Scene, d => d.Scene = new());

        // hanging by hand, above the sets of ornaments
        var hanging = new VBoxContainer().Gap(8);
        _hangButton = Skin.Button(T("Hang by hand"), "hang", null, T("Put single ornaments where you want them"));
        _hangButton.ToggleMode = true; _hangButton.Alignment = HorizontalAlignment.Left; _hangButton.CustomMinimumSize = new(0, 38);
        _hangButton.Toggled += on => _hang.Turn(on);
        // a double-click would turn it on and off again
        _hangButton.GuiInput += input => { if (input is InputEventMouseButton { DoubleClick: true }) _hangButton.AcceptEvent(); };
        hanging.AddChild(_hangButton);
        _hangOptions = new VBoxContainer().Gap(8);
        _brush = new Inspector(typeof(HangBrush)) { ColorsInUse = () => DesignRules.ColorsOf(_session.Design) };
        _brush.Bind(_hang.Brush);
        _hangOptions.AddChild(_brush);
        var row = new HBoxContainer { CustomMinimumSize = new(0, 34) };
        row.AddChild(_hangCount = Skin.Label("", 13, Skin.Muted).Fill());
        _hangCount.AutowrapMode = TextServer.AutowrapMode.WordSmart; _hangCount.MaxLinesVisible = 2; _hangCount.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_removeAll = Skin.Button(T("Remove all"), "trash", Skin.Ghost));
        _removeAll.Pressed += _hang.RemoveAll;
        _hangOptions.AddChild(row);
        hanging.AddChild(_hangOptions);
        _hang.Switched += Refresh;

        string[] ornamentColors = ["c3141f", "d9a93f", "f3e8cf", "1f6b4a", "3d6fa8", "8d1258"], lightColors = ["ffbf69", "ff4a2e", "9cc4ff", "ffffff"], garlandColors = ["d9a441", "c3141f", "dfe4ea"];
        AddLayers(Section.Ornaments, typeof(OrnamentLayer), d => d.Ornaments, n => new OrnamentLayer { Colors = [new(ornamentColors[n % ornamentColors.Length])], Seed = n + 1 }, T("Add ornaments"), T("The tree is bare. Add a set of ornaments, or hang them one by one."), hanging);
        AddLayers(Section.Lights, typeof(LightString), d => d.Lights, n => new LightString { Colors = [new(lightColors[n % lightColors.Length])], Seed = n + 1 }, T("Add lights"), T("No lights yet."));
        AddLayers(Section.Garlands, typeof(Garland), d => d.Garlands, n => new Garland { Colors = [new(garlandColors[n % garlandColors.Length])], Phase = n * 75 % 360 }, T("Add a garland"), T("No garlands yet."));

        // another design brings its own name, even while the old one is being edited
        session.Listen(this, replaced => { if (replaced) _name.Text = _session.Design.Name; Refresh(); });
        Open(Section.Tree);
    }

    private void AddOptions(Section section, Type type, Func<TreeDesign, object> partOf, Action<TreeDesign> reset)
    {
        var page = new VBoxContainer().Gap(12);
        var inspector = new Inspector(type) { ColorsInUse = () => DesignRules.ColorsOf(_session.Design) };
        inspector.Edited += (name, done) => { _session.Edited($"{section}.{name}"); if (done) _session.EndStep(); };
        page.AddChild(inspector);
        var button = Skin.Button(T("Reset this section"), "reset", Skin.Ghost);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        button.Modulate = new(1, 1, 1, 0.75f);
        button.Pressed += () => { reset(_session.Design); _session.Edited(); };
        page.AddChild(button);
        _inspectors[section] = inspector;
        _partOf[section] = partOf;
        _page[section] = page;
        _pages.AddChild(page);
    }

    private void AddLayers(Section section, Type type, Func<TreeDesign, System.Collections.IList> listOf, Func<int, object> make, string add, string empty, Control before = null)
    {
        var page = new VBoxContainer().Gap(10);
        if (before != null) page.AddChild(before);
        var layers = new LayerSection(_session, type, listOf, make, add, empty);
        page.AddChild(layers);
        _layers[section] = layers;
        _page[section] = page;
        _pages.AddChild(page);
    }

    public void Open(Section section)
    {
        if (section != Section.Ornaments) _hang.Turn(false);
        if (section != Current) _scroll.ScrollVertical = 0;
        Current = section;
        foreach (var (key, tab) in _tabs) tab.SetPressedNoSignal(key == section);
        foreach (var (key, page) in _page) page.Visible = key == section;
        Refresh();
    }

    public Button TabOf(Section section) => _tabs[section];
    public Button HangButton => _hangButton;
    /// <summary>Whether something is not scrolled away; it does not have to be one of the options.</summary>
    public bool Shows(Control control) => PartOf(control).Size.Y >= Math.Min(control.GetGlobalRect().Size.Y, _scroll.GetGlobalRect().Size.Y * 0.8f) - 1;
    /// <summary>The part of something that is not scrolled away: a long list has more than fits.</summary>
    public Rect2 PartOf(Control control) => _scroll.IsAncestorOf(control) ? control.GetGlobalRect().Intersection(_scroll.GetGlobalRect()) : control.GetGlobalRect();
    /// <summary>Scrolls to something among the options.</summary>
    public void Reveal(Control control) { if (_scroll.IsAncestorOf(control) && !Shows(control)) _scroll.EnsureControlVisible(control); }
    public LayerSection LayersOf(Section section) => _layers.GetValueOrDefault(section);
    public Inspector InspectorOf(Section section) => _inspectors.TryGetValue(section, out var inspector) ? inspector : _layers[section].Inspector;

    public void ScrollTo(int y) => _scroll.ScrollVertical = y;
    public int Scrolled => _scroll.ScrollVertical;

    public void Toggle()
    {
        IsOpen = !IsOpen;
        _body.Visible = IsOpen;
        Refresh();
        Toggled?.Invoke();
    }

    private void Rename()
    {
        string name = _name.Text.Trim();
        if (name != "") _session.Design.Name = name;
        _session.Edited();
        Refresh();
    }

    // only the section that shows is brought up to date; the others are when they open
    private void Refresh()
    {
        _toggle.Icon = Icons.Get(IsOpen ? "collapse" : "expand"); _toggle.TooltipText = Tip(IsOpen ? T("Close the panel") : T("Open the panel"), "Tab");
        if (!_name.HasFocus()) _name.Text = _session.Design.Name;
        _unsaved.Visible = _session.IsDirty;
        if (!IsOpen) return;
        if (_layers.TryGetValue(Current, out var layers)) layers.Refresh();
        else
        {
            var part = _partOf[Current](_session.Design);
            if (_inspectors[Current].Target != part) _inspectors[Current].Bind(part); else _inspectors[Current].Refresh();
        }
        if (Current != Section.Ornaments) return;
        layers.Visible = !_hang.On; _hangOptions.Visible = _hang.On;
        _brush.Refresh();
        _hangButton.SetPressedNoSignal(_hang.On);
        int count = _session.Design.Placed.Count;
        _hangButton.Text = _hang.On ? T("Done hanging") : count > 0 ? $"{T("Hang by hand")} ({count})" : T("Hang by hand");
        _hangButton.Icon = Icons.Get(_hang.On ? "check" : "hang");
        _hangCount.Text = Skin.InLines(count == 0 ? T("None hung by hand yet") : F("Hung by hand: {0}", count), Inspector.RowWidth - 6 - _removeAll.GetCombinedMinimumSize().X, 13);
        _removeAll.Disabled = count == 0;
    }
}
