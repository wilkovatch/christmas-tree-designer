using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>Picks a colour: a square of saturation and brightness, a bar of hues, a hex field and chips.</summary>
public partial class ColorPane : VBoxContainer
{
    /// <summary>The colour, and whether the user is done with it for now (a drag has ended).</summary>
    public event Action<Color, bool> Changed;

    public const int Columns = 10;
    private static readonly Color[] Basics =
    [
        new("c3141f"), new("7c1020"), new("e2622e"), new("e8a33d"), new("d4af37"), new("f2e3b3"), new("2f7d46"), new("16402a"), new("8fae7e"), new("2a9d8f"),
        new("7cc4e8"), new("2b5fae"), new("14244d"), new("6b3fa0"), new("b184d6"), new("f29ac0"), new("ffffff"), new("c4c9d1"), new("8a5a3a"), new("1c1a1a"),
    ];

    private readonly PickArea _square, _bar;
    private readonly LineEdit _hex;
    private readonly ColorRect _new;
    private float _hue, _saturation, _brightness;

    public ColorPane(Color color, IEnumerable<Color> inUse, string title = null)
    {
        this.Gap(9);
        if (title != null) AddChild(Skin.Label(title, 13, Skin.Gold, Skin.Bold));
        color.ToHsv(out _hue, out _saturation, out _brightness);
        AddChild(_square = new PickArea { CustomMinimumSize = new(Columns * 24, 150), Paint = PaintSquare });
        AddChild(_bar = new PickArea { CustomMinimumSize = new(0, 18), Paint = PaintBar });
        _square.Moved += (at, done) => { _saturation = at.X; _brightness = 1 - at.Y; Report(done); };
        _bar.Moved += (at, done) => { _hue = Math.Min(at.X, 0.9999f); Report(done); };

        var row = new HBoxContainer();
        var before = new ColorRect { Color = color, CustomMinimumSize = new(34, 26), TooltipText = T("Before: click to go back"), MouseDefaultCursorShape = CursorShape.PointingHand };
        before.GuiInput += input => { if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) Pick(color); };
        row.Gap(0).AddChild(before);
        row.AddChild(_new = new ColorRect { Color = color, CustomMinimumSize = new(34, 26) });
        row.AddChild(new Control().Fill());
        row.AddChild(Skin.Label("#  ", 13, Skin.Muted));
        row.AddChild(_hex = new LineEdit { CustomMinimumSize = new(86, 26), MaxLength = 24, ContextMenuEnabled = false, SelectAllOnFocus = true });
        _hex.TextSubmitted += _ => _hex.ReleaseFocus();
        _hex.FocusExited += () =>
        {
            string text = NumberField.Narrow(_hex.Text).Trim();
            if (text != "" && Color.HtmlIsValid(text) && new Color(text).ToHtml(false) != Current.ToHtml(false)) Pick(new Color(new Color(text), 1)); else ShowColor();
        };
        AddChild(row);

        var used = inUse.Select(c => c.ToHtml(false)).Distinct().Take(2 * Columns).Select(c => new Color(c)).ToList();
        if (used.Count > 1) AddChips(T("In this design"), used);
        AddChips(T("Classics"), Basics);
        ShowColor();
    }

    private Color Current => Color.FromHsv(_hue, _saturation, _brightness);

    private void AddChips(string title, IReadOnlyList<Color> colors)
    {
        AddChild(Skin.Label(title, 12, Skin.Muted));
        var chips = new ChipGrid(colors, Columns);
        chips.Picked += Pick;
        AddChild(chips);
    }

    private void Pick(Color color)
    {
        color.ToHsv(out float hue, out _saturation, out _brightness);
        if (_saturation > 0.001f) _hue = hue;
        Report(true);
    }

    private void Report(bool done) { ShowColor(); Changed?.Invoke(Current, done); }

    private void ShowColor()
    {
        _new.Color = Current;
        if (!_hex.HasFocus()) _hex.Text = Current.ToHtml(false);
        _square.QueueRedraw(); _bar.QueueRedraw();
    }

    private void PaintSquare(Control area)
    {
        var size = area.Size; var hue = Color.FromHsv(_hue, 1, 1);
        Vector2[] corners = [Vector2.Zero, new(size.X, 0), size, new(0, size.Y)];
        area.DrawPolygon(corners, [Colors.White, hue, hue, Colors.White]);
        area.DrawPolygon(corners, [new(0, 0, 0, 0), new(0, 0, 0, 0), Colors.Black, Colors.Black]);
        Mark(area, new Vector2(_saturation, 1 - _brightness) * size);
    }

    private void PaintBar(Control area)
    {
        var size = area.Size;
        for (int i = 0; i < 6; i++)
        {
            float a = i / 6f * size.X, b = (i + 1) / 6f * size.X; Color from = Color.FromHsv(i / 6f, 1, 1), to = Color.FromHsv((i + 1) % 6 / 6f, 1, 1);
            area.DrawPolygon([new(a, 2), new(b, 2), new(b, size.Y - 2), new(a, size.Y - 2)], [from, to, to, from]);
        }
        Mark(area, new Vector2(_hue * size.X, size.Y / 2));
    }

    private static void Mark(Control area, Vector2 at)
    {
        area.DrawCircle(at, 8, new(0, 0, 0, 0.5f), false, 4, true);
        area.DrawCircle(at, 8, Colors.White, false, 2, true);
    }

    /// <summary>An area to pick a point of, from (0, 0) to (1, 1).</summary>
    private sealed partial class PickArea : Control
    {
        public Action<Control> Paint;
        public event Action<Vector2, bool> Moved;
        private bool _down;

        public PickArea() { MouseDefaultCursorShape = CursorShape.Cross; }
        public override void _Draw() => Paint(this);

        public override void _GuiInput(InputEvent input)
        {
            if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button) { _down = button.Pressed; Move(button.Position); AcceptEvent(); }
            else if (input is InputEventMouseMotion motion && _down) { Move(motion.Position); AcceptEvent(); }
        }

        private void Move(Vector2 at) => Moved?.Invoke((at / Size).Clamp(Vector2.Zero, Vector2.One), !_down);
    }
}
