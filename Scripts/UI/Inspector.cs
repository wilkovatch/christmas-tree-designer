using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>
/// The controls for all the options of one type, made from the attributes on its properties. Bind it to an object to edit
/// that one; the controls stay the same, so nothing the user is dragging is ever made again.
/// </summary>
public partial class Inspector : VBoxContainer
{
    /// <summary>The width that is left for the control beside the name.</summary>
    public const int ControlWidth = 194;
    private const int LeastLabelWidth = 108, MostLabelWidth = 170;

    /// <summary>The width of the names of the options, as wide as the longest one of the language needs.</summary>
    public static int LabelWidth { get; private set; } = LeastLabelWidth;

    public static int RowWidth => LabelWidth + 6 + ControlWidth;

    /// <summary>Measures the names in the current language. Call it before making the panel.</summary>
    public static void Measure(params Type[] types) => LabelWidth = Math.Clamp(
        (int)Math.Ceiling(types.SelectMany(type => DesignRules.OptionsOf(type).Select(o => Skin.WidthOf(T(o.Option.Label, DesignRules.ContextOf(type))))).Max()) + 2 + Caption.ArrowWidth, LeastLabelWidth, MostLabelWidth);

    /// <summary>After an option was changed: its name, and whether the user is done with it (false during a drag).</summary>
    public event Action<string, bool> Edited;
    public Func<IEnumerable<Color>> ColorsInUse { get; init; } = () => [];
    public object Target { get; private set; }
    public IReadOnlyList<OptionRow> Rows => _rows;

    private readonly List<OptionRow> _rows = new();
    private readonly List<(Control Heading, List<OptionRow> Rows)> _groups = new();

    public Inspector(Type type, params string[] except)
    {
        this.Gap(6);
        List<OptionRow> group = null;
        foreach (var (property, option) in DesignRules.OptionsOf(type))
        {
            if (except.Contains(property.Name)) continue;
            if (option.Group != null) { var heading = Skin.Heading(T(option.Group, DesignRules.ContextOf(type))); _groups.Add((heading, group = new())); AddChild(heading); }
            var row = OptionRow.Make(this, property, option);
            _rows.Add(row); group?.Add(row);
            AddChild(row);
        }
    }

    public void Bind(object target)
    {
        // a field being typed in belongs to the object shown until now
        if (IsInsideTree() && GetViewport().GuiGetFocusOwner() is { } focused && IsAncestorOf(focused)) focused.ReleaseFocus();
        Target = target;
        Refresh();
    }

    /// <summary>Shows the values the target has now, and the options that matter for them.</summary>
    public void Refresh()
    {
        if (Target == null) return;
        foreach (var row in _rows)
        {
            row.Visible = DesignRules.IsShown(Target, row.Property);
            row.Caption.IsChanged = TreeDesign.Key(row.Property.GetValue(Target)) != TreeDesign.Key(DesignRules.DefaultOf(Target, row.Property));
            row.Refresh(row.Property.GetValue(Target));
        }
        foreach (var (heading, rows) in _groups) heading.Visible = rows.Any(row => row.Visible);
    }

    public void Set(PropertyInfo property, object value, bool done)
    {
        object before = property.GetValue(Target);
        property.SetValue(Target, value);
        DesignRules.AfterEdit(Target, property.Name, before);
        Refresh();
        Edited?.Invoke(property.Name, done);
    }
}

/// <summary>One option: its name and the control for its type.</summary>
public abstract partial class OptionRow : VBoxContainer
{
    public PropertyInfo Property { get; private set; }
    public Caption Caption { get; private set; }
    protected Inspector Inspector { get; private set; }
    protected OptionAttribute Option { get; private set; }
    /// <summary>The name of the option in the current language.</summary>
    protected string Title { get; private set; }

    public static OptionRow Make(Inspector inspector, PropertyInfo property, OptionAttribute option)
    {
        var type = property.PropertyType;
        OptionRow row = option.IsSeed ? new SeedRow() : type == typeof(float) || type == typeof(int) ? new NumberRow() : type == typeof(bool) ? new SwitchRow() :
            type.IsEnum ? new ChoiceRow() : type == typeof(Color) ? new ColorRow() : type == typeof(List<Color>) ? new PaletteRow() :
            throw new NotSupportedException($"No control for {property.DeclaringType}.{property.Name}");
        row.Inspector = inspector; row.Property = property; row.Option = option;
        string context = DesignRules.ContextOf(property.DeclaringType);
        row.Title = T(option.Label, context);
        row.Caption = new Caption(row.Title, option.Tip == "" ? "" : T(option.Tip, context));
        row.Caption.Reset += () => row.Set(DesignRules.DefaultOf(inspector.Target, property), true);
        row.Build();
        return row;
    }

    protected abstract void Build();
    public abstract void Refresh(object value);
    /// <summary>What a user does with the control, for the tests and for the control itself.</summary>
    public void Set(object value, bool done) => Inspector.Set(Property, value, done);

    protected HBoxContainer Line(params Control[] controls)
    {
        var line = new HBoxContainer { CustomMinimumSize = new(0, 28) };
        foreach (var control in controls) line.AddChild(control);
        AddChild(line);
        return line;
    }
}

public partial class NumberRow : OptionRow
{
    public ValueSlider Slider { get; private set; }
    public NumberField Field { get; private set; }

    protected override void Build()
    {
        Slider = new ValueSlider { Min = Option.Min, Max = Option.Max, Step = Option.Step }.Fill();
        Slider.Moved += (value, done) => Set(Convert(value), done);
        Field = new NumberField(Option, Property.PropertyType == typeof(int)) { TooltipText = F("Type a value from {0} to {1}", NumberField.Format(Option, Option.Min, false), NumberField.Format(Option, Option.Max, false)) };
        Field.Entered += value => Set(Convert(value), true);
        Line(Caption, Slider, Field);
    }

    private object Convert(double value) => Property.PropertyType == typeof(int) ? (object)(int)Math.Round(value) : (float)value; // without (object) both would be float
    public override void Refresh(object value) => Slider.Value = Field.Value = System.Convert.ToDouble(value);
}

public partial class SeedRow : OptionRow
{
    public NumberField Field { get; private set; }
    public Button Dice { get; private set; }

    protected override void Build()
    {
        Field = new NumberField(Option, true) { CustomMinimumSize = new(66, 28) };
        Field.Entered += value => Set((int)value, true);
        Dice = Skin.Button(Skin.InLines(T("Another"), Inspector.ControlWidth - 66 - 6 - 53), "dice", null, T("Try another variation"));
        Dice.Alignment = HorizontalAlignment.Left;
        Dice.Pressed += () => Set(System.Random.Shared.Next(1, 10000), true);
        Line(Caption, Dice.Fill(), Field);
    }

    public override void Refresh(object value) => Field.Value = (int)value;
}

public partial class SwitchRow : OptionRow
{
    public Switch Switch { get; private set; }

    protected override void Build()
    {
        Switch = new Switch();
        Switch.Flipped += on => Set(on, true);
        Line(Caption, Switch);
    }

    public override void Refresh(object value) => Switch.On = (bool)value;
}

/// <summary>An enum: tiles when there are pictures of its values, segments when there are few, otherwise a list.</summary>
public partial class ChoiceRow : OptionRow
{
    private Action<int> _show;
    private Array _values;

    protected override void Build()
    {
        _values = Enum.GetValues(Property.PropertyType);
        var names = _values.Cast<Enum>().Select(T).ToArray();
        if (Icons.Has(Icons.NameOf((Enum)_values.GetValue(0))))
        {
            var tiles = Choices.Tiles(names, _values.Cast<Enum>().Select(Icons.NameOf).ToArray(), Inspector.RowWidth, names.Length % 3 == 0 && names.Length < 12 ? 3 : 4).Fill();
            tiles.Picked += Pick;
            _show = i => tiles.Index = i;
            AddChild(tiles);
            // the pictures speak for themselves: the caption is not shown
            Caption.Hide(); AddChild(Caption);
        }
        else if (names.Length <= 3 && names.All(n => Skin.WidthOf(n, 13) < Inspector.ControlWidth / names.Length - 12))
        {
            var segments = new Choices(names, null, names.Length).Fill();
            segments.Picked += Pick;
            _show = i => segments.Index = i;
            var back = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter }.Fill();
            back.AddThemeStyleboxOverride("panel", Skin.Box(Skin.Field, 9, 2, 2));
            back.AddChild(segments);
            Line(Caption, back);
        }
        else
        {
            var list = new Dropdown(names);
            list.Picked += Pick;
            _show = i => list.Index = i;
            Line(Caption, list);
        }
    }

    private void Pick(int i) => Set(_values.GetValue(i), true);
    public override void Refresh(object value) => _show(Array.IndexOf(_values, value));
}

public partial class ColorRow : OptionRow
{
    private Color _color;
    private Control _swatch;
    private Label _hex;
    private bool _hover;

    protected override void Build()
    {
        _swatch = new Control { CustomMinimumSize = new(62, 26), MouseDefaultCursorShape = CursorShape.PointingHand, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _swatch.Draw += () => Skin.Box(_color, 8, border: _hover ? Skin.GoldBright : new Color(1, 1, 1, 0.25f)).Draw(_swatch.GetCanvasItem(), new Rect2(Vector2.Zero, _swatch.Size));
        _swatch.MouseEntered += () => { _hover = true; _swatch.QueueRedraw(); };
        _swatch.MouseExited += () => { _hover = false; _swatch.QueueRedraw(); };
        _swatch.GuiInput += input => { if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) { Open(); _swatch.AcceptEvent(); } };
        _hex = Skin.Label("", 13, Skin.Dim);
        Line(Caption, _swatch, _hex);
    }

    public void Open()
    {
        var pane = new ColorPane(_color, Inspector.ColorsInUse(), Title);
        pane.Changed += (color, done) => Set(color, done);
        Overlay.Of(this).ShowPopover(_swatch, pane, 14, true);
    }

    public override void Refresh(object value) { _color = (Color)value; _hex.Text = "#" + _color.ToHtml(false); _swatch.QueueRedraw(); }
}

public partial class PaletteRow : OptionRow
{
    public PaletteEditor Editor { get; private set; }
    private Button _palettes;

    protected override void Build()
    {
        _palettes = Skin.Button(T("Palettes"), "palette", Skin.Ghost, T("Colors that go together"));
        _palettes.Pressed += OpenPalettes;
        Line(Caption, new Control().Fill(), _palettes);
        Editor = new PaletteEditor { ColorsInUse = () => Inspector.ColorsInUse() };
        Editor.Changed += (colors, done) => Set(colors, done);
        AddChild(Editor);
    }

    public void OpenPalettes()
    {
        var overlay = Overlay.Of(this);
        // the names on the left and the colours on the right
        float width = Palettes.All.Max(palette => Skin.WidthOf(palette.Title) + palette.Hex.Length * 18) + 34;
        var list = new VBoxContainer { CustomMinimumSize = new(Math.Max(width, 290), 0) }.Gap(1);
        foreach (var palette in Palettes.All)
        {
            var item = Skin.Button(palette.Title, null, Skin.Item);
            item.Alignment = HorizontalAlignment.Left; item.CustomMinimumSize = new(0, 32);
            item.Draw += () =>
            {
                var colors = palette.Colors;
                for (int i = 0; i < colors.Count; i++) ChipGrid.Paint(item, new(item.Size.X - 16 - (colors.Count - 1 - i) * 18, item.Size.Y / 2), 9, colors[i]);
            };
            item.Pressed += () => { overlay.CloseTop(); Set(palette.Colors, true); };
            list.AddChild(item);
        }
        overlay.ShowPopover(_palettes, list, 8, true);
    }

    public override void Refresh(object value) => Editor.Colors = (List<Color>)value;
}
