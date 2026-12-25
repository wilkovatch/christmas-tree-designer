using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>A slider for a range of numbers. While it is dragged it reports changes that are not final.</summary>
public partial class ValueSlider : Control
{
    public double Min, Max = 1, Step = 0.01;
    /// <summary>The new value, and whether the user is done with it (the end of a drag is always reported).</summary>
    public event Action<double, bool> Moved;
    public bool Dragging { get; private set; }

    private const float Knob = 7;
    private double _value;
    private bool _hover;

    public ValueSlider() { CustomMinimumSize = new(60, 24); MouseDefaultCursorShape = CursorShape.PointingHand; }

    public double Value { get => _value; set { if (_value == value) return; _value = value; QueueRedraw(); } }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseEnter) { _hover = true; QueueRedraw(); }
        else if (what == NotificationMouseExit) { _hover = false; QueueRedraw(); }
        else if (what == NotificationVisibilityChanged && Dragging && !IsVisibleInTree()) End();
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            if (button.Pressed) { Dragging = true; MoveTo(button.Position.X); }
            else if (Dragging) End();
            AcceptEvent();
        }
        else if (input is InputEventMouseMotion motion && Dragging) { MoveTo(motion.Position.X); AcceptEvent(); }
    }

    private void End() { Dragging = false; QueueRedraw(); Moved?.Invoke(_value, true); }

    private void MoveTo(float x)
    {
        double share = Mathf.Clamp((x - Knob) / Math.Max(Size.X - 2 * Knob, 1), 0, 1);
        double value = Math.Clamp(Math.Round((Min + share * (Max - Min)) / Step) * Step, Min, Max);
        QueueRedraw();
        if (value == _value) return;
        _value = value;
        Moved?.Invoke(value, false);
    }

    private float X(double value) => Knob + (float)Math.Clamp((value - Min) / Math.Max(Max - Min, 1e-9), 0, 1) * (Size.X - 2 * Knob);

    public override void _Draw()
    {
        float y = Mathf.Round(Size.Y / 2), at = X(_value), zero = X(Math.Clamp(0, Min, Max));
        bool lit = _hover || Dragging;
        Skin.Box(new(1, 0.95f, 0.85f, 0.15f), 2).Draw(GetCanvasItem(), new Rect2(Knob, y - 2, Size.X - 2 * Knob, 4));
        if (Min < 0 && Max > 0) DrawRect(new Rect2(zero - 0.75f, y - 5, 1.5f, 10), new(1, 0.95f, 0.85f, 0.3f));
        float left = Math.Min(at, zero), right = Math.Max(at, zero);
        if (right - left > 1) Skin.Box(lit ? Skin.GoldBright : Skin.Gold, 2).Draw(GetCanvasItem(), new Rect2(left, y - 2, right - left, 4));
        if (lit) DrawCircle(new(at, y), Knob + 4, new(Skin.Gold, 0.22f), true, -1, true);
        DrawCircle(new(at, y), Knob, lit ? new Color("fff4dc") : new Color("f0dcb4"), true, -1, true);
    }
}

/// <summary>Shows a number with its unit; click it to type another one (the unit may be typed too, and a comma for the point).</summary>
public partial class NumberField : LineEdit
{
    public event Action<double> Entered;

    private readonly OptionAttribute _option;
    private readonly bool _whole;
    private double _value = double.NaN;

    public NumberField(OptionAttribute option, bool whole)
    {
        _option = option; _whole = whole;
        Alignment = HorizontalAlignment.Right;
        CustomMinimumSize = new(66, 26); SizeFlagsVertical = SizeFlags.ShrinkCenter;
        AddThemeFontSizeOverride("font_size", 13);
        ContextMenuEnabled = false; SelectAllOnFocus = true;
        FocusEntered += () => { Text = Number(_option, _value, _whole); SelectAll(); };
        FocusExited += Commit;
        TextSubmitted += _ => ReleaseFocus();
    }

    public double Value { get => _value; set { _value = value; if (!HasFocus()) Text = Format(_option, value, _whole); } }

    public override void _GuiInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Keycode: Key.Escape }) return;
        Text = "";
        ReleaseFocus();
        AcceptEvent();
    }

    private void Commit()
    {
        if (TryParse(_option, Text, _whole, out double value) && Number(_option, value, _whole) != Number(_option, _value, _whole)) { _value = value; Entered?.Invoke(value); }
        Text = Format(_option, _value, _whole);
    }

    public static string Number(OptionAttribute option, double value, bool whole)
    {
        double scale = option.Unit == "%" ? 100 : 1, step = option.Step * scale;
        int digits = whole || option.IsSeed || step >= 1 ? 0 : step >= 0.1 ? 1 : 2;
        return Math.Round(value * scale, digits, MidpointRounding.AwayFromZero).ToString("0.##", Culture);
    }

    public static string Format(OptionAttribute option, double value, bool whole)
    {
        // "40%" in English, "40 %" in French
        bool apart = option.Unit == "%" ? Culture != CultureInfo.InvariantCulture && Culture.NumberFormat.PercentPositivePattern == 0 : option.Unit is not ("°" or "×" or "");
        string gap = apart ? "\u00a0" : "";
        return Number(option, value, whole) + gap + option.Unit;
    }

    /// <summary>Letters, digits and signs as wide as a Japanese or Chinese character, which their input methods type, as usual ones.</summary>
    public static string Narrow(string text) => string.Concat(text.Select(c => c switch { '。' or '、' or '｡' or '､' => '.', 'ー' or '−' => '-', >= '！' and <= '～' => (char)(c - '！' + '!'), _ => c }));

    public static bool TryParse(OptionAttribute option, string text, bool whole, out double value)
    {
        text = Narrow(text).Trim().Replace(',', '.').ToLowerInvariant();
        double scale = option.Unit == "%" ? 0.01 : 1;
        if (option.Unit == "m" && text.EndsWith("cm")) scale = 0.01;
        int end = 0;
        while (end < text.Length && (char.IsAsciiDigit(text[end]) || text[end] is '.' or '-' or '+')) end++;
        if (!double.TryParse(text[..end], NumberStyles.Float, CultureInfo.InvariantCulture, out value) || !double.IsFinite(value)) return false;
        value *= scale;
        if (option.IsSeed) value = Math.Clamp(value, 0, 999999); else value = Math.Clamp(value, option.Min, option.Max);
        if (whole) value = Math.Round(value);
        return true;
    }
}

/// <summary>An on/off switch.</summary>
public partial class Switch : Control
{
    public event Action<bool> Flipped;

    private bool _on, _hover;
    private float _at;

    public Switch() { CustomMinimumSize = new(38, 22); SizeFlagsVertical = SizeFlags.ShrinkCenter; MouseDefaultCursorShape = CursorShape.PointingHand; }

    public bool On { get => _on; set { if (_on == value) return; _on = value; SetProcess(true); } }

    public override void _Ready() { _at = _on ? 1 : 0; SetProcess(false); }

    public override void _Process(double delta)
    {
        _at = Mathf.MoveToward(_at, _on ? 1 : 0, (float)delta * 8);
        QueueRedraw();
        if (_at == (_on ? 1 : 0)) SetProcess(false);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseEnter) { _hover = true; QueueRedraw(); }
        else if (what == NotificationMouseExit) { _hover = false; QueueRedraw(); }
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
        On = !On;
        Flipped?.Invoke(On);
        AcceptEvent();
    }

    public override void _Draw()
    {
        var track = new Color(1, 0.95f, 0.85f, _hover ? 0.24f : 0.16f).Lerp(_hover ? Skin.GoldBright : Skin.Gold, _at);
        Skin.Box(track, 11).Draw(GetCanvasItem(), new Rect2(0, Size.Y / 2 - 11, 38, 22));
        DrawCircle(new(11 + 16 * _at, Size.Y / 2), 8, new Color("d9d2c4").Lerp(new Color("2a1e0c"), _at), true, -1, true);
    }
}

/// <summary>The name of an option. A double click, or the arrow that shows when it has another value than usual, resets it.</summary>
public partial class Caption : Label
{
    public event Action Reset;
    public bool IsChanged { get; set; }
    private bool _hover;

    public Caption(string text, string tip)
    {
        Text = Skin.InLines(text, Inspector.LabelWidth - ArrowWidth); AddThemeConstantOverride("line_spacing", -2); TooltipText = (tip == "" ? "" : tip + "\n") + T("Double-click to reset");
        CustomMinimumSize = new(Inspector.LabelWidth, 26); VerticalAlignment = VerticalAlignment.Center;
        MouseFilter = MouseFilterEnum.Pass;
        AddThemeColorOverride("font_color", new Color(Skin.Text, 0.88f));
    }

    public override void _Notification(int what)
    {
        if (what == NotificationMouseEnter) { _hover = true; QueueRedraw(); }
        else if (what == NotificationMouseExit) { _hover = false; QueueRedraw(); }
    }

    public const int ArrowWidth = 16;
    private Rect2 Arrow => new(Size.X - ArrowWidth, Size.Y / 2 - 7, 14, 14);

    public override void _GuiInput(InputEvent input)
    {
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button) return;
        if (IsChanged && (button.DoubleClick || Arrow.Grow(4).HasPoint(button.Position))) { Reset?.Invoke(); QueueRedraw(); }
        AcceptEvent();
    }

    public override void _Draw() { if (_hover && IsChanged) DrawTextureRect(Icons.Get("reset"), Arrow, false, Skin.Gold); }
}

/// <summary>Shows one of the values of an enum; a click opens the list of all.</summary>
public partial class Dropdown : Button
{
    public event Action<int> Picked;
    public IReadOnlyList<string> Names => _names;
    private readonly string[] _names;
    private int _index = -1;
    /// <summary>The room for a name beside the arrow.</summary>
    public const int TextWidth = Inspector.ControlWidth - 46;

    public Dropdown(string[] names)
    {
        _names = names.Select(name => Skin.InLines(name, TextWidth)).ToArray();
        FocusMode = FocusModeEnum.None; Alignment = HorizontalAlignment.Left; CustomMinimumSize = new(0, _names.Any(name => Skin.LinesOf(name) > 1) ? Mathf.Ceil(2 * Skin.Regular.GetHeight(14)) + 14 : 28); SizeFlagsVertical = SizeFlags.ShrinkCenter;
        Icon = Icons.Get("chevron-down"); IconAlignment = HorizontalAlignment.Right;
        AddThemeConstantOverride("icon_max_width", 14);
        this.Fill();
        Pressed += Open;
    }

    public int Index { get => _index; set { if (_index == value) return; _index = value; Text = _names[value]; } }

    private void Open()
    {
        var overlay = Overlay.Of(this);
        var list = new VBoxContainer { CustomMinimumSize = new(Size.X - 12, 0) }.Gap(1);
        for (int i = 0; i < _names.Length; i++)
        {
            int index = i;
            var item = Skin.Button(_names[i], null, Skin.Item);
            item.Alignment = HorizontalAlignment.Left; item.CustomMinimumSize = new(0, 28);
            item.ToggleMode = true; item.SetPressedNoSignal(i == _index);
            item.Pressed += () => { overlay.CloseTop(); if (index == _index) return; Index = index; Picked?.Invoke(index); };
            list.AddChild(item);
        }
        overlay.ShowPopover(this, list, 6);
    }
}

/// <summary>A few buttons of which one is down: small segments in a row, or tiles with pictures.</summary>
public partial class Choices : GridContainer
{
    public event Action<int> Picked;
    private readonly List<Button> _buttons = new();

    private const int TileGap = 6, TileHeight = 58, LineHeight = 15, SmallestText = 10, ReadableText = 11;

    /// <summary>Tiles with pictures in a width, in fewer columns than wanted when the names are long. Names that are still too long take two lines.</summary>
    public static Choices Tiles(string[] names, string[] icons, float width, int columns)
    {
        if (columns > 3 && names.Any(name => Skin.WidthOf(name, ReadableText) > TileWidth(width, columns))) columns = 3;
        var tiles = new Choices(names, icons, columns);
        // each as large as it can be: one long name does not make the others small
        for (int i = 0; i < names.Length; i++)
        {
            var tile = tiles._buttons[i];
            tile.Text = Skin.InLines(names[i], TileWidth(width, columns), ReadableText);
            tile.AddThemeFontSizeOverride("font_size", Skin.SizeToFit([tile.Text], TileWidth(width, columns), 12, SmallestText));
            tile.CustomMinimumSize = new(0, TileHeight + (Skin.LinesOf(tile.Text) - 1) * LineHeight);
        }
        return tiles;
    }

    private static float TileWidth(float width, int columns) => (width - (columns - 1) * TileGap) / columns - 6;

    /// <summary>Tiles when icons are given.</summary>
    public Choices(string[] names, string[] icons, int columns)
    {
        Columns = columns;
        AddThemeConstantOverride("h_separation", icons == null ? 2 : TileGap); AddThemeConstantOverride("v_separation", TileGap);
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var button = Skin.Button(names[i], icons?[i], icons == null ? Skin.Segment : Skin.Tile).Fill();
            button.ToggleMode = true; button.ClipText = true;
            button.CustomMinimumSize = new(0, icons == null ? 26 : TileHeight);
            if (icons != null) { button.IconAlignment = HorizontalAlignment.Center; button.VerticalIconAlignment = VerticalAlignment.Top; button.TooltipText = names[i]; }
            button.Pressed += () => Picked?.Invoke(index);
            _buttons.Add(button);
            AddChild(button);
        }
    }

    public int Index { set { for (int i = 0; i < _buttons.Count; i++) _buttons[i].SetPressedNoSignal(i == value); } }
}

/// <summary>A wrapped set of small colour chips to pick from.</summary>
public partial class ChipGrid : Control
{
    public event Action<Color> Picked;
    private const float Cell = 24, Chip = 19;
    private readonly IReadOnlyList<Color> _colors;
    private readonly int _columns;
    private int _hover = -1;

    public ChipGrid(IReadOnlyList<Color> colors, int columns)
    {
        _colors = colors; _columns = columns;
        CustomMinimumSize = new(columns * Cell, Mathf.CeilToInt(colors.Count / (float)columns) * Cell);
        MouseDefaultCursorShape = CursorShape.PointingHand;
        MouseExited += () => { _hover = -1; QueueRedraw(); };
    }

    private int At(Vector2 position)
    {
        int column = (int)(position.X / Cell), i = (int)(position.Y / Cell) * _columns + column;
        return column < _columns && i >= 0 && i < _colors.Count ? i : -1;
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseMotion motion && At(motion.Position) != _hover) { _hover = At(motion.Position); QueueRedraw(); }
        if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } button) return;
        if (At(button.Position) is >= 0 and int i) Picked?.Invoke(_colors[i]);
        AcceptEvent();
    }

    public override void _Draw()
    {
        for (int i = 0; i < _colors.Count; i++)
        {
            var center = new Vector2(i % _columns + 0.5f, i / _columns + 0.5f) * Cell;
            Paint(this, center, (i == _hover ? Chip + 4 : Chip) / 2, _colors[i]);
        }
    }

    /// <summary>A round chip with a fine light rim, so that dark colours show on the dark glass.</summary>
    public static void Paint(CanvasItem canvas, Vector2 center, float radius, Color color)
    {
        canvas.DrawCircle(center, radius, color, true, -1, true);
        canvas.DrawCircle(center, radius - 0.5f, new(1, 1, 1, 0.28f), false, 1, true);
    }
}
