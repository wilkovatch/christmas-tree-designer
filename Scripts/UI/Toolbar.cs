using System;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>The two bars at the top: designs and undo on the left, files, view and picture on the right. The middle stays free for the top of the tree.</summary>
public sealed class Toolbar
{
    public Glass Left { get; } = new(6, 14);
    public Glass Right { get; } = new(6, 14);
    public Button Quality { get; }
    public Button Languages { get; }

    private readonly Button _undo, _redo, _moon, _turn;
    private readonly ValueSlider _light;
    private readonly Session _session;

    public Toolbar(Session session, Hud hud)
    {
        _session = session;
        var left = new HBoxContainer().Gap(4);
        Left.AddChild(left);
        var presets = Skin.Button(T("Presets"), "presets", null, T("Finished designs to start from"));
        presets.CustomMinimumSize = new(0, 34); presets.Pressed += hud.ShowPresets;
        var surprise = Skin.Button(T("Surprise me"), "surprise", Skin.Primary, Tip(T("A random design"), "R"));
        surprise.CustomMinimumSize = new(0, 34); surprise.Pressed += hud.Surprise;
        left.AddChild(presets); left.AddChild(surprise);
        left.AddChild(Gap());
        left.AddChild(_undo = Tool("undo", Tip(T("Undo"), "Ctrl+Z"), session.Undo));
        left.AddChild(_redo = Tool("redo", Tip(T("Redo"), "Ctrl+Y"), session.Redo));

        var right = new HBoxContainer().Gap(2);
        Right.AddChild(right);
        right.AddChild(Tool("open", Tip(T("Open a saved design"), "Ctrl+O"), hud.ShowOpen));
        right.AddChild(Tool("save", Tip(T("Save this design"), "Ctrl+S"), hud.Save));
        right.AddChild(Tool("copy", Tip(T("Copy the design as text"), "Ctrl+C"), hud.Copy));
        right.AddChild(Tool("paste", Tip(T("Paste a design"), "Ctrl+V"), hud.Paste));
        right.AddChild(Tool("model", Tip(T("Export a 3D model"), "Ctrl+E"), hud.ShowExport));
        right.AddChild(Gap());
        right.AddChild(_moon = Tool("moon", Tip(T("Lights out: only the tree shines"), "L"), hud.LightsOut));
        right.AddChild(_light = new ValueSlider { CustomMinimumSize = new(84, 30), TooltipText = T("Room light") });
        _light.Moved += (value, done) => { session.Design.Scene.Light = (float)value; session.Edited("Scene.Light"); if (done) session.EndStep(); };
        right.AddChild(_turn = Tool("turntable", Tip(T("Turn around the tree automatically"), "Space"), hud.Turntable));
        right.AddChild(Gap());
        right.AddChild(Quality = Tool("quality", T("Picture quality"), hud.ShowQuality));
        right.AddChild(Languages = Tool("language", T("Language"), hud.ShowLanguages));
        right.AddChild(Tool("help", Tip(T("Mouse and keys"), "F1"), hud.ShowHelp));
        right.AddChild(Gap());
        var photo = Skin.Button(T("Photo"), "photo", null, Tip(T("Prepare a picture: view, effects, background"), "P"));
        photo.CustomMinimumSize = new(0, 34); photo.Pressed += hud.OpenPhoto;
        right.AddChild(photo);

        session.Listen(Left, _ => Refresh());
        Refresh();
    }

    private void Refresh()
    {
        _undo.Disabled = !_session.CanUndo; _redo.Disabled = !_session.CanRedo;
        _light.Value = _session.Design.Scene.Light;
        Light(_moon, _session.Design.Scene.Light <= 0);
        Light(_turn, _session.Design.Scene.Turntable != 0);

        static void Light(Button button, bool on) { if (on) button.AddThemeColorOverride("icon_normal_color", Skin.Gold); else button.RemoveThemeColorOverride("icon_normal_color"); }
    }

    private static Button Tool(string icon, string tip, Action act) { var button = Skin.IconButton(icon, tip, 34); button.Pressed += act; return button; }

    private static Control Gap()
    {
        var gap = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var side in new[] { "left", "right" }) gap.AddThemeConstantOverride("margin_" + side, 5);
        gap.AddChild(new ColorRect { Color = Skin.Line, CustomMinimumSize = new(1, 20), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter, MouseFilter = Control.MouseFilterEnum.Ignore });
        return gap;
    }
}
