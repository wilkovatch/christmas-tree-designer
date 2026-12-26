using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using Section = ChristmasTree.DesignPanel.Section;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>
/// The lessons about the options: a card explains the options that the ring is around, and "Show me" moves them on the user's own
/// tree and puts them back. Nothing is asked for: one can try everything, and go on at any time.
/// </summary>
public partial class Tour
{
    private const string DemoStep = "lesson";

    /// <summary>Options that are being shown, with their values from before.</summary>
    private sealed record Demo(object Target, List<(PropertyInfo Property, OptionAttribute Option, object Before, object[] Values)> Acts, double Each, float Yaw, float Dragged)
    {
        public double Time;
        // numbers glide back at the end
        public double Length => Acts.Max(a => a.Values.Length + (IsNumber(a.Before) ? 1 : 0)) * Each;
    }

    private Demo _demo;
    private bool _changes;
    private LessonStep[] _lesson;
    private int _reveals;

    public bool IsDemonstrating => _demo != null;
    private bool AtLessonEnd => State.Index >= _lesson.Length;
    private LessonStep Current => _lesson[State.Index];

    /// <summary>Starts the lesson about a section.</summary>
    public void BeginLesson(Section section)
    {
        StopDemo();
        Begin(new() { Lesson = section, Before = _session.Json, Seen = _session.Json });
        // what it is about has to be in sight
        _camera.Reset();
        EnterLesson(0, 1);
    }

    /// <summary>Goes to a step of the lesson, or past those about options that do not matter for this tree.</summary>
    private void EnterLesson(int index, int direction)
    {
        StopDemo();
        while (index > 0 && index < _lesson.Length && !IsUseful(_lesson[index])) index += direction;
        State.Index = Math.Clamp(index, 0, _lesson.Length);
        _entered = _time; _reveals = 4;
        _hud.Hang.Turn(false);
        if (AtLessonEnd) return;
        if (_hud.Panel.Current != State.Lesson) _hud.Panel.Open(State.Lesson.Value);
        if (!_hud.Panel.IsOpen) _hud.Panel.Toggle();
    }

    /// <summary>The next or the previous step of the lesson.</summary>
    public void Turn(int direction) { EnterLesson(State.Index + direction, direction); Follow(); }

    // without a set there is only the way to one
    private bool IsUseful(LessonStep step) => TargetOf() is not { } target ? step == _lesson.First(s => s.Place != LessonStep.Places.LightsOut) || step.Place == LessonStep.Places.LightsOut
        : step.Options.Length == 0 || step.Options.Any(name => (name != nameof(SceneOptions.Blur) || Quality.HasBlur) && DesignRules.IsShown(target, target.GetType().GetProperty(name)));

    // the options of the section, or of the set that is selected; null when there is none
    private object TargetOf()
    {
        var design = _session.Design;
        object part = State.Lesson switch { Section.Tree => design.Tree, Section.Ornaments => design.Ornaments, Section.Lights => design.Lights, Section.Garlands => design.Garlands, Section.Topper => design.Topper, Section.Base => design.Base, _ => design.Scene };
        if (part is not System.Collections.IList list) return part;
        return list.Count == 0 ? null : list[Math.Clamp(_hud.Panel.LayersOf(State.Lesson.Value).Selected, 0, list.Count - 1)];
    }

    // the rows of the options that matter now
    private IEnumerable<OptionRow> RowsOf(LessonStep step) => _hud.Panel.InspectorOf(State.Lesson.Value).Rows.Where(row => step.Options.Contains(row.Property.Name) && row.IsVisibleInTree());

    // the design as the lesson began, with the name that it has now: saving it is not a change
    private string Beginning()
    {
        if (_session.Json == State.Before) return State.Before;
        var design = TreeDesign.FromJson(State.Before);
        design.Name = _session.Design.Name;
        return design.ToJson();
    }

    private (Control[] Targets, string Text) NowInLesson()
    {
        var panel = _hud.Panel; var section = State.Lesson.Value;
        if (AtLessonEnd) return ([], _session.Json != Beginning() ? T("That was all. Keep what you changed, or put it back as it was.") : T("That was all."));
        var step = Current;
        if (step.Place == LessonStep.Places.LightsOut) return ([_hud.Bar.LightsOut], step.Text);
        if (!panel.IsOpen || panel.Current != section) return ([panel.TabOf(section)], step.Text);
        if (_hud.Hang.On) return ([panel.HangButton], T("Click on the tree."));
        if (TargetOf() == null) return ([panel.LayersOf(section).AddButton], T("There is nothing here yet. Click here to add something."));
        return (step.Place switch
        {
            LessonStep.Places.Sets => [panel.LayersOf(section).Cards],
            LessonStep.Places.Add => [panel.LayersOf(section).AddButton],
            LessonStep.Places.Number => RowsOf(step).OfType<NumberRow>().Select(row => row.Field).ToArray<Control>(),
            LessonStep.Places.Name => RowsOf(step).Select(row => row.Caption).ToArray<Control>(),
            _ => RowsOf(step).ToArray<Control>(),
        }, step.Text);
    }

    // the names of the options, exactly as they stand in the panel
    private string TitleOfLesson()
    {
        if (AtLessonEnd || _hud.Hang.On || Current.Options.Length == 0 || TargetOf() is not { } target) return T(State.Lesson.Value);
        var type = target.GetType();
        return string.Join(" · ", Current.Options.Select(type.GetProperty).Where(p => DesignRules.IsShown(target, p)).Select(p => T(p.GetCustomAttribute<OptionAttribute>().Label, DesignRules.ContextOf(type))));
    }

    // --- showing ---

    private bool CanDemonstrate => !AtLessonEnd && !_hud.Hang.On && Current.Acts.Length > 0 && ActsNow().Count > 0;

    private List<(PropertyInfo, OptionAttribute, object, object[])> ActsNow()
    {
        var acts = new List<(PropertyInfo, OptionAttribute, object, object[])>();
        if (TargetOf() is not { } target) return acts;
        // the order of one colour cannot be seen
        if (target is OrnamentLayer { Colors.Count: < 2 } && Current.Options[0] == nameof(OrnamentLayer.ColorOrder)) return acts;
        // something has to happen at once: what the tree has already is left out at the beginning, but only for all of them together, as From and To
        int same = Current.Acts.Select(act => (act, property: target.GetType().GetProperty(act.Option))).Where(a => DesignRules.IsShown(target, a.property))
            .Select(a => (All: a.act.Values.Length, Same: a.act.Values.TakeWhile(v => IsLike(a.property, v, a.property.GetValue(target))).Count())).Where(a => a.Same < a.All).Select(a => a.Same).DefaultIfEmpty(0).Min();
        foreach (var act in Current.Acts)
        {
            var property = target.GetType().GetProperty(act.Option);
            if (!DesignRules.IsShown(target, property)) continue;
            var option = property.GetCustomAttribute<OptionAttribute>();
            object before = property.GetValue(target);
            if (act.Values.All(v => IsLike(property, v, before))) continue;
            var values = act.Values.Skip(same).ToArray();
            // nor does it end with it
            if (!IsNumber(before)) while (values.Length > 1 && Equals(values[^1], before)) values = values[..^1];
            acts.Add((property, option, before, values));
            // as when the user changes the type
            if (target is not TreeOptions tree || act.Option != nameof(TreeOptions.Style)) continue;
            if (DesignRules.Same(tree.Color, TreeStyles.DefaultColor(tree.Style))) Follows(nameof(TreeOptions.Color), TreeStyles.DefaultColor);
            if (DesignRules.Same(tree.TipColor, TreeStyles.DefaultTipColor(tree.Style))) Follows(nameof(TreeOptions.TipColor), TreeStyles.DefaultTipColor);
            void Follows(string name, Func<TreeStyle, Color> color)
            {
                var other = target.GetType().GetProperty(name);
                acts.Add((other, null, other.GetValue(target), values.Select(style => (object)color((TreeStyle)style)).ToArray()));
            }
        }
        // a hidden set comes out meanwhile
        if (acts.Count > 0 && target.GetType().GetProperty("Enabled") is { } enabled && !(bool)enabled.GetValue(target)) acts.Add((enabled, null, false, [true]));
        return acts;
    }

    // numbers that are close make no difference that one can see
    private static bool IsLike(PropertyInfo property, object value, object before) => IsNumber(before) && property.GetCustomAttribute<OptionAttribute>() is { IsSeed: false } option
        ? Math.Abs(Convert.ToDouble(value) - Convert.ToDouble(before)) < 0.1 * (option.Max - option.Min) : Equals(value, before);

    /// <summary>Moves the options of this step through some values and back.</summary>
    public void Demonstrate()
    {
        StopDemo();
        if (!CanDemonstrate) return;
        // the windows are only in front and behind the tree
        if (State.Lesson == Section.Scene) _camera.Reset();
        _demo = new(TargetOf(), ActsNow(), Current.Each, _camera.Yaw, _camera.Dragged);
        _entered = _time;
        Follow();
    }

    /// <summary>Puts back what "Show me" is just showing.</summary>
    public void StopDemo()
    {
        if (_demo is not { } demo) return;
        foreach (var (property, _, before, _) in demo.Acts) property.SetValue(demo.Target, before);
        Tell();
        _changes = true;
        _session.EndStep(); // it is back where it began, so there is nothing to undo
        _changes = false;
        // unless the user has turned the view meanwhile
        if (_camera.Dragged == demo.Dragged && demo.Acts.Any(a => a.Property.Name == nameof(SceneOptions.Turntable))) _camera.Yaw = demo.Yaw;
        _demo = null; _entered = _time;
    }

    private void Tell() { _changes = true; _session.Edited(DemoStep); _changes = false; }

    private void Demonstrate(double delta)
    {
        // on a slow computer it takes longer instead of leaving out most of it
        _demo.Time += Math.Min(delta, 0.15);
        if (_demo.Time >= _demo.Length) { StopDemo(); return; }
        foreach (var (property, option, before, values) in _demo.Acts)
        {
            object value = ValueAt(option, before, values, _demo.Time / _demo.Each);
            if (!Equals(value, property.GetValue(_demo.Target))) property.SetValue(_demo.Target, value);
        }
        Tell();
    }

    private static bool IsNumber(object value) => value is float or int;

    private static object ValueAt(OptionAttribute option, object before, object[] values, double time)
    {
        int i = (int)time;
        if (!IsNumber(before) || option.IsSeed) return i < values.Length ? values[i] : IsNumber(before) ? before : values[^1];
        double Point(int k) => k == 0 || k > values.Length ? Convert.ToDouble(before) : Convert.ToDouble(values[k - 1]);
        double value = Mathf.Lerp(Point(i), Point(i + 1), Mathf.SmoothStep(0, 1, time - i));
        value = Math.Clamp(option.Min + Math.Round((value - option.Min) / option.Step) * option.Step, option.Min, option.Max);
        // without the cast both would be a float
        return before is int ? (object)(int)Math.Round(value) : (float)value;
    }

    // whoever takes hold of an option gets the tree as it was; turning the view does not disturb
    public override void _Input(InputEvent input)
    {
        if (_demo == null) return;
        bool isElsewhere = input is InputEventMouseButton { Pressed: true } button && new Control[] { _hud.Panel, _hud.Bar.Left, _hud.Bar.Right }.Any(part => part.GetGlobalRect().HasPoint(button.Position));
        if (isElsewhere || input is InputEventKey { Pressed: true }) StopDemo();
    }

    // when the interface goes away in the middle of it, or the program ends
    public override void _ExitTree() => StopDemo();

    // --- the card ---

    private void WriteLesson(string text)
    {
        var rows = new VBoxContainer().Gap(8);
        var top = new HBoxContainer().Gap(8);
        var title = Skin.Label(TitleOfLesson(), 15, Skin.GoldBright, Skin.Bold).Fill();
        title.AutowrapMode = TextServer.AutowrapMode.WordSmart; title.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        top.AddChild(title);
        if (!AtLessonEnd) top.AddChild(Skin.Label($"{State.Index + 1} / {_lesson.Length}", 13, Skin.Dim));
        top.AddChild(Cross());
        rows.AddChild(top);
        rows.AddChild(Line(text, 16, Skin.Text, Width - 28));

        // a double click must not press what comes to the same place
        Button Choice(string text, bool isMain, Action act) => Tour.Choice(text, isMain, () => { if (_time - _entered > 0.5) act(); });
        var bottom = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.End };
        bottom.AddThemeConstantOverride("h_separation", 8); bottom.AddThemeConstantOverride("v_separation", 8);
        if (AtLessonEnd)
        {
            if (_session.Json != Beginning()) bottom.AddChild(Choice(T("Put it back"), false, () => { _session.Replace(Beginning()); Follow(); }));
            if (State.Lesson is { } section && section < Section.Scene) bottom.AddChild(Choice(F("Next: {0}", T(section + 1)), true, () => BeginLesson(section + 1)));
            bottom.AddChild(Choice(T("Done"), State.Lesson == Section.Scene, () => Stop()));
        }
        else
        {
            if (_demo != null) bottom.AddChild(Choice(T("Stop"), false, () => { StopDemo(); Follow(); }));
            else if (CanDemonstrate) bottom.AddChild(Choice(T("Show me"), true, Demonstrate));
            if (State.Index > 0) bottom.AddChild(Choice(T("Back"), false, () => Turn(-1)));
            bottom.AddChild(Choice(T("Next"), _demo == null && !CanDemonstrate, () => Turn(1)));
        }
        rows.AddChild(bottom);
        _card.AddChild(rows);
    }
}
