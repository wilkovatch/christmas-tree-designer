using System;
using Godot;

namespace ChristmasTree;

/// <summary>Short messages that appear at the bottom and go away by themselves.</summary>
public partial class Toasts : VBoxContainer
{
    private const int Most = 3;

    public Toasts() { Alignment = AlignmentMode.End; MouseFilter = MouseFilterEnum.Ignore; this.Gap(8); }

    /// <summary>One that stays is there until it is freed.</summary>
    public Control Show(string text, string icon = "check", string action = null, Action act = null, bool isProblem = false, bool stays = false)
    {
        while (GetChildCount() >= Most) { var oldest = GetChild(0); RemoveChild(oldest); oldest.QueueFree(); }
        var toast = new Glass(8, 12, 0.9f) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        if (act == null) toast.MouseFilter = MouseFilterEnum.Ignore;
        var row = new HBoxContainer { CustomMinimumSize = new(0, 28), MouseFilter = MouseFilterEnum.Ignore }.Gap(10);
        row.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore });
        row.AddChild(new TextureRect
        {
            Texture = Icons.Get(icon), Modulate = isProblem ? Skin.Danger : Skin.Gold, CustomMinimumSize = new(18, 18), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore,
        });
        var label = Skin.Label(text);
        // names of files and messages of the system can be long
        float room = Size.X - (act != null ? 104 + Skin.WidthOf(action) : 90);
        if (Skin.WidthOf(text) > room) { label.AutowrapMode = TextServer.AutowrapMode.WordSmart; label.CustomMinimumSize = new(room, 0); }
        row.AddChild(label);
        if (act != null)
        {
            var button = Skin.Button(action);
            button.Pressed += () => { act(); toast.QueueFree(); };
            row.AddChild(button);
        }
        row.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore });
        toast.AddChild(row);
        AddChild(toast);
        toast.Modulate = new(1, 1, 1, 0);
        var tween = toast.CreateTween();
        tween.TweenProperty(toast, "modulate:a", 1f, 0.15);
        if (stays) return toast;
        tween.TweenInterval(act != null ? 9 : isProblem ? 5 : 3);
        tween.TweenProperty(toast, "modulate:a", 0f, 0.4);
        tween.TweenCallback(Callable.From(toast.QueueFree));
        return toast;
    }
}
