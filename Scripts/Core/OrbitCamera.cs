using System;
using Godot;

namespace ChristmasTree;

/// <summary>
/// Looks at the tree from a direction and a distance, both eased. Drag turns, the wheel zooms, a right or middle drag moves
/// the point looked at up and down. Never captures the mouse.
/// </summary>
public partial class OrbitCamera : Camera3D
{
    /// <summary>Degrees. At yaw 0 it looks along -Z (from the front of the room), pitch is up.</summary>
    public float Yaw = 0, Pitch = 4;
    /// <summary>1 frames the whole tree; smaller is closer.</summary>
    public float Zoom = 1;
    /// <summary>Height looked at, as a share of the tree's height.</summary>
    public float Target = 0.45f;
    /// <summary>Degrees per second, from the design's turntable.</summary>
    public float Turntable;
    /// <summary>Share of the window's width covered by a panel on the left (positive) or right (negative): the tree is centred in the rest.</summary>
    public float Covered;
    /// <summary>The height of the ground at x, z; none: it is flat at 0.</summary>
    public Func<float, float, float> Floor;
    /// <summary>Off while something else (hanging ornaments by hand) uses the left button.</summary>
    public bool LeftDragTurns = true;

    private float _yaw, _pitch = 4, _zoom = 1, _target = 0.45f, _covered, _size = 2.6f, _currentSize = 2.6f;
    private bool _turning, _moving;

    public override void _Ready() { Fov = 38; Near = 0.03f; Far = 400; }

    /// <summary>Tells it how large the tree is: height with its topper, and width.</summary>
    public void Frame(float height, float width)
    {
        _size = Math.Max(height + 0.35f, width * 1.1f);
    }

    public void Reset() { Yaw = Mathf.Round(Yaw / 360) * 360; Pitch = 4; Zoom = 1; Target = 0.45f; }

    /// <summary>Goes to the wanted view at once.</summary>
    public void Snap() { _yaw = Yaw; _pitch = Pitch; _zoom = Zoom; _target = Target; _covered = Covered; _currentSize = _size; Apply(); }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseButton button)
        {
            if (button.ButtonIndex == MouseButton.Left) _turning = button.Pressed && LeftDragTurns;
            else if (button.ButtonIndex is MouseButton.Right or MouseButton.Middle) _moving = button.Pressed;
            else if (button.Pressed && button.ButtonIndex == MouseButton.WheelUp) Zoom = Math.Max(Zoom * 0.9f, 0.15f);
            else if (button.Pressed && button.ButtonIndex == MouseButton.WheelDown) Zoom = Math.Min(Zoom * 1.11f, 1.6f);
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
                Yaw -= motion.Relative.X * 0.3f;
                Pitch = Mathf.Clamp(Pitch + motion.Relative.Y * 0.25f, -8, 70);
            }
            else if (_moving && (motion.ButtonMask & (MouseButtonMask.Right | MouseButtonMask.Middle)) != 0)
            {
                Yaw -= motion.Relative.X * 0.3f;
                Target = Mathf.Clamp(Target + motion.Relative.Y * 0.0015f * Zoom, 0, 1.1f);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (!_turning) Yaw += Turntable * (float)delta;
        float ease = 1 - Mathf.Exp(-10 * (float)delta);
        _yaw = Mathf.Lerp(_yaw, Yaw, ease); _pitch = Mathf.Lerp(_pitch, Pitch, ease);
        _zoom = Mathf.Lerp(_zoom, Zoom, ease); _target = Mathf.Lerp(_target, Target, ease);
        _covered = Mathf.Lerp(_covered, Covered, ease); _currentSize = Mathf.Lerp(_currentSize, _size, ease);
        Apply();
    }

    private void Apply()
    {
        var view = GetViewport().GetVisibleRect().Size;
        float aspect = view.X / Math.Max(view.Y, 1) * (1 - Math.Abs(_covered));
        // far enough for the tree to fit in the free part of the window, in height and in width
        float distance = _currentSize * 0.56f / Mathf.Tan(Mathf.DegToRad(Fov / 2)) * Math.Max(1, 0.75f / aspect) * _zoom;
        var target = new Vector3(0, Mathf.Lerp(_currentSize * _target, _currentSize * 0.5f, Mathf.Clamp((_zoom - 1) / 0.6f, 0, 1)), 0);
        float yaw = Mathf.DegToRad(_yaw), pitch = Mathf.DegToRad(_pitch);
        var from = target + new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch)) * distance;
        from.Y = Math.Max(from.Y, (Floor?.Invoke(from.X, from.Z) ?? 0) + 0.08f);
        LookAtFromPosition(from, target, Vector3.Up);
        // slides the picture sideways without turning the view
        HOffset = -_covered * distance * Mathf.Tan(Mathf.DegToRad(Fov / 2)) * view.X / Math.Max(view.Y, 1);
    }
}
