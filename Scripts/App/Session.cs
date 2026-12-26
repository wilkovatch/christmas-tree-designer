using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The design being edited, with undo. The interface changes <see cref="Design"/> in place and then calls
/// <see cref="Edited"/>; a step of undo is the design's JSON, so nothing can be forgotten.
/// </summary>
public sealed class Session
{
    public const int MaxSteps = 200;

    /// <summary>A state to go back to: the design and the file it belongs to (null when it was never saved).</summary>
    private sealed record State(string Json, string File);

    public TreeDesign Design { get; private set; }
    public string File => _now.File;
    /// <summary>Whether it is different from what was loaded or saved last.</summary>
    public bool IsDirty => !_saved.TryGetValue(_now.File ?? "", out var json) || json != _now.Json;
    /// <summary>In the middle of a drag, whose end is one step of undo.</summary>
    public bool IsDragging => _step != null;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public string Json => _now.Json;
    /// <summary>The change that is told now is an undo or redo.</summary>
    public bool IsGoing { get; private set; }

    /// <summary>After every change. The argument is true when <see cref="Design"/> is another object than before.</summary>
    public event Action<bool> Changed;

    /// <summary>Calls a listener after every change for as long as a node is in the tree: the interface is made again when the language changes.</summary>
    public void Listen(Node owner, Action<bool> listener)
    {
        Changed += listener;
        owner.TreeExiting += () => Changed -= listener;
    }

    private readonly List<State> _undo = new(), _redo = new();
    private readonly Dictionary<string, string> _saved = new();
    private State _now;
    private string _step;
    // what the step that is going on has pushed out, in case it comes back to where it began
    private List<State> _undone = new();
    private State _oldest;

    public Session(TreeDesign design) => Start(design, null);

    /// <summary>Begins again with a design, without undo.</summary>
    public void Start(TreeDesign design, string file)
    {
        _undo.Clear(); _redo.Clear(); _step = null;
        Design = design;
        _now = new(design.ToJson(), file);
        _saved[file ?? ""] = _now.Json;
        Changed?.Invoke(true);
    }

    /// <summary>Tells whether a design from the last run was saved then: it is compared with its file, or with the preset it came from.</summary>
    public void Restore(string file)
    {
        _saved.Clear();
        if (file != null && DesignFiles.TryLoad(file, out var saved, out _)) { _now = _now with { File = file }; _saved[file] = saved.ToJson(); }
        else if (Presets.All.Append(Presets.BareTree).Any(preset => preset.Is(Design))) _saved[""] = _now.Json;
    }

    /// <summary>
    /// Call it after changing the design. Changes with the same step name make one undo step together until
    /// <see cref="EndStep"/> (a drag); without a name each is a step of its own.
    /// </summary>
    public void Edited(string step = null)
    {
        string json = Design.ToJson();
        if (json == _now.Json) return;
        if (step == null || step != _step) Push();
        _step = step;
        _now = _now with { Json = json };
        Changed?.Invoke(false);
    }

    /// <summary>The user let go. A step that came back to where it began is forgotten.</summary>
    public void EndStep()
    {
        if (_step == null) return;
        _step = null;
        if (_undo.Count > 0 && _undo[^1] == _now)
        {
            _undo.RemoveAt(_undo.Count - 1);
            if (_oldest != null) _undo.Insert(0, _oldest);
            _redo.AddRange(_undone);
        }
        Changed?.Invoke(false);
    }

    /// <summary>Replaces the design as one step: a preset, a file, a pasted one.</summary>
    public void Load(TreeDesign design, string file = null)
    {
        EndStep();
        var next = new State(design.ToJson(), file);
        _saved[file ?? ""] = next.Json;
        if (next != _now) Push();
        _now = next; Design = design;
        Changed?.Invoke(true);
    }

    /// <summary>Goes back to an earlier state of this design as one step; its file stays the same.</summary>
    public void Replace(string json)
    {
        EndStep();
        if (json == _now.Json) return;
        Push();
        _now = _now with { Json = json }; Design = TreeDesign.FromJson(json);
        Changed?.Invoke(true);
    }

    /// <summary>A bare tree, ready to be decorated.</summary>
    public void Reset() => Load(Presets.BareTree.Design());

    /// <summary>Remembers that the design as it is now is what the file holds.</summary>
    public void Saved(string file)
    {
        EndStep();
        _now = _now with { File = file };
        _saved[file] = _now.Json;
        Changed?.Invoke(false);
    }

    /// <summary>The file was deleted: what it held is not saved any more.</summary>
    public void Forget(string file) { if (_saved.Remove(file)) Changed?.Invoke(false); }

    public void Undo() => Go(_undo, _redo);
    public void Redo() => Go(_redo, _undo);

    private void Go(List<State> from, List<State> to)
    {
        EndStep();
        if (from.Count == 0) return;
        to.Add(_now);
        _now = from[^1]; from.RemoveAt(from.Count - 1);
        Design = TreeDesign.FromJson(_now.Json);
        IsGoing = true;
        try { Changed?.Invoke(true); }
        finally { IsGoing = false; }
    }

    private void Push()
    {
        _undone = new(_redo); _oldest = _undo.Count >= MaxSteps ? _undo[0] : null;
        _undo.Add(_now); _redo.Clear();
        if (_undo.Count > MaxSteps) _undo.RemoveAt(0);
    }
}
