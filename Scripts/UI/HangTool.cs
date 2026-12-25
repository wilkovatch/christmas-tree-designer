using System;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>What the next ornament hung by hand looks like.</summary>
public sealed class HangBrush
{
    [Option("Type")] public OrnamentType Type { get; set; } = OrnamentType.Ball;
    [Option("Size", 2, 25, 0.5, Unit = "cm")] public float Size { get; set; } = 9f;
    [Option("Color")] public Color Color { get; set; } = new("c3141f");
    [Option("Finish")] public Finish Finish { get; set; } = Finish.Glossy;
    [Option("Pattern")] [ShowIf(nameof(Type), OrnamentType.CandyCane, Not = true)] public Pattern Pattern { get; set; } = Pattern.Plain;
    [Option("Second color", Tip = "Patterns, candy cane stripes, ribbons and icing")] public Color PatternColor { get; set; } = new("f7efe0");

    public PlacedOrnament At(float height, float angle) =>
        new() { Type = Type, Size = Size, Color = Color, Finish = Finish, Pattern = Pattern, PatternColor = PatternColor, Height = height, Angle = angle };
}

/// <summary>
/// Hanging ornaments by hand: a ghost follows the mouse over the tree, a click hangs it, a hung one can be dragged
/// elsewhere, a right click takes it off. A drag that starts anywhere else still turns the camera.
/// </summary>
public partial class HangTool : Node
{
    public HangBrush Brush { get; }
    /// <summary>After the mode was turned on or off.</summary>
    public event Action Switched;
    /// <summary>A message for the user.</summary>
    public event Action<string> Said;
    public bool On { get; private set; }

    private const float ClickDistance = 5;
    private readonly Session _session;
    private readonly Stage _stage;
    private readonly OrbitCamera _camera;
    private Vector2 _pressedAt, _rightAt;
    private bool _pressed, _right;
    private int _held = -1;

    public HangTool(Session session, Stage stage, OrbitCamera camera, HangBrush brush)
    {
        Brush = brush;
        _session = session; _stage = stage; _camera = camera;
        session.Listen(this, replaced => { if (replaced) Release(); });
    }

    public void Turn(bool on)
    {
        if (on == On) return;
        On = on;
        Release();
        if (!on) { _stage.Ornaments.ShowGhost(null); SetCursor(Input.CursorShape.Arrow); }
        Switched?.Invoke();
    }

    public void RemoveAll()
    {
        if (_session.Design.Placed.Count == 0) return;
        _session.Design.Placed.Clear();
        _session.Edited();
    }

    public override void _Process(double delta)
    {
        // over the panels there is nothing to hang on
        if (On && _held < 0 && !SessionWindow.Active && GetViewport().GuiGetHoveredControl() != null) { _stage.Ornaments.ShowGhost(null); SetCursor(Input.CursorShape.Arrow); }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (!On) return;
        if (input is InputEventMouseMotion motion) Move(motion);
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left } left)
        {
            if (left.Pressed)
            {
                _held = Pick(left.Position); _pressedAt = left.Position; _pressed = true;
                _camera.LeftDragTurns = _held < 0;
                if (_held < 0) return;
                SetCursor(Input.CursorShape.Drag);
                GetViewport().SetInputAsHandled();
            }
            else
            {
                bool click = _pressed && _held < 0 && _pressedAt.DistanceTo(left.Position) < ClickDistance;
                Release();
                if (click) Hang(left.Position);
                Hover(left.Position);
            }
        }
        else if (input is InputEventMouseButton { ButtonIndex: MouseButton.Right } right)
        {
            // a right drag moves the view, only a click takes an ornament off
            if (right.Pressed) { _rightAt = right.Position; _right = _held < 0; return; }
            bool click = _right && _rightAt.DistanceTo(right.Position) < ClickDistance;
            _right = false;
            if (!click || Pick(right.Position) is not (>= 0 and int i)) return;
            _session.Design.Placed.RemoveAt(i);
            _session.Edited();
            Hover(right.Position);
        }
    }

    private void Move(InputEventMouseMotion motion)
    {
        // a drag that comes back to where it began is not a click
        if (_rightAt.DistanceTo(motion.Position) >= ClickDistance) _right = false;
        if (_held < 0 && _pressedAt.DistanceTo(motion.Position) >= ClickDistance) _pressed = false;
        if (_held >= 0)
        {
            if (Hit(motion.Position, out float height, out float angle))
            {
                var ornament = _session.Design.Placed[_held];
                ornament.Height = height; ornament.Angle = angle;
                _session.Edited("move ornament");
            }
            GetViewport().SetInputAsHandled();
        }
        else if (motion.ButtonMask == 0) Hover(motion.Position);
        else if (_pressedAt.DistanceTo(motion.Position) >= ClickDistance) _stage.Ornaments.ShowGhost(null);
    }

    /// <summary>Shows what a click at a point of the window would do.</summary>
    public void Hover(Vector2 at)
    {
        bool onOrnament = Pick(at) >= 0;
        SetCursor(onOrnament ? Input.CursorShape.PointingHand : Input.CursorShape.Arrow);
        _stage.Ornaments.ShowGhost(!onOrnament && Hit(at, out float height, out float angle) ? Brush.At(height, angle) : null);
    }

    private void Hang(Vector2 at)
    {
        if (!Hit(at, out float height, out float angle)) return;
        if (_session.Design.Placed.Count >= TreeDesign.MaxPlaced) { Said?.Invoke(F("The tree is full: {0} ornaments hang by hand", TreeDesign.MaxPlaced)); return; }
        _session.Design.Placed.Add(Brush.At(height, angle));
        _session.Edited();
    }

    private void Release()
    {
        _camera.LeftDragTurns = true;
        _pressed = false;
        if (_held < 0) return;
        _held = -1;
        _session.EndStep();
    }

    private int Pick(Vector2 at)
    {
        int i = _stage.Ornaments.PickPlaced(_camera.ProjectRayOrigin(at), _camera.ProjectRayNormal(at));
        return i < _session.Design.Placed.Count ? i : -1;
    }

    private bool Hit(Vector2 at, out float height, out float angle)
    {
        height = angle = 0;
        return _stage.Shape != null && _stage.Shape.Raycast(_camera.ProjectRayOrigin(at), _camera.ProjectRayNormal(at), out height, out angle, out _);
    }

    private static void SetCursor(Input.CursorShape shape) { if (!SessionWindow.Active) Input.SetDefaultCursorShape(shape); }
}
