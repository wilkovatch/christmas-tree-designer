using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>Visual layers: the tree and what hangs on it can be told apart from the room (reflections leave the tree out).</summary>
public static class Layers
{
    /// <summary>What is only a help on the screen and not in photos. (4 is used by the room's ceiling and the studio's backdrop.)</summary>
    public const uint Ghost = 8;
    public const uint Scenery = 1, Tree = 2;
    /// <summary>Besides Scenery: the lamps of a place, which light the tree even in pictures without the place, and what stands or lies under the tree.</summary>
    public const uint Lamps = 16, Base = 32;

    public static void Set(Node node, uint layers)
    {
        if (node is VisualInstance3D visual) visual.Layers = layers;
        foreach (var child in node.GetChildren(true)) Set(child, layers);
    }
}

/// <summary>A part of the scene that is made from some sections of the design, and made again only when those change.</summary>
public abstract partial class StagePart : Node3D
{
    /// <summary>The sections of the design it is made from, besides the tree's shape.</summary>
    protected abstract object[] Inputs(TreeDesign design);
    /// <summary>Whether the tree's shape matters (then every change of it rebuilds the part; colours, snow and sparkle are not shape).</summary>
    protected virtual bool UsesShape => true;
    /// <summary>Makes everything again. The previous children are still there: reuse or free them.</summary>
    protected abstract void Rebuild(TreeDesign design, TreeShape shape);

    private string _key;

    public bool Update(TreeDesign design, TreeShape shape, bool force)
    {
        string key = (UsesShape ? Stage.ShapeKey(design.Tree) : "") + string.Join("|", Inputs(design).Select(TreeDesign.Key));
        if (key == _key && !force) return false;
        _key = key;
        Rebuild(design, shape);
        return true;
    }

    /// <summary>Removes and frees all the children.</summary>
    protected void Clear()
    {
        foreach (var child in GetChildren()) { RemoveChild(child); child.QueueFree(); }
    }
}

/// <summary>The 3D scene of a design. Give it a design with <see cref="Show"/>; it updates what changed on the next frame.</summary>
public partial class Stage : Node3D
{
    public TreeDesign Design { get; private set; }
    public TreeShape Shape { get; private set; }
    public Foliage Foliage { get; private set; }
    public Ornaments Ornaments { get; private set; }
    public Topper Topper { get; private set; }
    public LightStrings LightStrings { get; private set; }
    public Garlands Garlands { get; private set; }
    public BaseItems BaseItems { get; private set; }
    public Setting Setting { get; private set; }
    /// <summary>After a rebuild of anything.</summary>
    public event Action Rebuilt;

    private readonly List<StagePart> _parts = new();
    private string _shapeKey;
    private bool _dirty, _force;

    public override void _Ready()
    {
        // the room is made large enough for what lies under the tree
        _parts.Add(BaseItems = new BaseItems { Name = "BaseItems" });
        _parts.Add(Setting = new Setting { Name = "Setting", Base = BaseItems });
        _parts.Add(Foliage = new Foliage { Name = "Foliage" });
        _parts.Add(Garlands = new Garlands { Name = "Garlands" });
        _parts.Add(LightStrings = new LightStrings { Name = "LightStrings" });
        _parts.Add(Ornaments = new Ornaments { Name = "Ornaments" });
        _parts.Add(Topper = new Topper { Name = "Topper" });
        foreach (var part in _parts) AddChild(part);
        Quality.Changed += OnQualityChanged;
        GetWindow().SizeChanged += Sharpen;
    }

    public override void _ExitTree() { Quality.Changed -= OnQualityChanged; GetWindow().SizeChanged -= Sharpen; }
    private void OnQualityChanged() { _dirty = _force = true; }
    private void Sharpen() { Quality.Apply(GetViewport(), GetWindow().Size); Setting.Sharpen(GetViewport().Scaling3DScale); }

    /// <summary>Shows a design (or the changes made to the one shown).</summary>
    public void Show(TreeDesign design) { Design = design; _dirty = true; }

    /// <summary>The options that change where the branches are: two trees with the same key have the same shape.</summary>
    public static string ShapeKey(TreeOptions tree)
    {
        var options = TreeDesign.CloneOf(tree);
        options.Color = options.TipColor = options.TrunkColor = options.SnowColor = Colors.White; options.Snow = options.Sparkle = 0;
        return TreeDesign.Key(options);
    }

    public override void _Process(double delta) { if (_dirty) Refresh(); }

    /// <summary>Applies the changes now instead of on the next frame.</summary>
    public void Refresh()
    {
        if (Design == null || !_dirty) return;
        _dirty = false;
        string key = ShapeKey(Design.Tree);
        var options = TreeDesign.CloneOf(Design.Tree);
        if (key != _shapeKey) { Shape = TreeShape.Build(options); _shapeKey = key; } else Shape.Options = options;
        bool any = false;
        foreach (var part in _parts) any |= part.Update(Design, Shape, _force);
        _force = false;
        Sharpen();
        if (any) Rebuilt?.Invoke();
    }
}
