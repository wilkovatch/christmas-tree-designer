using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Type = Godot.RenderingDevice.DeviceType;

namespace ChristmasTree;

/// <summary>The tests of what is made for beginners and their computers: the tour, and the picture quality that is chosen for them.</summary>
public sealed partial class SelfTest
{
    private Tour Tour => Hud.Tour;
    private static Vector2 Middle(Control control) => control.GetGlobalRect().GetCenter();

    private async Task TourWorks()
    {
        string pictures = Photographer.Folder;
        Photographer.Folder = Path.Combine(DesignFiles.Root, "tour");
        try
        {
            await WholeTour();
            await TourMistakes();
            await TourInAnotherLanguage();
        }
        finally
        {
            Photographer.Folder = pictures;
            if (Tour.IsRunning) Tour.Stop();
            Hud.ClosePhoto(); Hud.Overlay.CloseAll();
            foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
            _main.Camera.Reset(); _main.Camera.Snap(); await Frames();
        }
    }

    private bool At(TourStep step, bool isDone = false) => Tour.State is { } state && state.Step == step && state.IsDone == isDone;

    // everything as a beginner does it, with the mouse
    private async Task WholeTour()
    {
        Session.Start(Presets.All[0].Design(), null);
        Hud.Panel.Open(DesignPanel.Section.Tree);
        Hud.Settings.SeenTour = false; Hud.Welcome(); await Frames(3);
        // the first start only points to it
        Check(!Tour.IsRunning && !Hud.Settings.SeenTour && Welcome() != null, "the first start does not show only a hint");
        Click(Middle(Welcome())); await Frames(3);
        Check(At(TourStep.Turn) && Tour.IsShown && Hud.Settings.SeenTour && Welcome() == null, "a click on the hint does not start the tutorial");
        Tour.Stop(); Hud.Welcome(); await Frames();
        Check(Welcome() == null, "the hint comes again after the tutorial was started");
        Hud.Settings.SeenTour = false; Hud.Welcome(); await Frames(3);
        Hud.SaySlow(); await Frames(3);
        Check(Welcome() == null, "two hints at the same time");
        Hud.ShowQuality(); Hud.Overlay.CloseAll(); await Frames(3);
        Check(Welcome() != null, "the hint does not come back after the other one");
        Click(Middle(Shown(Welcome().GetParent<Control>()).OfType<Button>().Last())); await Frames(3);
        Check(Welcome() == null && Hud.Settings.SeenTour && !Tour.IsRunning, "the cross does not close the hint for good");
        Hud.StartTour(); await Frames(3);
        var place = Tour.HandPlace;
        Drag(place, place + new Vector2(200, 0)); await Seconds(1.2);
        Check(At(TourStep.New), "turning the tree does not finish the first step");
        string mine = Session.Json;
        Check(Tour.Target == Hud.Bar.Surprise, "the new tree is not pointed at");
        Click(Middle(Hud.Bar.Surprise)); await Frames(3);
        Check(At(TourStep.New, true) && Session.Json != mine, "Surprise me does not finish the second step");
        await Seconds(2.6);
        Check(At(TourStep.Back) && Tour.Target == Hud.Bar.Undo, "it does not go on to undo");
        Click(Middle(Hud.Bar.Undo)); await Frames(3);
        Check(At(TourStep.Back, true) && Session.Json == mine, "undo does not finish the third step");
        await Seconds(2.6);
        Check(At(TourStep.Hang) && Tour.Target == Hud.Panel.TabOf(DesignPanel.Section.Ornaments), "the ornaments are not pointed at");
        Click(Middle(Tour.Target)); await Frames(4);
        Check(Tour.Target == Hud.Panel.HangButton && Hud.Panel.GetGlobalRect().Encloses(Tour.Target.GetGlobalRect()), "Hang by hand is not pointed at");
        Click(Middle(Tour.Target)); await Frames(4);
        Check(Hud.Hang.On && Tour.Target == null && At(TourStep.Hang), "the tree is not pointed at");
        _main.Camera.Reset(); await Frames(); _main.Camera.Snap();
        Motion(Tour.HandPlace, Vector2.Zero, 0); Click(Tour.HandPlace); await Frames(3);
        Check(At(TourStep.Hang, true) && Session.Design.Placed.Count == 1, "hanging an ornament does not finish the fourth step");
        await Seconds(2.6);
        Check(At(TourStep.Hang, true), "it goes on while one can still hang ornaments");
        Click(Middle(Choice("Next"))); await Frames(3);
        Check(At(TourStep.Picture) && !Hud.Hang.On && Tour.Target == Hud.Bar.Photo, "Next does not end the hanging");
        Click(Middle(Tour.Target)); await Frames(4);
        Check(Hud.Photo != null && Tour.IsShown && Tour.Target == Hud.Photo.Shutter, "the button of the photo mode is not pointed at");
        if (DisplayServer.GetName() != "headless")
        {
            Click(Middle(Tour.Target));
            for (int i = 0; i < 400 && !At(TourStep.End); i++) await Frames(1);
        }
        // without a window there are no pictures: this one only pretends
        else
        {
            Directory.CreateDirectory(Photographer.Folder);
            string file = Path.Combine(Photographer.Folder, "picture.png"); File.WriteAllText(file, "");
            Check(Tour.Took(file), "the tour does not take the picture");
        }
        await Frames(3);
        Check(At(TourStep.End) && File.Exists(Tour.State?.Picture) && Hud.Photo != null, "the picture does not finish the tour");
        Check(Shown(Tour).OfType<Label>().Any(l => l.Text == "Your picture is saved.") && Hud.Toasts.GetChildCount() == 0, "the picture is not mentioned, or twice");
        if (!Tour.IsRunning) return;
        Click(Middle(Choice("Done"))); await Frames(3);
        Check(!Tour.IsRunning && !Tour.IsShown && Hud.Photo == null && Hud.Panel.IsVisibleInTree() && Tour.Room == 0, "Done does not end everything");
    }

    private async Task TourMistakes()
    {
        // what does not count as turning
        Tour.Begin(); await Frames(3);
        _main.Camera.Yaw += 300; Press(Key.Home); Drag(Tour.HandPlace, Tour.HandPlace + new Vector2(30, 0)); await Seconds(0.9);
        Check(At(TourStep.Turn), "the turntable, Home or a tiny drag finish the first step");
        // several new trees: only the own one is the way back. An undo is no new tree
        Tour.Next(); Session.Design.Tree.Height = 1.7f; Session.Edited(); Session.Undo(); Session.Redo(); await Frames();
        string mine = Session.Json;
        Check(Tour.State.IsUnsaved, "it does not notice that the own tree is not saved");
        Press(Key.R); await Frames(); Press(Key.R); await Frames();
        Check(At(TourStep.New, true) && Tour.State.IsUnsaved && Tour.State.Before == mine, "the key for a new tree does not count, or the own tree is not remembered");
        // the button of the next step lies in the same place: a double-click means only one
        await Seconds(0.7); var next = Middle(Shown(Tour.Card).OfType<Button>().First(b => b.Text == "Next"));
        Click(next); await Frames(3); Click(next); await Frames(3); Session.Undo(); await Frames();
        Check(At(TourStep.Back), "going back half of the way counts");
        Session.Undo(); await Frames();
        Check(At(TourStep.Back, true) && Session.Json == mine, "the own tree does not come back");
        Session.Undo(); Session.Undo(); Tour.Enter(TourStep.Back);
        Check(Session.CanUndo || At(TourStep.Back, true), "it asks for an undo that is not possible");
        // a design that already has ornaments hung by hand
        Tour.Enter(TourStep.Hang);
        var decorated = Presets.All[0].Design(); decorated.Placed.Add(new()); decorated.Placed.Add(new());
        Session.Load(decorated); await Frames(3);
        Check(At(TourStep.Hang), "opening a design counts as hanging");
        // two clicks turn the hanging on, not on and off
        Hud.Panel.Open(DesignPanel.Section.Ornaments); await Frames(3);
        var hang = Middle(Hud.Panel.HangButton);
        Click(hang); await Frames(1);
        Input.ParseInputEvent(new InputEventMouseButton { Position = hang, GlobalPosition = hang, ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true });
        Input.ParseInputEvent(new InputEventMouseButton { Position = hang, GlobalPosition = hang, ButtonIndex = MouseButton.Left }); await Frames(3);
        Check(Hud.Hang.On, "a double-click does not turn the hanging on");
        // whoever goes somewhere else is led back
        Hud.Panel.Open(DesignPanel.Section.Ornaments); Hud.Hang.Turn(true); await Frames(); Hud.Hang.Turn(false); await Frames();
        Check(Tour.Target == Hud.Panel.HangButton, "without hanging it is not pointed at again");
        Hud.Panel.Toggle(); await Frames(3);
        Check(Tour.Target == Hud.Panel.TabOf(DesignPanel.Section.Ornaments), "the closed panel is not pointed at");
        Hud.Panel.Toggle();
        // the photo mode and the hidden interface let it wait
        Press(Key.P); await Frames(3);
        Check(!Tour.IsShown && At(TourStep.Hang), "the tour covers the photo mode before its turn");
        Press(Key.Escape); await Frames(3); Press(Key.H); await Frames(3);
        Check(!Tour.IsShown, "the tour stays when the interface is hidden");
        Press(Key.Escape); await Frames(3);
        Check(Tour.IsShown && At(TourStep.Hang), "the tour does not come back with the interface");
        // Esc closes one thing at a time
        Hud.ShowHelp(); await Frames(3); Press(Key.Escape); await Frames();
        Check(Tour.IsRunning && !Hud.Overlay.IsOpen, "Esc in a dialog ends the tour");
        // no hint about the speed on top of it, but after it
        Hud.SaySlow(); await Frames();
        Check(!SaysSlow(), "the hint about the speed comes during the tour");
        string design = Session.Json;
        Press(Key.Escape); await Frames();
        Check(!Tour.IsRunning && Session.Json == design && SaysSlow(), "Esc does not end the tour, or changes something");
        // skipping everything changes nothing
        Tour.Begin(); int steps = 0;
        while (Tour.State is { Step: not TourStep.End } && steps++ < 10) { Check(!At(TourStep.Back), "going back is asked for without a new tree"); Tour.Next(); await Frames(1); }
        Hud.OpenPhoto(); await Frames(3); Press(Key.Escape); await Frames(3);
        Check(!Tour.IsRunning && Hud.Photo != null, "Esc at the end closes more than the card");
        Hud.ClosePhoto(); Tour.Begin(); Tour.Enter(TourStep.End);
        Check(steps == 4 && Tour.State.Picture == null && Session.Json == design, $"skipping {steps} steps changes something");
        Tour.Stop();
        // from the help, whatever is open
        Press(Key.H); Hud.ShowHelp(); await Frames(3);
        Click(Middle(Shown(Hud.Overlay).OfType<Button>().First(b => b.Text == "Tutorials"))); await Frames(3);
        Click(Middle(Shown(Hud.Overlay).OfType<Button>().First(b => b.Text == "First steps"))); await Frames(3);
        Check(At(TourStep.Turn) && Tour.IsShown && !Hud.Overlay.IsOpen && Hud.Panel.IsVisibleInTree(), "the help does not start the tour");
        Tour.Stop();

        bool SaysSlow() => Shown(Hud).OfType<Label>().Any(l => l.Text.Replace('\n', ' ') == "Looks choppy? Choose a lower picture quality here.");
    }

    private Button Welcome() => Shown(Hud).OfType<Button>().FirstOrDefault(b => b.Text.Replace('\n', ' ') == Texts.T("New here? Click here for a short tutorial."));

    // --- the lessons ---

    private Button Choice(string text) => Shown(Tour.Card).OfType<Button>().FirstOrDefault(b => b.Text == text);

    private async Task Lesson(Func<Task> test)
    {
        try { await test(); }
        finally
        {
            if (Tour.IsRunning) Tour.Stop();
            Hud.Overlay.CloseAll();
            foreach (var toast in Hud.Toasts.GetChildren()) toast.QueueFree();
            _main.Camera.Reset(); _main.Camera.Snap(); await Frames();
        }
    }

    // many options are hidden
    private static TreeDesign Odd()
    {
        var odd = Presets.All[0].Design();
        odd.Tree.Style = TreeStyle.Planks; odd.Topper.Type = TopperType.None; odd.Base.Stand = StandType.None; odd.Base.Skirt = false; odd.Scene.Setting = SettingType.Forest;
        odd.Ornaments = [new() { Type = OrnamentType.CandyCane, Enabled = false, Size = 7.3f, From = 0.123f }]; odd.Lights = [new() { Path = LightPath.Scattered }];
        return odd;
    }

    /// <summary>Every step of every lesson with this design: what is shown is put back.</summary>
    private async Task EveryLesson(TreeDesign design)
    {
        Session.Start(design, null); await Frames();
        string before = Session.Json;
        foreach (var section in Enum.GetValues<DesignPanel.Section>())
        {
            Hud.StartLesson(section); await Frames(5);
            int steps = Lessons.Of(section).Length, shows = 0;
            for (int i = 0; i < 20 && Choice("Next") != null; i++)
            {
                string at = $"{design.Name}, {section} {Tour.State.Index + 1}";
                var card = Tour.Card.GetGlobalRect();
                Check(Tour.Targets.Length > 0 && Tour.Targets.All(t => t.IsVisibleInTree() && Hud.Panel.Shows(t) && !t.GetGlobalRect().Intersects(card)), $"{at}: what it is about cannot be seen");
                if (Choice("Show me") != null)
                {
                    Tour.Demonstrate(); await Frames(2); bool moves = Session.Json != before;
                    for (int k = 0; k < 12 && !moves; k++) { await Seconds(0.1); moves = Session.Json != before; }
                    Check(moves && Tour.IsDemonstrating && Choice("Stop") != null, $"{at}: Show me shows nothing");
                    Tour.StopDemo(); await Frames(2); shows++;
                    Check(!Tour.IsDemonstrating && Session.Json == before && !Session.CanUndo && !Session.IsDragging && !Session.IsDirty, $"{at}: Show me leaves something behind");
                }
                Tour.Turn(1); await Frames(5);
            }
            Check(Tour.State.Index == steps && Choice("Done") != null && Choice("Put it back") == null && Choice("Next: " + (section + 1)) != null == (section < DesignPanel.Section.Scene), $"{design.Name}, {section}: the lesson does not come to its end");
            Check(shows > 0 || design.Name == Presets.BareTree.Design().Name || section == DesignPanel.Section.Garlands, $"{design.Name}, {section}: nothing is ever shown");
            Tour.Stop();
        }
    }

    private async Task LessonMistakes()
    {
        Session.Start(Presets.All[0].Design(), null); await Frames();
        string before = Session.Json;
        // to its end by itself
        Hud.ShowTutorials(); await Frames(3);
        Click(Middle(Shown(Hud.Overlay).OfType<Button>().First(b => b.Text == "Tree"))); await Frames(5);
        Check(Tour.State?.Lesson == DesignPanel.Section.Tree && !Hud.Overlay.IsOpen, "the choice of a lesson does not start it");
        // a double click on Show me does not stop it at once, and the type takes its colors along
        await Seconds(0.6); var show = Middle(Choice("Show me")); Click(show); await Frames(2); Click(Middle(Choice("Stop"))); await Seconds(0.3);
        Check(Tour.IsDemonstrating && Session.Design.Tree.Style != TreeStyle.Fir && DesignRules.Same(Session.Design.Tree.Color, TreeStyles.DefaultColor(Session.Design.Tree.Style)), "a double click ends the demonstration, or the other type has the old color");
        await Seconds(0.4); Click(Middle(Choice("Stop"))); await Frames(2);
        Check(!Tour.IsDemonstrating && Session.Json == before, "Stop does not stop it");
        Tour.Turn(1); await Frames(5);
        Tour.Demonstrate();
        for (int i = 0; i < 60 && Session.Design.Tree.Height > 1.4f; i++) await Seconds(0.05);
        Check(Session.Design.Tree.Height < 1.5f && Hud.Panel.InspectorOf(DesignPanel.Section.Tree).Rows.OfType<NumberRow>().First(r => r.Property.Name == "Height").Slider.Value < 1.5, "the slider does not move with the tree");
        for (int i = 0; i < 100 && Tour.IsDemonstrating; i++) await Seconds(0.1);
        Check(!Tour.IsDemonstrating && Session.Json == before && !Session.CanUndo, "a demonstration does not end where it began");
        // an earlier step can still be undone, and the user's own value is not lost
        Session.Design.Tree.Height = 1.7f; Session.Edited(); string mine = Session.Json;
        Tour.Demonstrate(); await Seconds(0.3); Press(Key.Z, true); await Frames();
        Check(Session.Json == before && !Session.CanUndo, "undo during a demonstration does not undo the last change");
        // what was undone can still be redone after looking at something
        Tour.Demonstrate(); await Seconds(0.3); Tour.StopDemo();
        Check(Session.CanRedo && Session.Json == before, "a demonstration forgets what was undone");
        Session.Redo(); Check(Session.Json == mine, "the user's change is lost");
        // a file dropped into the window comes without a click
        Tour.Demonstrate(); await Seconds(0.3); Hud.Accept(Presets.All[2].Design().ToJson(), false); Session.Undo(); await Frames(3);
        Check(Session.Json == mine && Tour.State.Before == before, "a dropped file keeps values from the demonstration, or the lesson forgets how it began");
        // whoever takes the slider begins from the own value
        Tour.Demonstrate(); await Seconds(0.3);
        var slider = Hud.Panel.InspectorOf(DesignPanel.Section.Tree).Rows.OfType<NumberRow>().First(r => r.Property.Name == "Height").Slider;
        Click(Middle(slider)); await Frames(3); Session.Undo(); await Frames();
        Check(!Tour.IsDemonstrating && Session.Json == mine, "a click on the slider in the middle of it keeps a value from the demonstration");
        // turning the view does not end it
        Tour.Demonstrate(); await Seconds(0.2); Drag(Tour.HandPlace, Tour.HandPlace + new Vector2(60, 0)); await Frames();
        Check(Tour.IsDemonstrating, "turning the view ends a demonstration");
        // another language, another design, the end of the interface
        _main.Speak(Texts.Find("de")); await Frames(5);
        Check(Session.Json == mine && Tour.IsShown && Tour.State.Lesson == DesignPanel.Section.Tree && !Shown(Tour.Card).OfType<Button>().Any(b => b.Text == "Next"), "the lesson does not go on in another language, or keeps what it showed");
        _main.Speak(Texts.Find("en")); await Frames(5);
        Tour.Demonstrate(); await Seconds(0.3); Session.Load(Presets.All[1].Design()); string other = Session.Json; await Seconds(0.3);
        Check(!Tour.IsDemonstrating && Session.Json == other, "a demonstration changes a design that was opened meanwhile");
        // somewhere else: it points to the way back
        Hud.Panel.Open(DesignPanel.Section.Scene); await Frames(3);
        Check(Tour.Target == Hud.Panel.TabOf(DesignPanel.Section.Tree), "the section of the lesson is not pointed at");
        Tour.Turn(1); await Frames(5);
        Check(Hud.Panel.Current == DesignPanel.Section.Tree, "the next step does not open its section");
        Hud.Panel.Toggle(); Tour.Turn(1); await Frames(5);
        Check(Hud.Panel.IsOpen, "the next step does not open the panel");
        Press(Key.H); await Frames(3); Check(!Tour.IsShown, "the lesson stays when the interface is hidden"); Press(Key.H); await Frames(3);
        // changes can be put back at the end
        Session.Design.Tree.Snow = 0.7f; Session.Edited(); string changed = Session.Json;
        for (int i = 0; i < 20 && Choice("Next") != null; i++) { Tour.Turn(1); await Frames(3); }
        Check(Choice("Put it back") != null, "the changes cannot be put back");
        if (Choice("Put it back") is { } back) { await Seconds(0.6); Click(Middle(back)); await Frames(4); }
        Check(Session.Json == other && Choice("Put it back") == null, "the changes are not put back");
        Session.Undo(); Check(Session.Json == changed, "putting back cannot be undone"); await Frames(3);
        Tour.Turn(-1); await Frames(3); Check(Choice("Next") != null, "from the end it does not go back");
        Tour.Turn(1); await Seconds(0.6); Click(Middle(Choice("Next: Ornaments"))); await Frames(5);
        Check(Tour.State.Lesson == DesignPanel.Section.Ornaments && Tour.State.Index == 0 && Hud.Panel.Current == DesignPanel.Section.Ornaments, "the next lesson does not follow");
        // back from another section, at a step far down
        while (Tour.State.Index < Lessons.Of(DesignPanel.Section.Ornaments).Length - 1) Tour.Turn(1);
        await Frames(5); Hud.Panel.Open(DesignPanel.Section.Lights); await Frames(3); Hud.Panel.Open(DesignPanel.Section.Ornaments); await Frames(6);
        Check(Hud.Panel.Shows(Tour.Target) && Tour.Target is OptionRow, "after another section its options are out of sight");
        // hanging by hand meanwhile: what is said fits, nothing is shown, Esc ends only the hanging
        Hud.Hang.Turn(true); await Frames(4);
        Check(Tour.Target == Hud.Panel.HangButton && Choice("Show me") == null && Shown(Tour.Card).OfType<Label>().Any(l => l.Text == "Click on the tree."), "the lesson does not fit to hanging by hand");
        Press(Key.Escape); await Frames(4); Check(Tour.IsShown && !Hud.Hang.On && Tour.Target is OptionRow, "Esc does not go back from hanging to the lesson");
        // the lower and the upper end move together, and never past each other
        Session.Load(Presets.All[0].Design()); Hud.StartLesson(DesignPanel.Section.Ornaments);
        while (Tour.State.Index < Lessons.Of(DesignPanel.Section.Ornaments).Length - 2) Tour.Turn(1);
        await Frames(4); Tour.Demonstrate(); float gap = 1, highest = 0;
        for (int i = 0; i < 150 && Tour.IsDemonstrating; i++) { await Seconds(0.05); var set = Session.Design.Ornaments[0]; gap = Math.Min(gap, set.To - set.From); highest = Math.Max(highest, set.From); }
        Check(gap > 0.2f && highest > 0.6f && !Tour.IsDemonstrating, $"From and To are {gap} apart, From reaches {highest}");
        // another set, without the options that the card is about
        var lights = Presets.All[0].Design(); lights.Lights = [new(), new() { Path = LightPath.Scattered }];
        Session.Load(lights); Hud.StartLesson(DesignPanel.Section.Lights); Hud.Panel.LayersOf(DesignPanel.Section.Lights).Select(0);
        while (Choice("Next") != null && Tour.Target is not OptionRow { Property.Name: "Turns" }) { Tour.Turn(1); await Frames(4); }
        Hud.Panel.LayersOf(DesignPanel.Section.Lights).Select(1); await Frames(5);
        Check(Tour.Target is OptionRow { Property.Name: "Path" }, "the card explains an option that the other set does not have");
        // saving is not a change
        Hud.StartLesson(DesignPanel.Section.Topper); Session.Design.Name = "Nonna"; Session.Edited();
        while (Choice("Next") != null) { Tour.Turn(1); await Frames(3); }
        Check(Choice("Done") != null && Choice("Put it back") == null, "another name counts as a change of the tree");
        Session.Design.Tree.Snow = 0.6f; Session.Edited(); await Seconds(0.6);
        if (Choice("Put it back") is { } undo) Click(Middle(undo)); await Frames(3);
        Check(Session.Design.Name == "Nonna" && Session.Design.Tree.Snow < 0.5f, "putting back takes the name away");
        // a double click on what opens a window does not close it again
        Hud.ShowTutorials(); await Frames(3);
        Hud.GetViewport().PushInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Pressed = true, DoubleClick = true, Position = new(5, Hud.Size.Y - 5), GlobalPosition = new(5, Hud.Size.Y - 5) }); await Frames(3);
        Check(Hud.Overlay.IsOpen, "a double click closes the window that it opened"); Hud.Overlay.CloseAll(); await Frames(3);
        // the options that the card is about go away
        Session.Load(Presets.All[0].Design()); Hud.StartLesson(DesignPanel.Section.Topper); Tour.Turn(1); await Frames(3);
        Check(Tour.State.Index == 1, "the lesson about the topper does not go on");
        Session.Design.Topper.Type = TopperType.None; Session.Edited(); await Frames(4);
        Check(Tour.State.Index == 0 && Tour.Target != null, "the card explains options that are not there");
        // it begins with the whole tree in sight, and the turntable turns it back
        _main.Camera.Yaw = 90; _main.Camera.Zoom = 2; Hud.StartLesson(DesignPanel.Section.Scene); await Frames(3);
        Check(Mathf.Abs(_main.Camera.Yaw) < 1 && _main.Camera.Zoom == 1, "a lesson begins with a view in which its things may not be seen");
        while (Choice("Next") != null && Tour.Target is not OptionRow { Property.Name: "Turntable" }) { Tour.Turn(1); await Frames(4); }
        Tour.Demonstrate(); for (int i = 0; i < 30 && _main.Camera.Yaw < 2; i++) await Seconds(0.1);
        float turned = _main.Camera.Yaw; Tour.StopDemo();
        Check(turned >= 2 && Mathf.Abs(_main.Camera.Yaw) < 1, "the turntable leaves the view turned");
        Tour.Demonstrate(); await Seconds(0.3); Drag(Tour.HandPlace, Tour.HandPlace + new Vector2(-200, 0)); await Frames();
        turned = _main.Camera.Yaw; Tour.StopDemo();
        Check(Mathf.Abs(turned) > 20 && Mathf.Abs(_main.Camera.Yaw - turned) < 1, "the view that the user has turned to is lost");
        // an empty list: only one card says so
        Session.Load(Presets.BareTree.Design()); Hud.StartLesson(DesignPanel.Section.Ornaments); await Frames(4);
        Tour.Turn(1); await Frames(4); Check(Choice("Next") == null && Choice("Done") != null, "an empty list says the same thing again and again");
        // the first set is added in the middle of the lesson
        Session.Load(Presets.BareTree.Design()); Hud.StartLesson(DesignPanel.Section.Lights); await Frames(4);
        Tour.Turn(1); await Frames(5);
        Check(Tour.Target == Hud.Panel.LayersOf(DesignPanel.Section.Lights).AddButton && Choice("Show me") == null, "with an empty list the button that adds is not pointed at");
        Click(Middle(Tour.Target)); await Frames(6);
        Check(Tour.Target is OptionRow { Property.Name: "Bulb" } && Hud.Panel.Shows(Tour.Target) && Choice("Show me") != null, "after adding a set the lesson does not go on");
        Tour.Demonstrate(); await Seconds(0.2); Press(Key.Escape); await Frames(3);
        Check(!Tour.IsRunning && Session.Design.Lights.Count == 1 && Session.Design.Lights[0].Bulb == BulbType.Mini, "Esc does not end the lesson, or keeps what it showed");
    }

    private async Task TourInAnotherLanguage()
    {
        foreach (var step in Enum.GetValues<TourStep>())
        {
            Tour.Begin(); Tour.Enter(step); await Frames(2);
            if (step == TourStep.New) Press(Key.R);
            await Frames(1);
            var state = Tour.State; bool isDone = state.IsDone;
            _main.Speak(Texts.Find("de")); await Frames(4);
            Check(Tour.State == state && At(step, isDone) && Tour.IsShown, $"{step} does not go on in another language");
            Check(Shown(Tour.Card).OfType<Button>().Any(b => b.Text is "Überspringen" or "Weiter" or "Fertig"), $"{step} is not translated");
            if (step == TourStep.Hang) { Session.Design.Placed.Add(new()); Session.Edited(); Check(At(step, true), "after a change of language the step cannot be finished"); Session.Undo(); }
            _main.Speak(Texts.Find("en")); await Frames(2);
        }
        Tour.Stop();
    }

    // --- the picture quality ---

    private void ChosenQuality()
    {
        const double laptop = 1366 * 768 / 1e6, fullHd = 1920 * 1080 / 1e6, wide = 2560 * 1440 / 1e6, fourK = 3840 * 2160 / 1e6;
        foreach (var (name, type, millions, expected) in new (string, Type, double, Quality.Levels)[]
        {
            ("Intel(R) HD Graphics 4000", Type.IntegratedGpu, laptop, Quality.Levels.UltraLow), ("Intel(R) UHD Graphics 620", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow),
            ("Intel(R) UHD Graphics", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow), ("Intel(R) UHD Graphics 770", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow),
            ("Intel(R) Iris(R) Xe Graphics", Type.IntegratedGpu, fullHd, Quality.Levels.Low), ("Intel(R) Xe Graphics (TGL GT2)", Type.IntegratedGpu, fullHd, Quality.Levels.Low), ("Intel(R) Graphics", Type.IntegratedGpu, wide, Quality.Levels.Low),
            ("Intel(R) Arc(TM) Graphics", Type.IntegratedGpu, laptop, Quality.Levels.Medium), ("Intel(R) Arc(tm) A770 Graphics (DG2)", Type.DiscreteGpu, fullHd, Quality.Levels.High),
            ("AMD Radeon(TM) Graphics", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow), ("AMD Radeon(TM) RX Vega 10 Graphics", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow), ("AMD Radeon 780M Graphics (RADV PHOENIX)", Type.IntegratedGpu, laptop, Quality.Levels.Medium),
            ("AMD Radeon R5 Graphics", Type.IntegratedGpu, laptop, Quality.Levels.UltraLow), ("AMD Radeon RX 580 Series", Type.DiscreteGpu, fullHd, Quality.Levels.Medium), ("AMD Radeon RX 7900 XTX", Type.DiscreteGpu, wide, Quality.Levels.High),
            ("NVIDIA GeForce GT 710", Type.DiscreteGpu, fullHd, Quality.Levels.UltraLow), ("NVIDIA GeForce MX150", Type.DiscreteGpu, fullHd, Quality.Levels.UltraLow), ("NVIDIA GeForce GTX 1050 Ti", Type.DiscreteGpu, fullHd, Quality.Levels.Low),
            ("NVIDIA GeForce GTX 1060 6GB", Type.DiscreteGpu, fullHd, Quality.Levels.Medium), ("NVIDIA GeForce RTX 3060 Laptop GPU", Type.DiscreteGpu, fullHd, Quality.Levels.High), ("NVIDIA GeForce RTX 3060", Type.DiscreteGpu, fourK, Quality.Levels.Medium),
            ("NVIDIA GeForce RTX 5070 Ti", Type.DiscreteGpu, fourK, Quality.Levels.High), ("NVIDIA GeForce RTX 4090/PCIe/SSE2", Type.DiscreteGpu, fourK, Quality.Levels.High),
            ("AMD Radeon VII", Type.DiscreteGpu, fullHd, Quality.Levels.High), ("AMD Radeon (TM) R7 370 Series", Type.DiscreteGpu, fullHd, Quality.Levels.Low), ("AMD Radeon HD 7900 Series", Type.DiscreteGpu, fullHd, Quality.Levels.Low), ("Radeon RX550/550 Series", Type.DiscreteGpu, fullHd, Quality.Levels.Low),
            ("Radeon (TM) Pro WX 3200 Series", Type.DiscreteGpu, fullHd, Quality.Levels.Low), ("Radeon Pro 5500M", Type.DiscreteGpu, fullHd, Quality.Levels.Medium), ("AMD Radeon(TM) R5 Graphics", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow), ("AMD Radeon(TM) Vega 8 Graphics", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow),
            ("NVIDIA RTX 500 Ada Generation Laptop GPU", Type.DiscreteGpu, fullHd, Quality.Levels.Low), ("NVIDIA RTX A500 Laptop GPU", Type.DiscreteGpu, fullHd, Quality.Levels.Low), ("NVIDIA RTX 5000 Ada Generation Laptop GPU", Type.DiscreteGpu, fullHd, Quality.Levels.High),
            ("NVIDIA GeForce GTX 680", Type.DiscreteGpu, fullHd, Quality.Levels.Low), ("NVIDIA TITAN Xp", Type.DiscreteGpu, fullHd, Quality.Levels.High), ("NVIDIA GeForce RTX 5060", Type.DiscreteGpu, fullHd, Quality.Levels.High),
            ("llvmpipe (LLVM 15.0.7, 256 bits)", Type.Cpu, laptop, Quality.Levels.UltraLow), ("Microsoft Basic Render Driver", Type.Cpu, fullHd, Quality.Levels.UltraLow),
            ("", Type.Other, fullHd, Quality.Levels.UltraLow), ("Something new", Type.DiscreteGpu, fullHd, Quality.Levels.Low), ("Something new", Type.IntegratedGpu, fullHd, Quality.Levels.UltraLow),
        })
        {
            double power = AutoQuality.PowerOf(name, type); var chosen = AutoQuality.Choose(power, millions);
            Check(chosen == expected, $"\"{name}\" with {millions:0.0} million pixels gets {chosen}, not {expected} (power {power})");
        }
        Check(AutoQuality.PowerOf("Intel(R) Graphics", Type.IntegratedGpu, "Intel(R) N150") < 0.4, "a small processor counts as a large one");
        for (double millions = 0.5; millions < 9; millions += 0.5)
            foreach (var level in Enum.GetValues<Quality.Levels>().Skip(1)) Check(AutoQuality.Time(level, millions) > AutoQuality.Time(level - 1, millions), $"{level} is not slower than the level under it");
        // a small window is drawn with all its pixels only where that is cheap
        var before = Quality.Level;
        foreach (var level in Enum.GetValues<Quality.Levels>())
        {
            Quality.Set(level);
            foreach (var size in new Vector2I[] { new(1000, 620), new(1920, 1080), new(3840, 2160), new(0, 0) })
                Check(Quality.ScaleFor(size) is var scale and > 0.3f and <= 1 && (level < Quality.Levels.High || scale == 1), $"{level} at {size} is drawn at {Quality.ScaleFor(size)}");
        }
        Quality.Set(before);
    }

    // a file is made for someone else's computer: what this one can show does not matter
    private async Task ModelAtAnyQuality()
    {
        var before = Quality.Level; var design = Presets.Find("Midnight glass").Design();
        design.Garlands.Add(new() { Type = GarlandType.Tinsel });
        Session.Load(design);
        foreach (var detail in Enum.GetValues<ModelDetail>())
        {
            var sizes = new List<int>();
            foreach (var level in new[] { Quality.Levels.High, Quality.Levels.UltraLow })
            {
                Quality.Set(level); await Frames(3);
                sizes.Add((await Task.Run(ModelBuilder.Gather(_main.Stage, new() { Detail = detail }).Build)).Triangles);
            }
            Check(sizes[0] == sizes[1], $"{detail}: a 3D model has {sizes[0]} triangles at high quality and {sizes[1]} at the lowest");
        }
        Quality.Set(before); await Frames();
    }

    // the simple shaders take the place of the others, and leave it again
    private async Task SimpleShaders()
    {
        var before = Quality.Level;
        foreach (var preset in new[] { "Classic", "Winter forest", "Midnight glass", "Retro aluminium" })
        {
            Session.Load(Presets.Find(preset).Design()); await Frames();
            Quality.Set(Quality.Levels.High); await Frames(3);
            var shaders = Used().ToList(); var usual = shaders.Select(s => s.Code).ToList();
            Quality.Set(Quality.Levels.UltraLow); await Frames(3);
            Check(shaders.Count > 5 && Used().All(s => s.Code.StartsWith("#define LITE\n") && s.ResourcePath.StartsWith("res://Shaders/")), $"{preset}: the shaders are not the simple ones");
            Quality.Set(Quality.Levels.Low); await Frames(3);
            Check(Used().All(s => !s.Code.Contains("#define LITE")) && shaders.Select(s => s.Code).SequenceEqual(usual), $"{preset}: the shaders are not what they were");
        }
        Quality.Set(before); await Frames();

        IEnumerable<Shader> Used() => _main.Stage.FindChildren("*", "", true, false).OfType<MeshInstance3D>().SelectMany(m => Enumerable.Range(0, m.Mesh?.GetSurfaceCount() ?? 0).Select(m.GetActiveMaterial))
            .Concat(_main.Stage.FindChildren("*", "", true, false).OfType<GeometryInstance3D>().Select(g => g.MaterialOverride)).OfType<ShaderMaterial>().Select(m => m.Shader).Distinct();
    }
}
