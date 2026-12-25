using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>
/// The colours of a set as a row of swatches: click one to change it, drag it to another place, right-click it to remove
/// it, "+" adds one.
/// </summary>
public partial class PaletteEditor : Control
{
    /// <summary>The new list, and whether the user is done for now.</summary>
    public event Action<List<Color>, bool> Changed;
    public Func<IEnumerable<Color>> ColorsInUse = () => [];

    private const float Cell = 34, Radius = 13;
    private List<Color> _colors = new();
    private int _hover = -1, _pressed = -1, _drag = -1, _edited = -1;
    private Vector2 _from, _mouse;

    public PaletteEditor()
    {
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = T("Click a color to change it, drag to reorder, right-click to remove");
        Resized += Measure;
        MouseExited += () => { _hover = -1; QueueRedraw(); };
    }

    public List<Color> Colors
    {
        get => _colors;
        set { if (_colors.SequenceEqual(value)) return; _colors = new(value); _pressed = _drag = -1; Measure(); QueueRedraw(); }
    }

    private bool CanAdd => _colors.Count < TreeDesign.MaxColors;
    private int Columns => Math.Max((int)(Size.X / Cell), 1);
    private Vector2 Center(int i) => new Vector2(i % Columns + 0.5f, i / Columns + 0.5f) * Cell;
    private void Measure() => CustomMinimumSize = new(0, ((_colors.Count + (CanAdd ? 0 : -1)) / Columns + 1) * Cell);

    /// <summary>The swatch at a point; the one after the last is the "+".</summary>
    private int At(Vector2 at)
    {
        int column = (int)(at.X / Cell), i = (int)(at.Y / Cell) * Columns + column;
        return at.X >= 0 && at.Y >= 0 && column < Columns && i < _colors.Count + (CanAdd ? 1 : 0) ? i : -1;
    }

    public override void _GuiInput(InputEvent input)
    {
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
        {
            if (button.Pressed) { _pressed = At(button.Position); _from = button.Position; }
            else
            {
                if (_drag >= 0) Drop(button.Position);
                else if (_pressed >= 0 && _pressed == At(button.Position)) Open(_pressed);
                _pressed = _drag = -1;
            }
            QueueRedraw(); AcceptEvent();
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right, Pressed: true } right)
        {
            if (_drag < 0 && _pressed < 0 && At(right.Position) is >= 0 and int i && i < _colors.Count) Remove(i);
            AcceptEvent();
        }
        else if (input is InputEventMouseMotion motion)
        {
            _mouse = motion.Position; _hover = At(motion.Position);
            if (_pressed >= 0 && _pressed < _colors.Count && _drag < 0 && _colors.Count > 1 && _from.DistanceTo(_mouse) > 6) _drag = _pressed;
            QueueRedraw();
        }
    }

    private void Drop(Vector2 at)
    {
        int to = At(new(Mathf.Clamp(at.X, 0, Columns * Cell - 1), Mathf.Clamp(at.Y, 0, Math.Max(Size.Y - 1, 0))));
        to = to < 0 ? _colors.Count - 1 : Math.Min(to, _colors.Count - 1);
        if (to != _drag) Move(_drag, to);
    }

    private void Move(int from, int to)
    {
        var color = _colors[from];
        _colors.RemoveAt(from); _colors.Insert(to, color);
        Report(true);
    }

    private void Remove(int i)
    {
        if (_colors.Count < 2) return;
        _colors.RemoveAt(i);
        Report(true);
    }

    private void Report(bool done) { Measure(); QueueRedraw(); Changed?.Invoke(new(_colors), done); }

    /// <summary>Opens the colour pane for a swatch, or for a new one.</summary>
    public void Open(int i)
    {
        if (i == _colors.Count) { _colors.Add(Another()); Report(true); }
        var overlay = Overlay.Of(this);
        _edited = i;
        var pane = new ColorPane(_colors[i], ColorsInUse(), F("Color {0} of {1}", i + 1, _colors.Count));
        pane.Changed += (color, done) => { if (i >= _colors.Count) return; _colors[i] = color; Report(done); };
        var tools = new HBoxContainer().Gap(4);
        tools.AddChild(Tool("left", T("Earlier in the order"), i > 0, () => Move(i, i - 1), i - 1));
        tools.AddChild(Tool("right", T("Later in the order"), i < _colors.Count - 1, () => Move(i, i + 1), i + 1));
        tools.AddChild(new Control().Fill());
        var remove = Skin.Button(T("Remove"), "trash", Skin.Ghost);
        remove.Disabled = _colors.Count < 2;
        remove.Pressed += () => { overlay.CloseTop(); Remove(i); };
        tools.AddChild(remove);
        pane.AddChild(tools);
        overlay.ShowPopover(this, pane, 14, true, () => { _edited = -1; QueueRedraw(); });
        QueueRedraw();

        Button Tool(string icon, string tip, bool enabled, Action act, int then)
        {
            var tool = Skin.IconButton(icon, tip, 30);
            tool.Disabled = !enabled;
            tool.Pressed += () => { act(); overlay.CloseTop(); Open(then); };
            return tool;
        }
    }

    // a new colour: the last one, made lighter or darker, so that it already goes with the others
    private Color Another()
    {
        var last = _colors[^1];
        return last.Luminance > 0.45f ? last.Darkened(0.35f) : last.Lightened(0.35f);
    }

    public override void _Draw()
    {
        for (int i = 0; i < _colors.Count; i++)
        {
            if (i == _drag) { DrawCircle(Center(i), Radius - 1, Skin.Line, false, 1.5f, true); continue; }
            ChipGrid.Paint(this, Center(i), i == _hover || i == _edited ? Radius + 1.5f : Radius, _colors[i]);
            if (i == _edited) DrawCircle(Center(i), Radius + 3.5f, Skin.GoldBright, false, 1.5f, true);
        }
        if (CanAdd)
        {
            bool hover = _hover == _colors.Count;
            DrawCircle(Center(_colors.Count), Radius - 0.5f, hover ? Skin.Gold : new(Skin.Muted, 0.5f), false, 1.2f, true);
            DrawTextureRect(Icons.Get("plus"), new Rect2(Center(_colors.Count) - Vector2.One * 7, Vector2.One * 14), false, hover ? Skin.GoldBright : Skin.Muted);
        }
        if (_drag < 0) return;
        int to = At(_mouse);
        if (to >= 0 && to < _colors.Count) DrawCircle(Center(to), Radius + 3, Skin.Gold, false, 1.5f, true);
        ChipGrid.Paint(this, _mouse, Radius + 2, _colors[_drag]);
    }
}
