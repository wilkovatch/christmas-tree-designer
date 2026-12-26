using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>What opens on top of the interface: popovers next to a control, and dialogs in the middle. A click outside closes them.</summary>
public partial class Overlay : Control
{
    private sealed record Entry(Control Blocker, Control Pane, Action Closed, bool IsDialog);
    private readonly List<Entry> _open = new();

    public bool IsOpen => _open.Count > 0;

    public Overlay() { SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; }

    /// <summary>The overlay of the interface that a control is in.</summary>
    public static Overlay Of(Node control)
    {
        while (control is not null and not Hud) control = control.GetParent();
        return ((Hud)control)?.Overlay;
    }

    /// <summary>Opens content under a control (or above it when there is no room), or to the right of the pane of glass the control is on.</summary>
    public void ShowPopover(Control anchor, Control content, float padding = 12, bool beside = false, Action closed = null)
    {
        var rect = anchor.GetGlobalRect();
        if (beside)
        {
            Node node = anchor;
            while (node is not null and not Glass) node = node.GetParent();
            if (node is Glass glass) rect = new Rect2(glass.GetGlobalRect().Position.X, rect.Position.Y, glass.Size.X, rect.Size.Y);
        }
        var pane = new Glass(padding, 12, 0.93f);
        pane.AddChild(content);
        Open(pane, closed, false);
        pane.Resized += Place;
        Place();

        void Place()
        {
            var size = pane.GetCombinedMinimumSize(); var view = Size;
            var at = beside ? new Vector2(rect.End.X + 10, rect.GetCenter().Y - size.Y / 2) : new Vector2(rect.Position.X, rect.End.Y + 5);
            if (!beside && at.Y + size.Y > view.Y - 10) at.Y = rect.Position.Y - size.Y - 5;
            pane.Position = at.Clamp(new Vector2(10, 10), (view - size - new Vector2(10, 10)).Max(new Vector2(10, 10)));
        }
    }

    public void ShowDialog(Control dialog, Action closed = null)
    {
        var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        center.AddChild(dialog);
        Open(center, closed, true);
    }

    private void Open(Control pane, Action closed, bool dialog)
    {
        var blocker = new ColorRect { Color = new(0.01f, 0.012f, 0.02f, dialog ? 0.5f : 0) };
        blocker.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        blocker.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } button) return;
            blocker.AcceptEvent();
            // the second press of a double click on the button that opened it
            if (!button.DoubleClick) CloseTop();
        };
        AddChild(blocker);
        AddChild(pane);
        pane.Modulate = new(1, 1, 1, 0);
        pane.CreateTween().TweenProperty(pane, "modulate:a", 1f, 0.1);
        _open.Add(new(blocker, pane, closed, dialog));
    }

    /// <summary>Closes what was opened last. False when nothing is open.</summary>
    public bool CloseTop()
    {
        if (_open.Count == 0) return false;
        var entry = _open[^1];
        _open.RemoveAt(_open.Count - 1);
        // a field being typed in commits before its pane goes away
        if (GetViewport().GuiGetFocusOwner() is { } focused && entry.Pane.IsAncestorOf(focused)) focused.ReleaseFocus();
        entry.Blocker.QueueFree(); entry.Pane.QueueFree();
        entry.Pane.Hide(); entry.Blocker.Hide();
        entry.Closed?.Invoke();
        return true;
    }

    public void CloseAll() { while (CloseTop()) { } }
}
