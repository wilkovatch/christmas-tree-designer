using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>All the ornaments: the layers, hung automatically, and those hung by hand.</summary>
public partial class Ornaments : StagePart
{
    // the room's light only changes the materials
    protected override object[] Inputs(TreeDesign design) => new object[] { design.Ornaments, design.Placed, design.Scene.Light, design.Scene.Setting };

    /// <summary>What is on the tree: a node for each type and finish.</summary>
    public List<(MultiMeshInstance3D Node, OrnamentType Type, Finish Finish)> Batches { get; } = new();

    private readonly Dictionary<OrnamentType, OrnamentModel> _models = new();
    private readonly Dictionary<(OrnamentType, Finish), ShaderMaterial> _materials = new();
    private readonly List<Hung> _placed = new();
    private OrnamentPlacer _placer;
    private TreeShape _shape;
    private List<PlacedOrnament> _design = new();
    private Mesh _wire;
    private MultiMeshInstance3D _ghost;
    private ShaderMaterial _ghostMaterial;
    private Quality.Levels _level;
    private string _hungKey;

    protected override void Rebuild(TreeDesign design, TreeShape shape)
    {
        if (_level != Quality.Level) { _models.Clear(); _materials.Clear(); _level = Quality.Level; _hungKey = null; }
        string key = Stage.ShapeKey(design.Tree) + TreeDesign.Key(design.Ornaments) + TreeDesign.Key(design.Placed);
        if (key != _hungKey) { _hungKey = key; Hang(design, shape); }
        foreach (var material in _materials.Values) OrnamentLook.SetRoom(material, design.Scene);
    }

    private void Hang(TreeDesign design, TreeShape shape)
    {
        Clear(); Batches.Clear();
        _ghost = null; _shape = shape;
        _placer = new OrnamentPlacer(shape);
        for (int i = 0; i < design.Ornaments.Count; i++) _placer.AddLayer(design.Ornaments[i], Model(design.Ornaments[i].Type), i);
        _design = design.Placed;
        _placed.Clear();
        foreach (var ornament in design.Placed) _placed.Add(_placer.Place(ornament, Model(ornament.Type), _placed));
        _placer.MakeRoom(_placed);

        var batches = new Dictionary<(OrnamentType, Finish), OrnamentInstances>();
        var wires = new OrnamentInstances();
        var counts = _placer.Result.GroupBy(h => h.Layer).ToDictionary(g => g.Key, g => g.Count());
        var rngs = design.Ornaments.Select((layer, i) => new Rng(layer.Seed, 90 + i)).ToArray();
        foreach (var hung in _placer.Result)
        {
            var layer = design.Ornaments[hung.Layer]; var rng = rngs[hung.Layer];
            // every number is drawn for every ornament, so that one moved aside does not change the others
            float yaw = rng.Value, tilt = rng.Value, seed = rng.Value; var color = ColorOf(layer, hung, rng);
            if (hung.Size > 0) Add((layer.Type, layer.Finish), hung, Turned(hung, Model(layer.Type), yaw, tilt), color, layer.PatternColor, layer.Pattern, seed);
        }
        for (int i = 0; i < _placed.Count; i++)
        {
            var o = design.Placed[i];
            Add((o.Type, o.Finish), _placed[i], PlacedTransform(o, _placed[i]), o.Color, o.PatternColor, o.Pattern, Seed(o));
        }
        foreach (var (kind, instances) in batches)
        {
            if (!_materials.TryGetValue(kind, out var material)) _materials[kind] = material = OrnamentLook.Material(kind.Item2, Model(kind.Item1));
            using var multimesh = instances.ToMultiMesh(Model(kind.Item1).Mesh);
            var node = new MultiMeshInstance3D { Multimesh = multimesh, MaterialOverride = material,
                CastShadow = kind.Item2 == Finish.Glass ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On };
            AddChild(node); Batches.Add((node, kind.Item1, kind.Item2));
        }
        using var wire = wires.ToMultiMesh(_wire ??= WireMesh());
        if (wires.Count > 0) AddChild(new MultiMeshInstance3D { Multimesh = wire, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Layers.Set(this, Layers.Tree);

        void Add((OrnamentType, Finish) kind, in Hung hung, Transform3D place, Color color, Color second, Pattern pattern, float seed)
        {
            if (!batches.TryGetValue(kind, out var batch)) batches[kind] = batch = new();
            batch.Add(place, color, second, pattern, seed);
            // bent out over the twig, then down; bunches are tied straight to their common point
            var corner = new Vector3(hung.Top.X, Math.Max(hung.Hook.Y, hung.Top.Y), hung.Top.Z);
            if (hung.InCluster || corner.DistanceTo(hung.Hook) < 0.004f) { AddWire(hung.Hook, hung.Top); return; }
            float bend = Math.Min(corner.DistanceTo(hung.Hook), corner.Y - hung.Top.Y);
            Vector3 down = corner + Vector3.Down * bend, from = hung.Hook;
            for (int i = 1; i <= 4; i++) { float t = i / 4f; var to = hung.Hook * (1 - t) * (1 - t) + corner * 2 * t * (1 - t) + down * t * t; AddWire(from, to); from = to; }
            AddWire(down, hung.Top);
        }

        void AddWire(Vector3 from, Vector3 to)
        {
            var way = to - from;
            float length = way.Length();
            if (length < 0.002f) return;
            var up = way / length; var side = up.Cross(Mathf.Abs(up.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
            wires.Add(new Transform3D(new Basis(side, up * length, side.Cross(up)), from), Colors.White, Colors.White, Pattern.Plain, 0);
        }
    }

    private static Mesh WireMesh()
    {
        var kit = new MeshKit();
        kit.Tube(new[] { Vector3.Zero, Vector3.Up }, new[] { 0.00055f }, 4, caps: false);
        return kit.ToMesh(new StandardMaterial3D { AlbedoColor = new Color("b39a62"), Metallic = 0.5f, Roughness = 0.35f });
    }

    private OrnamentModel Model(OrnamentType type)
    {
        if (!_models.TryGetValue(type, out var model)) _models[type] = model = OrnamentModel.Build(type, Quality.Level switch { Quality.Levels.Low => 0.5f, Quality.Levels.Medium => 0.75f, _ => 1 });
        return model;
    }

    private Color ColorOf(OrnamentLayer layer, in Hung hung, Rng rng)
    {
        float random = rng.Value;
        var colors = layer.Colors;
        if (layer.ColorOrder == ColorOrder.Random) return colors[Math.Min((int)(random * colors.Count), colors.Count - 1)];
        if (layer.ColorOrder == ColorOrder.Alternate) return colors[hung.Index % colors.Count];
        float at = Mathf.Clamp((hung.Height - layer.From) / Math.Max(layer.To - layer.From, 0.02f), 0, 1) * (colors.Count - 1);
        int i = Math.Min((int)at, Math.Max(colors.Count - 2, 0));
        return colors[i].Lerp(colors[Math.Min(i + 1, colors.Count - 1)], at - i);
    }

    /// <summary>Hanging from its top, with its front away from the tree when it has one; yaw and tilt are random numbers 0..1.</summary>
    private static Transform3D Turned(in Hung hung, OrnamentModel model, float yaw, float tilt)
    {
        var outward = TreeShape.Direction(hung.Angle);
        float turn = Mathf.Atan2(outward.X, outward.Z) + (model.HasFront ? (yaw - 0.5f) * 0.9f : yaw * Mathf.Tau);
        var lean = new Basis(outward, (tilt - 0.5f) * 0.14f) * new Basis(outward.Cross(Vector3.Up), 0.05f);
        return new Transform3D((lean * new Basis(Vector3.Up, turn)).Scaled(Vector3.One * hung.Size), hung.Top);
    }

    // hung by hand it turns the same way wherever it is, and in the preview
    private static float Seed(PlacedOrnament ornament) => Rng.Mix((int)(ornament.Angle * 1000), (int)(ornament.Height * 1000)) % 1000 / 1000f;
    private Transform3D PlacedTransform(PlacedOrnament ornament, in Hung hung) => Turned(hung, Model(ornament.Type), 0.5f, Seed(ornament));

    /// <summary>The ornament hung by hand that a ray meets first: its index in <see cref="TreeDesign.Placed"/>, or -1. Those behind the tree are out of reach.</summary>
    public int PickPlaced(Vector3 origin, Vector3 direction)
    {
        int best = -1; float nearest = float.MaxValue;
        direction = direction.Normalized();
        // one looks through a tree of slats
        float wall = _shape != null && _shape.Options.Style != TreeStyle.Planks && _shape.Raycast(origin, direction, out _, out _, out var point) ? origin.DistanceTo(point) : float.MaxValue;
        for (int i = 0; i < _placed.Count; i++)
        {
            float along = (_placed[i].Center - origin).Dot(direction), radius = _placed[i].Radius * 1.15f + 0.008f;
            if (along <= 0 || along >= nearest || along > wall + 2 * _placed[i].Radius + 0.1f || (origin + direction * along).DistanceTo(_placed[i].Center) > radius) continue;
            nearest = along; best = i;
        }
        return best;
    }

    /// <summary>The middle of an ornament hung by hand.</summary>
    public Vector3 PlacedPosition(int index) => _placed[index].Center;

    /// <summary>
    /// Shows where an ornament would hang, before it is there (null hides it). To move one, pass the very object that is in
    /// the design: its old place then counts as free.
    /// </summary>
    public void ShowGhost(PlacedOrnament ornament)
    {
        if (ornament == null || _placer == null) { if (_ghost != null) _ghost.Visible = false; return; }
        if (_ghost == null)
        {
            _ghostMaterial ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/ornament_ghost.gdshader") };
            AddChild(_ghost = new MultiMeshInstance3D { MaterialOverride = _ghostMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Layers = Layers.Ghost });
        }
        var model = Model(ornament.Type);
        // one that is being moved is not in its own way
        var others = _placed.Where((_, i) => i >= _design.Count || !ReferenceEquals(_design[i], ornament)).ToList();
        var hung = _placer.Place(ornament, model, others);
        var instance = new OrnamentInstances();
        instance.Add(PlacedTransform(ornament, hung), ornament.Color, ornament.PatternColor, ornament.Pattern, Seed(ornament));
        OrnamentLook.SetModel(_ghostMaterial, model);
        using var multimesh = instance.ToMultiMesh(model.Mesh);
        _ghost.Multimesh = multimesh;
        _ghost.Visible = true;
    }
}
