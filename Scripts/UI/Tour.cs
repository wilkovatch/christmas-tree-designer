using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>The steps of the tour, in their order.</summary>
public enum TourStep { Turn, New, Back, Hang, Picture, End }

/// <summary>How far the tour is. Only values: it goes on in an interface that was made again in another language.</summary>
public sealed class TourState
{
    public TourStep Step;
    /// <summary>The user has done what the step asks for.</summary>
    public bool IsDone;
    /// <summary>What there was when the step began: pixels dragged so far, the design, and how many ornaments were hung by hand.</summary>
    public float Dragged;
    public string Before;
    /// <summary>That design was not saved anywhere.</summary>
    public bool IsUnsaved;
    public int Placed;
    /// <summary>The file of the picture that was taken, or null.</summary>
    public string Picture;
    /// <summary>The section that a lesson is about, or null in the first steps, and the step of the lesson.</summary>
    public DesignPanel.Section? Lesson;
    public int Index;
    /// <summary>In a lesson: the design as it was last, and the designs that were opened meanwhile, with <see cref="Before"/> until then.</summary>
    public string Seen;
    public readonly List<(string From, string Before, string To)> Loads = new();
}

/// <summary>
/// Shows the first steps on the real tree: a card says one thing to do, a ring or a hand shows where. It only watches: everything
/// else can be used meanwhile, every step can be skipped, and Esc or the cross ends it at any time.
/// </summary>
public partial class Tour : Control
{
    public const float Width = 330;

    public TourState State { get; private set; }
    public bool IsRunning => State != null;
    public bool IsShown => IsRunning && _card.Visible;
    /// <summary>The height that the card takes at the bottom.</summary>
    public float Room { get; private set; }
    public Glass Card => _card;
    /// <summary>What the ring is around, or null; with several things, the first of them.</summary>
    public Control Target => Targets.Length > 0 ? Targets[0] : null;
    public Control[] Targets { get; private set; } = [];
    /// <summary>The interface has to make room for it, or has room again.</summary>
    public event Action Changed;
    public event Action Ended;

    private const float DragWanted = 120, HandSize = 44;
    private const int Dots = (int)TourStep.End;

    private readonly Hud _hud;
    private readonly Session _session;
    private readonly OrbitCamera _camera;
    private readonly Glass _card = new(14, 16, 0.95f) { Visible = false };
    private readonly Control _mark = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly StyleBoxFlat _ring = Skin.Box(Colors.Transparent, 12, 0, 0, Skin.Gold, 3), _rim = Skin.Box(Colors.Transparent, 14, 0, 0, new Color(Skin.Night, 0.8f), 2);
    private string _written;
    private bool _hand;
    private double _time, _wait, _entered, _away;

    public Tour(Hud hud, Session session, OrbitCamera camera)
    {
        _hud = hud; _session = session; _camera = camera;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _mark.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        _mark.Draw += DrawMark;
        AddChild(_mark); AddChild(_card);
        _session.Listen(this, OnChanged);
    }

    /// <summary>Starts at the beginning, or goes on with a state from another interface.</summary>
    public void Begin(TourState state = null)
    {
        State = state ?? new();
        if (State.Lesson is { } section) { _lesson = Lessons.Of(section); _reveals = 4; }
        else if (state == null) Enter(TourStep.Turn); else _wait = WaitAfter(State.Step);
        _card.Modulate = new(1, 1, 1, 0);
        _card.CreateTween().TweenProperty(_card, "modulate:a", 1f, 0.2);
        Follow();
    }

    /// <summary>Starts a step.</summary>
    public void Enter(TourStep step)
    {
        // the camera and the design go on counting: what counts is what comes from now on
        State.Dragged = _camera.Dragged; State.Placed = _session.Design.Placed.Count;
        if (step is TourStep.Turn or TourStep.New) Remember();
        State.Step = step;
        State.IsDone = step == TourStep.Back && (_session.Json == State.Before || !_session.CanUndo);
        _wait = WaitAfter(step); _entered = _time;
    }

    private void Remember() => (State.Before, State.IsUnsaved) = (_session.Json, _session.IsDirty);

    private static double WaitAfter(TourStep step) => step == TourStep.Turn ? 0.6 : 2;

    public void Next()
    {
        if (State.Step == TourStep.Hang) _hud.Hang.Turn(false);
        // without a new tree there is nothing to go back from
        Enter(State.Step == TourStep.New && !State.IsDone ? TourStep.Hang : State.Step + 1);
        Follow();
    }

    /// <summary>Ends it. Only who is done with the picture leaves the photo mode too.</summary>
    public void Stop(bool leavesPhoto = false)
    {
        if (!IsRunning) return;
        StopDemo();
        bool atEnd = State.Lesson != null ? AtLessonEnd : State.Step == TourStep.End;
        State = null; Targets = [];
        _written = null;
        Follow();
        if (leavesPhoto) _hud.ClosePhoto();
        if (!atEnd) _hud.Toasts.Show(F("You find this again under “{0}”.", T("Help")), "help");
        Ended?.Invoke();
    }

    /// <summary>A picture was saved. True when the tour was waiting for it and says so itself.</summary>
    public bool Took(string path)
    {
        if (!IsRunning || State.Lesson != null || State.Step != TourStep.Picture) return false;
        Enter(TourStep.End);
        State.Picture = path;
        Follow();
        return true;
    }

    private void OnChanged(bool replaced)
    {
        if (!IsRunning) return;
        if (State.Lesson != null)
        {
            if (_changes) return;
            // something else has changed the design meanwhile: its values are not the ones from before any more
            _demo = null;
            string now = _session.Json;
            // another design has nothing to do with what the lesson began with, until the user goes back
            if (replaced && !_session.IsGoing) { State.Loads.Add((State.Seen, State.Before, now)); State.Before = now; }
            else if (_session.IsGoing)
                foreach (var (from, before, to) in State.Loads) if (now == from) State.Before = before; else if (now == to) State.Before = to;
            State.Seen = now;
            return;
        }
        switch (State.Step)
        {
            case TourStep.New when !State.IsDone:
                if (replaced && !_session.IsGoing && _session.Json != State.Before)
                {
                    State.IsDone = true;
                    // undo ends with the program: the tour asked for this, so nothing gets lost by it
                    if (State.IsUnsaved) _hud.KeepCopy(State.Before);
                }
                else Remember();
                break;
            case TourStep.Back: State.IsDone |= _session.Json == State.Before || !_session.CanUndo; break;
            case TourStep.Hang:
                if (!replaced && _session.Design.Placed.Count > State.Placed) State.IsDone = true;
                State.Placed = _session.Design.Placed.Count;
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (!IsRunning) return;
        _time += delta;
        if (_demo != null) Demonstrate(delta);
        if (IsShown && State.Lesson == null)
        {
            if (State.Step == TourStep.Turn && !_camera.IsDragged && _camera.Dragged - State.Dragged >= DragWanted) State.IsDone = true;
            // hanging goes on for as long as one likes
            if (State.IsDone && State.Step != TourStep.Hang && !_camera.IsDragged && !_card.GetGlobalRect().HasPoint(GetGlobalMousePosition()) && (_wait -= delta) <= 0) Next();
            // scrolled away: the button that the card speaks of comes back
            _away = Target == _hud.Panel.HangButton && !_hud.Panel.Shows(Target) ? _away + delta : 0;
            if (_away > 1) _hud.Panel.ScrollTo(0);
        }
        Follow();
    }

    // brings the card and the ring to where the user is now: whoever goes somewhere else is led back
    private void Follow()
    {
        bool isLesson = IsRunning && State.Lesson != null;
        bool shown = IsRunning && (_hud.Panel.IsVisibleInTree() || _hud.Photo != null && !isLesson && State.Step >= TourStep.Picture);
        float room = 0;
        if (shown)
        {
            string text;
            if (isLesson)
            {
                // the options that the card is about have gone, or another set is selected: back to one that is there
                while (_demo == null && !AtLessonEnd && State.Index > 0 && !IsUseful(Current)) State.Index--;
                var before = Targets;
                (Targets, text) = NowInLesson(); _hand = false;
                if (!Targets.SequenceEqual(before)) _reveals = 4;
                // the options have their place only after they were laid out
                if (_reveals > 0 && Targets.Length > 0) { _reveals--; _hud.Panel.Reveal(Targets[^1]); _hud.Panel.Reveal(Targets[0]); }
            }
            else
            {
                (var target, text, _hand) = Now();
                if (target != Target && target == _hud.Panel.HangButton) _hud.Panel.ScrollTo(0);
                Targets = target != null ? [target] : [];
            }
            string content = isLesson ? $"{State.Lesson} {State.Index} {_demo != null} {_demo != null || CanDemonstrate} {TitleOfLesson()} {text}" : $"{State.Step} {State.IsDone} {State.Picture} {text}";
            if (content != _written)
            {
                _written = content;
                foreach (var child in _card.GetChildren()) { _card.RemoveChild(child); child.QueueFree(); }
                if (isLesson) WriteLesson(text); else Write(text);
            }
            _card.Size = new(Width, _card.GetCombinedMinimumSize().Y);
            var free = _hud.Free;
            // a lesson leaves the part of the tree free that it is about
            bool isAbove = isLesson ? State.Lesson == DesignPanel.Section.Base : Target != null && _hud.Photo == null;
            _card.Position = new(Target == _hud.Bar.Photo ? free.End.X - Width : free.Position.X, isAbove ? free.Position.Y : free.End.Y - _card.Size.Y);
            if (!isAbove) room = _card.Size.Y + 22;
        }
        _card.Visible = shown;
        _mark.Visible = shown && !_hud.Overlay.IsOpen;
        _mark.QueueRedraw();
        if (Math.Abs(room - Room) < 0.5f) return;
        Room = room;
        Changed?.Invoke();
    }

    private (Control Target, string Text, bool Hand) Now()
    {
        switch (State.Step)
        {
            case TourStep.Turn: return (null, T("Turn the tree: press on it, hold, and slide."), !State.IsDone);
            case TourStep.New: return (_hud.Bar.Surprise, T("Click here for a whole new tree. You can go back to yours."), false);
            case TourStep.Back: return (_hud.Bar.Undo, State.IsDone ? T("You can always go back.") : T("Don't like it? This arrow takes you back."), false);
            case TourStep.Hang:
                if (State.IsDone) return (null, T("Lovely! Hang more if you like."), false);
                if (!_hud.Panel.IsOpen || _hud.Panel.Current != DesignPanel.Section.Ornaments) return (_hud.Panel.TabOf(DesignPanel.Section.Ornaments), T("Now hang something yourself: click here."), false);
                return _hud.Hang.On ? (null, T("Click on the tree."), true) : (_hud.Panel.HangButton, T("And now here."), false);
            case TourStep.Picture:
                return _hud.Photo is { } photo ? (photo.Shutter, T("And now here."), false) : (_hud.Bar.Photo, T("Take a picture of your tree: click here."), false);
            default: return (null, State.Picture != null ? T("Your picture is saved.") : T("Your tree will be here next time too."), false);
        }
    }

    private void Write(string text)
    {
        var rows = new VBoxContainer().Gap(12);
        var top = new HBoxContainer().Gap(4);
        var words = new VBoxContainer().Gap(6).Fill();
        words.AddChild(Line(text, 17, Skin.Text));
        if (State.Picture != null) words.AddChild(Line(T("Your tree will be here next time too."), 14, Skin.Muted));
        top.AddChild(words);
        top.AddChild(Cross());
        rows.AddChild(top);

        var bottom = new HBoxContainer().Gap(8);
        var dots = new Control { CustomMinimumSize = new(Dots * 14, 14), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
        int step = (int)State.Step;
        dots.Draw += () => { for (int i = 0; i < Dots; i++) dots.DrawCircle(new(6 + 14 * i, 7), i == step ? 4.5f : 3.5f, i <= step ? Skin.Gold : new Color(Skin.Muted, 0.35f), antialiased: true); };
        if (State.Step == TourStep.End)
        {
            // there is more to learn, and more to say than fits beside the dots
            var end = new HFlowContainer { Alignment = FlowContainer.AlignmentMode.End };
            end.AddThemeConstantOverride("h_separation", 8); end.AddThemeConstantOverride("v_separation", 8);
            if (State.Picture is { } path) end.AddChild(Choice(T("Show", "file"), false, () => OS.ShellShowInFileManager(path)));
            end.AddChild(Choice(T("More tutorials"), false, () => { Stop(true); _hud.ShowTutorials(); }));
            end.AddChild(Choice(T("Done"), true, () => Stop(true)));
            rows.AddChild(end);
            _card.AddChild(rows);
            return;
        }
        bottom.AddChild(dots);
        bottom.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore }.Fill());
        bottom.AddChild(State.IsDone ? Choice(T("Next"), true, GoOn) : Choice(T("Skip"), false, GoOn));
        rows.AddChild(bottom);
        _card.AddChild(rows);

        // the button of the next step is in the same place: a late or second click does not mean that one
        void GoOn() { if (_time - _entered > 0.6) Next(); }
    }

    private static Label Line(string text, int size, Color color, float width = Width - 28 - 32 - 4)
    {
        var label = Skin.Label(text, size, color);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart; label.CustomMinimumSize = new(width, 0);
        return label;
    }

    private static Button Choice(string text, bool isMain, Action act)
    {
        var button = Skin.Button(text, null, isMain ? Skin.Primary : null);
        button.CustomMinimumSize = new(76, 34); button.Pressed += act;
        return button;
    }

    private Button Cross()
    {
        var close = Skin.IconButton("close", Tip(T("Close"), "Esc"), 28);
        close.SizeFlagsVertical = SizeFlags.ShrinkBegin; close.Pressed += () => Stop();
        return close;
    }

    /// <summary>Where the hand shows what to do with the tree: in the middle of the free part.</summary>
    public Vector2 HandPlace => new((1 + _camera.Covered) / 2 * Size.X, Size.Y * 0.52f);

    private void DrawMark()
    {
        float beat = 0.5f + 0.5f * Mathf.Sin((float)_time * 4);
        if (Targets.Length > 0 && (State.Lesson != null || !State.IsDone) && Array.TrueForAll(Targets, t => IsInstanceValid(t) && t.IsVisibleInTree() && _hud.Panel.Shows(t)))
        {
            var rect = _hud.Panel.PartOf(Targets[0]);
            foreach (var other in Targets) rect = rect.Merge(_hud.Panel.PartOf(other));
            _ring.BorderColor = new Color(Skin.Gold, 0.55f + 0.45f * beat);
            _mark.DrawStyleBox(_rim, rect.Grow(8)); _mark.DrawStyleBox(_ring, rect.Grow(5));
        }
        if (!_hand || _camera.IsDragged) return;
        var at = HandPlace;
        if (State.Step == TourStep.Turn) at.X += 70 * Mathf.Sin((float)_time * 1.6f);
        else
        {
            at.Y += 5 * beat;
            _mark.DrawArc(at, 32 + 14 * beat, 0, Mathf.Tau, 48, new Color(Skin.Gold, 0.8f * (1 - beat)), 2.5f, true);
        }
        _mark.DrawCircle(at, 31, new Color(Skin.Night, 0.62f), antialiased: true);
        _mark.DrawTextureRect(Icons.Get("hang"), new Rect2(at - Vector2.One * HandSize / 2, Vector2.One * HandSize), false, Skin.GoldBright);
    }
}
