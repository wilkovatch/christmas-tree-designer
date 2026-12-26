using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>The strings of lights: bulbs, wires, their effects, and the light they give.</summary>
public partial class LightStrings : StagePart
{
    /// <summary>The strings that are on, and their wires.</summary>
    public List<(MultiMeshInstance3D Node, BulbSet Bulbs)> Shown { get; } = new();
    public List<MeshInstance3D> Wires { get; } = new();

    private const float DefaultSize = 1.4f, DefaultCount = 220;

    private readonly Dictionary<BulbType, BulbShape> _shapes = new();
    private readonly List<(MultiMesh Mesh, BulbSet Bulbs, int Index, float Speed)> _animated = new();
    private BulbGlow _glow;
    private Node3D _strings;
    // how far the effect of each string is: it goes on from there when its speed changes
    private readonly double[] _phases = new double[TreeDesign.MaxLayers];

    protected override object[] Inputs(TreeDesign design) => new object[] { design.Lights };

    protected override void Rebuild(TreeDesign design, TreeShape shape)
    {
        if (_strings != null) { RemoveChild(_strings); _strings.QueueFree(); }
        AddChild(_strings = new Node3D { Name = "Strings" });
        if (_glow == null) AddChild(_glow = new BulbGlow { Name = "Glow" });
        _animated.Clear(); Shown.Clear(); Wires.Clear();

        Router upright = new(shape, true, false), around = shape.Planks.Count > 0 ? new(shape, false, true) : upright;
        var sets = new List<BulbSet>(); var strengths = new List<float>(); var areas = new List<float>();
        for (int index = 0; index < design.Lights.Count; index++)
        {
            var options = design.Lights[index];
            if (!options.Enabled) continue;
            var set = AddString(options, index, shape, options.Path == LightPath.Spiral ? around : upright);
            sets.Add(set);
            strengths.Add(options.Brightness * Mathf.Pow(set.Count / DefaultCount, 0.6f) * Mathf.Clamp(Mathf.Sqrt(options.Size / DefaultSize), 0.6f, 2));
            // a narrow band of bulbs lights some more of the tree above and below it
            areas.Add(upright.Area(Math.Max(options.From - 0.06f, 0), Math.Min(options.To + 0.06f, 1)));
        }
        _glow.Arrange(sets.ToArray(), strengths.ToArray(), areas.ToArray(), shape, Quality.BulbLights);
        _glow.Follow();
        SetProcess(_animated.Count > 0);
        Layers.Set(_strings, Layers.Tree);
    }

    public override void _Process(double delta)
    {
        foreach (var (mesh, bulbs, index, speed) in _animated)
        {
            bulbs.Apply(_phases[index] += delta * speed);
            RenderingServer.MultimeshSetBuffer(mesh.GetRid(), new ReadOnlySpan<float>(bulbs.Buffer));
        }
        if (_animated.Count > 0) _glow.Follow();
    }

    private BulbSet AddString(LightString options, int index, TreeShape shape, Router router)
    {
        var rng = new Rng(options.Seed, 100 + index);
        // strings with the same options run between each other
        float phase = Mathf.PosMod(index * 0.618034f + new Rng(options.Seed, 99).Value, 1);
        float size = options.Size / 100, wire = Mathf.Clamp(0.0009f + 0.035f * size, 0.0011f, 0.0028f);
        var bulbs = new BulbSet(options, options.Count, rng);
        if (options.Path == LightPath.Scattered && shape.Planks.Count > 0) ScatterOnPlanks(options, bulbs, shape, phase, size, rng);
        else if (options.Path == LightPath.Scattered) Scatter(options, bulbs, shape, router, phase, size, rng);
        else
        {
            var (paths, lit) = Routes(options, shape, router, phase, rng);
            HangBulbs(options, bulbs, paths, lit, shape, size, wire, rng);
            if (options.Wire)
            {
                var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/wire.gdshader") };
                material.SetShaderParameter("color", options.WireColor);
                material.SetShaderParameter("radius", wire);
                var node = new MeshInstance3D { Mesh = Thread.Mesh(paths, wire, material), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                _strings.AddChild(node); Wires.Add(node);
            }
        }
        for (int i = 0; i < bulbs.Count; i++)
        {
            bulbs.Height[i] = shape.HeightOf(bulbs.Position[i].Y);
            bulbs.ColorIndex[i] = options.ColorOrder switch
            {
                ColorOrder.Alternate => i % options.Colors.Count,
                ColorOrder.Random => rng.Index(options.Colors.Count),
                _ => Math.Clamp((int)((bulbs.Height[i] - options.From) / Math.Max(options.To - options.From, 0.01f) * options.Colors.Count), 0, options.Colors.Count - 1),
            };
        }
        bulbs.Apply(_phases[index]);
        Show(options, bulbs, index, size);
        return bulbs;
    }

    // the wires of a string, and from which distance along each on there are bulbs
    private static (List<SurfacePath>, List<float>) Routes(LightString options, TreeShape shape, Router router, float phase, Rng rng)
    {
        var paths = new List<SurfacePath>(); var lit = new List<float>();
        // the tip itself belongs to the topper
        float low = Math.Min(options.From, 0.95f), high = Math.Min(options.To, 0.965f), start = phase * Mathf.Tau;
        const float sag = 0.05f, gap = 0.035f;
        if (options.Path == LightPath.Spiral)
        {
            float turns = router.FittingTurns(low, high, options.Turns, 0.02f);
            // strings with the same turns: their rows are apart when their start angles are
            Lay(router.Spiral(low, high, turns, start), 0);
            return (paths, lit);
        }

        int count = Math.Max(Mathf.RoundToInt(options.Turns), 1);
        start /= count; // the strands of other strings come between
        if (options.Path == LightPath.Vertical)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = start + Mathf.Tau * i / count, bend = rng.Around(0.5f / count), other = rng.Around(0.5f / count);
                float wave = rng.Range(0, Mathf.Tau);
                var plan = new List<Vector2>();
                int steps = Math.Max(Mathf.CeilToInt((router.Slope(high) - router.Slope(low)) / 0.03f), 2);
                for (int k = 0; k <= steps; k++)
                {
                    float t = k / (float)steps;
                    plan.Add(new(angle + bend * Mathf.Sin(wave + 5 * t) + other * Mathf.Sin(wave * 2 + 11 * t), router.HeightAt(Mathf.Lerp(router.Slope(high), router.Slope(low), t))));
                }
                // where the strands come together at the top only some of them keep their bulbs
                float highest = router.HighestWithGap(Among(i, count), gap, low, high);
                Lay(plan, router.Slope(high) - router.Slope(highest));
            }
            // a band too narrow for strands is a ring
            if (paths.Count == 0) Lay(router.Spiral(low, high, 1, start), 0);
            return (paths, lit);
        }

        var zigzag = new List<Vector2>();
        for (int i = 0; i <= count; i++)
        {
            float top = router.HighestWithGap(Among(i % count, count) * 2, gap, low, high);
            router.LineTo(zigzag, start + Mathf.Tau * i / count, top);
            if (i < count) router.LineTo(zigzag, start + Mathf.Tau * (i + 0.5f) / count, low);
        }
        Lay(zigzag, 0);
        return (paths, lit);

        void Lay(List<Vector2> plan, float from)
        {
            var path = router.Rest(plan, options.Depth * 0.8f, sag, 0.02f, rng);
            if (path.Points.Count < 2) return;
            paths.Add(path); lit.Add(Math.Min(from, path.Length * 0.9f));
        }
    }

    // how many strands go up as far as strand i or farther: every second one ends lower, of the others every second one a bit higher...
    private static int Among(int i, int count)
    {
        int among = count;
        for (; among > 3 && (i & 1) == 0; i >>= 1) among = (among + 1) / 2;
        return among;
    }

    // puts the bulbs on the wires at equal distances
    private static void HangBulbs(LightString options, BulbSet bulbs, List<SurfacePath> paths, List<float> lit, TreeShape shape, float size, float wire, Rng rng)
    {
        float total = 0;
        for (int i = 0; i < paths.Count; i++) total += paths[i].Length - lit[i];
        float gap = total / bulbs.Count, along = gap / 2;
        for (int bulb = 0, p = 0; bulb < bulbs.Count; bulb++, along += gap)
        {
            while (p < paths.Count - 1 && along > paths[p].Length - lit[p]) { along -= paths[p].Length - lit[p]; p++; }
            var place = paths[p].At(lit[p] + along + rng.Around(0.12f * gap), out var tangent, out var outward);
            Place(options.Bulb, bulbs, bulb, place + outward * wire, tangent, outward, size, shape, rng);
            bulbs.Order[bulb] = bulb;
        }
    }

    // spreads the bulbs evenly over the surface, along a golden spiral, and somewhat into the tree
    private static void Scatter(LightString options, BulbSet bulbs, TreeShape shape, Router router, float phase, float size, Rng rng)
    {
        const int steps = 48;
        var areas = new float[steps + 1];
        float low = options.From, high = Math.Max(Math.Min(options.To, 0.97f), low);
        for (int i = 1; i <= steps; i++) areas[i] = areas[i - 1] + router.Area(Mathf.Lerp(low, high, (i - 1f) / steps), Mathf.Lerp(low, high, i / (float)steps)) + 1e-6f;
        float spacing = Mathf.Sqrt(areas[steps] / bulbs.Count);
        bool isPaper = shape.Options.Style == TreeStyle.Paper;
        for (int bulb = 0; bulb < bulbs.Count; bulb++)
        {
            float area = areas[steps] * Mathf.Clamp((bulb + 0.5f + rng.Around(0.5f)) / bulbs.Count, 0, 1);
            int k = Array.BinarySearch(areas, area); k = Math.Clamp(k < 0 ? ~k - 1 : k, 0, steps - 1);
            float height = Mathf.Lerp(low, high, (k + (area - areas[k]) / (areas[k + 1] - areas[k])) / steps);
            float angle = Mathf.PosMod(phase + bulb * 0.618034f, 1) * Mathf.Tau;
            height = Mathf.Clamp(height + rng.Around(0.3f * spacing) / (shape.Top - shape.Bottom), low, high);
            angle += rng.Around(0.3f * spacing) / Math.Max(shape.Envelope(height), 0.05f);
            float depth = isPaper ? 0 : Mathf.Clamp(options.Depth * 0.8f + (0.08f + 0.35f * options.Depth) * rng.Value * rng.Value, 0, 0.95f);
            var outward = TreeShape.Direction(angle);
            Place(options.Bulb, bulbs, bulb, shape.SurfacePoint(height, angle, depth) + outward * 0.004f, outward.Cross(Vector3.Up), outward, size, shape, rng);
            // effects that run along a string turn around the tree here
            bulbs.Order[bulb] = (Mathf.PosMod(angle / Mathf.Tau, 1) + height * 3) * 20;
        }
    }

    // along the slats of a wooden tree, above and under them by turns
    private static void ScatterOnPlanks(LightString options, BulbSet bulbs, TreeShape shape, float phase, float size, Rng rng)
    {
        var planks = shape.Planks.FindAll(p => shape.HeightOf(p.Y) >= options.From && shape.HeightOf(p.Y) <= options.To);
        if (planks.Count == 0) planks.Add(shape.Planks.MinBy(p => Math.Abs(shape.HeightOf(p.Y) - options.From)));
        float total = planks.Sum(p => p.Length), before = 0;
        for (int bulb = 0, i = 0; bulb < bulbs.Count; bulb++)
        {
            float along = total * (bulb + 0.5f + rng.Around(0.4f)) / bulbs.Count;
            while (i < planks.Count - 1 && along > before + planks[i].Length) before += planks[i++].Length;
            var plank = planks[i];
            float at = along - before - plank.Length / 2; int side = (bulb & 1) * 2 - 1;
            var way = TreeShape.Direction(plank.Angle);
            var front = way.Cross(Vector3.Up) * (rng.Chance(0.5f) ? 1 : -1);
            var place = way * at + Vector3.Up * (plank.Y + side * plank.Thickness / 2) + front * 0.012f;
            Place(options.Bulb, bulbs, bulb, place, way, (front + way * Mathf.Sign(at) * 0.5f).Normalized(), size, shape, rng);
            bulbs.Order[bulb] = bulb + phase;
        }
    }

    private static void Place(BulbType type, BulbSet bulbs, int bulb, Vector3 place, Vector3 tangent, Vector3 outward, float size, TreeShape shape, Rng rng)
    {
        Vector3 up;
        bool isPaper = shape.Options.Style == TreeStyle.Paper;
        if (type == BulbType.Candle) up = new Vector3(rng.Around(0.05f), 1, rng.Around(0.05f));
        else if (type is BulbType.Star or BulbType.Snowflake) up = Vector3.Up + tangent * rng.Around(0.45f) + outward * rng.Range(-0.1f, 0.2f);
        else up = outward * rng.Range(isPaper ? 0.7f : 0.25f, 1) + Vector3.Up * rng.Range(0.05f, 1) + tangent * rng.Around(0.7f);
        up = up.Normalized();
        var front = outward - up * outward.Dot(up);
        front = front.LengthSquared() > 1e-4f ? front.Normalized() : up.Cross(tangent).Normalized();
        var basis = new Basis(up.Cross(front), up, front);
        // flat shapes are not all turned the same way
        if (type is BulbType.Star or BulbType.Snowflake) basis = new Basis(up, rng.Around(0.5f)) * basis;
        basis = basis.Scaled(Vector3.One * (size * rng.Range(0.94f, 1.06f)));
        int k = bulb * BulbSet.Stride; var b = bulbs.Buffer;
        b[k] = basis.X.X; b[k + 1] = basis.Y.X; b[k + 2] = basis.Z.X; b[k + 3] = place.X;
        b[k + 4] = basis.X.Y; b[k + 5] = basis.Y.Y; b[k + 6] = basis.Z.Y; b[k + 7] = place.Y;
        b[k + 8] = basis.X.Z; b[k + 9] = basis.Y.Z; b[k + 10] = basis.Z.Z; b[k + 11] = place.Z;
        bulbs.Position[bulb] = place + basis.Y * 0.8f;
    }

    private void Show(LightString options, BulbSet bulbs, int index, float size)
    {
        if (!_shapes.TryGetValue(options.Bulb, out var shape)) _shapes[options.Bulb] = shape = BulbShape.Of(options.Bulb);
        var mesh = new ArrayMesh();
        var glass = Material("bulb", shape);
        glass.SetShaderParameter("frost", shape.Frost);
        glass.SetShaderParameter("is_flame", options.Bulb == BulbType.Candle);
        shape.Glass.ToMesh(glass, mesh);
        // the clip of a candle is brass, whatever its wire
        shape.Socket.ToMesh(options.Bulb == BulbType.Candle
            ? new StandardMaterial3D { AlbedoColor = new Color("c79a4b"), Metallic = 0.8f, Roughness = 0.35f }
            : new StandardMaterial3D { AlbedoColor = options.WireColor, Roughness = 0.45f }, mesh);
        if (!shape.Wax.IsEmpty) shape.Wax.ToMesh(new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/bulb_wax.gdshader") }, mesh);
        if (options.Brightness > 0) _halo.ToMesh(Material("bulb_halo", shape), mesh);

        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = bulbs.Count };
        multi.Buffer = bulbs.Buffer;
        var bounds = new Aabb(bulbs.Position[0], Vector3.Zero);
        foreach (var p in bulbs.Position) bounds = bounds.Expand(p);
        multi.CustomAabb = bounds.Grow(2.5f * size + 0.1f);
        var node = new MultiMeshInstance3D { Multimesh = multi, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        _strings.AddChild(node); Shown.Add((node, bulbs));
        if (bulbs.IsAnimated) _animated.Add((multi, bulbs, index, options.Speed));
    }

    // a square whose corners the shader moves around each bulb
    private readonly MeshKit _halo = MakeHalo();
    private static MeshKit MakeHalo()
    {
        var kit = new MeshKit();
        kit.Quad(new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0), Vector3.Back);
        return kit;
    }

    private static ShaderMaterial Material(string shader, BulbShape shape)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://Shaders/{shader}.gdshader") };
        material.SetShaderParameter("center", shape.Center);
        material.SetShaderParameter("extent", shape.Extent);
        return material;
    }
}
