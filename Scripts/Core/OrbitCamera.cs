using System;
using Godot;

namespace ChristmasTree;

/// <summary>
/// Looks at the tree from a direction and a distance, both eased. Drag turns, the wheel zooms, a right or middle drag moves
/// the point looked at up and down. Never captures the mouse.
/// </summary>
public partial class OrbitCamera : Camera3D
{
    public const float LowestPitch = -8, HighestPitch = 70, NearestZoom = 0.15f, FarthestZoom = 1.6f, WidestLens = 18, UsualLens = 35, LongestLens = 100;

    /// <summary>Degrees. At yaw 0 it looks along -Z (from the front of the room), pitch is up.</summary>
    public float Yaw = 0, Pitch = 4;
    /// <summary>1 frames the whole tree; smaller is closer.</summary>
    public float Zoom = 1;
    /// <summary>Height looked at, as a share of the tree's height.</summary>
    public float Target = 0.45f;
    /// <summary>For pictures: how far the tree is moved to the side, 1 to the right edge; the focal length in mm, as on a camera with film; and how far the camera is tilted, in degrees.</summary>
    public float Side, Lens = UsualLens, Roll;
    /// <summary>When a right drag is to move the tree sideways too: the distance from the middle to the edge of the picture in pixels.</summary>
    public float? HalfWidth;
    /// <summary>The turntable waits.</summary>
    public bool IsHeld;
    /// <summary>Degrees per second, from the design's turntable.</summary>
    public float Turntable;
    /// <summary>Share of the window's width covered by a panel on the left (positive) or right (negative): the tree is centred in the rest.</summary>
    public float Covered;
    /// <summary>The height of the ground at x, z; none: it is flat at 0.</summary>
    public Func<float, float, float> Floor;
    /// <summary>Off while something else (hanging ornaments by hand) uses the left button.</summary>
    public bool LeftDragTurns = true;
    /// <summary>How many pixels the view was dragged so far, and whether it is being dragged.</summary>
    public float Dragged { get; private set; }
    public bool IsDragged => _turning || _moving;

    private float _yaw, _pitch = 4, _zoom = 1, _target = 0.45f, _covered, _size = 2.6f, _currentSize = 2.6f, _side, _lens = UsualLens, _roll;
    private bool _turning, _moving;

    public override void _Ready() { Near = 0.03f; Far = 400; }

    /// <summary>Tells it how large the tree is: height with its topper, and width.</summary>
    public void Frame(float height, float width)
    {
        _size = Math.Max(height + 0.35f, width * 1.1f);
    }

    public void Reset() { Yaw = Mathf.Round(Yaw / 360) * 360; Pitch = 4; Zoom = 1; Target = 0.45f; Side = 0; Lens = UsualLens; Roll = 0; }

    /// <summary>Goes to the wanted view at once.</summary>
    public void Snap() { _yaw = Yaw; _pitch = Pitch; _zoom = Zoom; _target = Target; _covered = Covered; _currentSize = _size; (_side, _lens, _roll) = (Side, Lens, Roll); Apply(); }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Left) _turning = button.Pressed && LeftDragTurns;
            else if (button.ButtonIndex is MouseButton.Right or MouseButton.Middle) _moving = button.Pressed;
            else if (button.Pressed && button.ButtonIndex == MouseButton.WheelUp) Zoom = Math.Max(Zoom * 0.9f, NearestZoom);
            else if (button.Pressed && button.ButtonIndex == MouseButton.WheelDown) Zoom = Math.Min(Zoom * 1.11f, FarthestZoom);
        }
    }

    // a drag that began in the view goes on when the mouse gets over a panel
    public override void _Input(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: false } button)
        {
            if (button.ButtonIndex == MouseButton.Left) _turning = false;
            else if (button.ButtonIndex is MouseButton.Right or MouseButton.Middle) _moving = false;
        }
        else if (input is InputEventMouseMotion motion)
        {
            if (_turning && (motion.ButtonMask & MouseButtonMask.Left) != 0)
            {
                Dragged += motion.Relative.Length();
                Yaw -= motion.Relative.X * 0.3f;
                Pitch = Mathf.Clamp(Pitch + motion.Relative.Y * 0.25f, LowestPitch, HighestPitch);
            }
            else if (_moving && (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
            {
                Dragged += motion.Relative.Length();
                if (HalfWidth is { } half) Side = Mathf.Clamp(Side + motion.Relative.X / Math.Max(half, 1), -1, 1); else Yaw -= motion.Relative.X * 0.3f;
                Target = Mathf.Clamp(Target + motion.Relative.Y * 0.0015f * Zoom, 0, 1.1f);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (!_turning && !IsHeld) Yaw += Turntable * (float)delta;
        float ease = 1 - Mathf.Exp(-10 * (float)delta);
        _yaw = Mathf.Lerp(_yaw, Yaw, ease); _pitch = Mathf.Lerp(_pitch, Pitch, ease);
        _zoom = Mathf.Lerp(_zoom, Zoom, ease); _target = Mathf.Lerp(_target, Target, ease);
        _covered = Mathf.Lerp(_covered, Covered, ease); _currentSize = Mathf.Lerp(_currentSize, _size, ease);
        _side = Mathf.Lerp(_side, Side, ease); _lens = Mathf.Lerp(_lens, Lens, ease); _roll = Mathf.Lerp(_roll, Roll, ease);
        Apply();
    }

    private void Apply()
    {
        var view = GetViewport().GetVisibleRect().Size;
        float aspect = view.X / Math.Max(view.Y, 1) * (1 - Math.Abs(_covered));
        // the frame of a film is 24 mm high
        float half = 12 / _lens;
        Fov = Mathf.RadToDeg(2 * Mathf.Atan(half));
        // far enough for the tree to fit in the free part of the window, in height and in width
        float distance = _currentSize * 0.56f / half * Math.Max(1, 0.75f / aspect) * _zoom;
        var target = new Vector3(0, Mathf.Lerp(_currentSize * _target, _currentSize * 0.5f, Mathf.Clamp((_zoom - 1) / 0.6f, 0, 1)), 0);
        float yaw = Mathf.DegToRad(_yaw), pitch = Mathf.DegToRad(_pitch);
        var from = target + new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)) * distance;
        from.Y = Math.Max(from.Y, (Floor?.Invoke(from.X, from.Z) ?? 0) + 0.08f);
        LookAtFromPosition(from, target, Vector3.Up);
        if (_roll != 0) RotateObjectLocal(Vector3.Back, Mathf.DegToRad(_roll));
        // slides the picture sideways without turning the view
        HOffset = -(_covered + _side) * distance * half * view.X / Math.Max(view.Y, 1);
    }
}
