using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ChristmasTree;

/// <summary>The trunk, the branches and what grows on them.</summary>
public partial class Foliage : StagePart
{
    protected override object[] Inputs(TreeDesign design) => new object[] { design.Tree, design.Scene.Light };

    /// <summary>The needles or strips of foil, with the kind of piece each node repeats.</summary>
    public List<(MultiMeshInstance3D Node, bool End, int Variant)> Twigs { get; } = new();

    private const int Variants = 3, Clumps = 2;
    private readonly Dictionary<string, ShaderMaterial> _materials = new();
    private readonly Dictionary<int, ArrayMesh> _twigMeshes = new();
    private string _geometry, _twigKind;

    protected override void Rebuild(TreeDesign design, TreeShape shape)
    {
        // colours and glitter live in the materials: changing them leaves the meshes alone
        var options = TreeDesign.CloneOf(shape.Options);
        options.Color = options.TipColor = options.TrunkColor = options.SnowColor = Colors.White; options.Sparkle = 0;
        string geometry = TreeDesign.Key(options) + Quality.Level;
        if (geometry != _geometry)
        {
            _geometry = geometry;
            Clear(); Twigs.Clear();
            if (shape.Options.Style == TreeStyle.Paper) BuildPaper(shape);
            else if (shape.Options.Style == TreeStyle.Planks) BuildPlanks(shape);
            else BuildNeedled(shape);
            Layers.Set(this, Layers.Tree);
        }
        Dye(shape.Options, design.Scene.Light);
    }

    private void Dye(TreeOptions options, float light)
    {
        foreach (var material in _materials.Values)
        {
            material.SetShaderParameter("snow", options.Snow);
            material.SetShaderParameter("snow_color", options.SnowColor);
            material.SetShaderParameter("sparkle", options.Sparkle);
            material.SetShaderParameter("sparkle_light", 0.12f + 0.88f * light);
        }
        foreach (string name in new[] { "needles", "tinsel", "paper", "planks" })
        {
            var material = Material(name);
            material.SetShaderParameter("color", options.Color);
            material.SetShaderParameter("tip_color", options.TipColor);
        }
        Material("needles").SetShaderParameter("wood_color", options.TrunkColor);
        Material("tinsel").SetShaderParameter("wood_color", options.TrunkColor);
        Material("bark").SetShaderParameter("color", options.TrunkColor);
        Material("bark").SetShaderParameter("bark", options.Style is TreeStyle.Fir or TreeStyle.Spruce or TreeStyle.Pine ? 1f : 0f);
        var needles = Material("needles");
        needles.SetShaderParameter("flatness", options.Style == TreeStyle.Fir ? 0.75f : 0f);
        needles.SetShaderParameter("stripes", options.Style == TreeStyle.Fir ? 1f : 0f);
        needles.SetShaderParameter("bloom", options.Style == TreeStyle.Spruce ? 0.45f : 0f);
        needles.SetShaderParameter("shine", options.Style == TreeStyle.Fir ? 1.5f : 0.9f);
        needles.SetShaderParameter("youth", options.Style == TreeStyle.Pine ? 0.6f : 1f);
        needles.SetShaderParameter("roughness", options.Style == TreeStyle.Fir ? 0.36f : 0.5f);
    }

    private ShaderMaterial Material(string name)
    {
        if (!_materials.TryGetValue(name, out var material))
            _materials[name] = material = new ShaderMaterial { Shader = GD.Load<Shader>($"res://Shaders/foliage_{name}.gdshader") };
        return material;
    }

    // --- needled trees ---

    private void BuildNeedled(TreeShape shape)
    {
        var options = shape.Options;
        var twigs = new List<Twig>(shape.Twigs);
        AddFiller(shape, twigs);
        var open = new Openness(shape, twigs);
        AddWood(shape, open);
        int count = twigs.Count;
        var data = new float[count * 16];
        float scale = shape.DetailScale;
        Parallel.For(0, count, i =>
        {
            var twig = twigs[i];
            var way = twig.To - twig.From;
            float length = way.Length(), size = scale * Mathf.Clamp(Mathf.Sqrt(length / (TwigMesh.Piece * scale)), 0.6f, 1.1f);
            var along = way / length; var across = along.Cross(twig.Up);
            var middle = (twig.From + twig.To) / 2;
            float reach = twig.Reach * twig.Reach, stretch = length / TwigMesh.Piece;
            Write(data, i * 16, across * size, along * stretch, twig.Up * size, twig.From,
                reach * reach * (twig.IsEnd ? 0.95f : 0.35f), Mathf.Clamp(open.At(middle) * 1.35f, 0, 1), Random(i), Mathf.Clamp(open.ToSky(middle) * 1.5f, 0, 1));
        });

        string kind = $"{options.Style} {options.NeedleLength} {Quality.Level}";
        if (kind != _twigKind)
        {
            foreach (var mesh in _twigMeshes.Values) mesh.Dispose();
            _twigMeshes.Clear(); _twigKind = kind;
        }
        var material = Material(options.Style == TreeStyle.Tinsel ? "tinsel" : "needles");
        var box = Box(shape);
        for (int group = 0; group < 2 * Variants; group++)
        {
            bool end = group >= Variants;
            var picked = new List<int>();
            for (int i = 0; i < count; i++) if (twigs[i].IsEnd == end && i % Variants == group % Variants) picked.Add(i);
            if (picked.Count == 0) continue;
            var buffer = new float[picked.Count * 16];
            for (int k = 0; k < picked.Count; k++) Array.Copy(data, picked[k] * 16, buffer, k * 16, 16);
            Twigs.Add((AddMany(TwigMeshOf(options, end, group % Variants, false), buffer, material, box, GeometryInstance3D.ShadowCastingSetting.Off), end, group % Variants));
            AddMany(TwigMeshOf(options, end, group % Variants, true), buffer, material, box, GeometryInstance3D.ShadowCastingSetting.ShadowsOnly);
        }
        if (options.Snow > 0) AddClumps(shape, twigs, data, box);
    }

    // Shoots that nothing hangs from, where the skeleton leaves gaps: on the trunk between the branches, and above and below
    // the branches, whose own shoots lie in one plane.
    private static void AddFiller(TreeShape shape, List<Twig> twigs)
    {
        var options = shape.Options;
        var rng = new Rng(options.Seed, 12);
        float scale = shape.DetailScale, piece = TwigMesh.Piece * scale;
        float step = 0.022f * scale / options.Density, turn = 0, room;
        // closer together where they are short
        for (float y = shape.Bottom; y < shape.Height - 0.06f * scale; y += step * Mathf.Clamp(room / (2 * piece), 0.3f, 1))
        {
            turn += 2.4f + rng.Around(0.3f);
            float wood = TrunkRadius(shape) * (1 - shape.HeightOf(y));
            room = shape.Envelope(shape.HeightOf(y)) - wood;
            var outward = TreeShape.Direction(turn);
            var way = (outward + Vector3.Up * rng.Range(0.1f, 0.9f)).Normalized();
            Grow(Vector3.Up * y + outward * 0.8f * wood, way, Math.Max(Math.Min(room * 0.75f, rng.Range(1.2f, 2.4f) * piece), 0.4f * piece), room < piece ? 0.8f : 0.15f, 0);
        }
        float share = options.Style switch { TreeStyle.Fir => 0.6f, TreeStyle.Pine => 0.8f, _ => 1.4f };
        step = 0.085f * scale / (options.Density * share);
        for (int i = 0; i < shape.Branches.Count - 1; i++)
        {
            var branch = shape.Branches[i];
            for (float d = 0.25f * branch.Length + rng.Value * step; d < branch.Length - 0.5f * piece; d += step * rng.Range(0.7f, 1.3f))
            {
                float t = d / branch.Length, tilt = rng.Range(-1.0f, 1.0f);
                var along = branch.Tangent(t);
                var across = along.Cross(Vector3.Up);
                if (across.LengthSquared() < 0.01f) across = Vector3.Right;
                across = across.Normalized();
                var up = across.Cross(along) * (rng.Chance(0.68f) ? 1 : -0.8f);
                Grow(branch.At(t), (along * 1.1f + up + across * tilt).Normalized(), Math.Min(rng.Range(0.7f, 1.5f) * piece, 0.8f * (branch.Length - d)), Mathf.Lerp(t, 1, 0.1f), i);
            }
        }

        void Grow(Vector3 from, Vector3 way, float length, float reach, int branch)
        {
            if (length < 0.015f) return;
            int count = Math.Max(Mathf.RoundToInt(length / piece), 1);
            var across = way.Cross(Vector3.Up);
            var up = (across.LengthSquared() < 0.01f ? Vector3.Right : across.Normalized()).Cross(way).Normalized();
            for (int k = 0; k < count; k++)
                twigs.Add(new Twig { From = from + way * (length * k / count), To = from + way * (length * (k + 1) / count), Up = up, Reach = reach, IsEnd = k == count - 1, Branch = branch });
        }
    }

    private ArrayMesh TwigMeshOf(TreeOptions options, bool end, int variant, bool shadow)
    {
        int key = variant * 4 + (end ? 2 : 0) + (shadow ? 1 : 0);
        if (!_twigMeshes.TryGetValue(key, out var mesh)) _twigMeshes[key] = mesh = TwigMesh.Build(options.Style, end, variant, options.NeedleLength, Quality.Needles, shadow);
        return mesh;
    }

    // snow lying on the shoots that the sky can see; more snow reaches more of them and makes thicker clumps
    private void AddClumps(TreeShape shape, List<Twig> twigs, float[] data, Aabb box)
    {
        float snow = shape.Options.Snow, scale = shape.DetailScale;
        var buffer = new List<float>();
        var spot = new float[16];
        for (int i = 0; i < twigs.Count; i++)
        {
            var twig = twigs[i];
            float exposed = data[i * 16 + 15], full = Mathf.SmoothStep(0.25f, 1, snow - 0.55f * (1 - exposed));
            var way = twig.To - twig.From;
            float length = way.Length();
            var along = way / length; var across = along.Cross(Vector3.Up);
            if (across.LengthSquared() < 0.05f) across = Vector3.Right;
            across = across.Normalized();
            var up = across.Cross(along);
            for (int k = 0; k < Clumps; k++)
            {
                float random = Random(i * Clumps + k + 50000), size = Mathf.Clamp(1.4f * full - 0.4f * random, 0, 1);
                if (size < 0.12f) continue;
                float wide = scale * Mathf.Lerp(0.005f, 0.0145f, size) * Mathf.Lerp(1.1f, 0.9f, random), t = (k + 0.5f + 0.6f * (Random(i * Clumps + k) - 0.5f)) / Clumps;
                var at = twig.From + way * t + across * (0.6f * wide * (Random(i * Clumps + k + 90000) - 0.5f)) + Vector3.Up * wide * 0.3f;
                Write(spot, 0, across * wide, along * Math.Max(wide, length * 0.85f / Clumps), up * wide * 0.85f, at, size, data[i * 16 + 13], random, 0);
                buffer.AddRange(spot);
            }
        }
        if (buffer.Count == 0) return;
        var kit = new MeshKit { Tint = new Color(0, 0.5f, 0) };
        kit.Sphere(Vector3.Zero, 1, Mathf.RoundToInt(8 + 6 * Quality.Needles), Mathf.RoundToInt(4 + 4 * Quality.Needles));
        using var clump = kit.ToMesh();
        AddMany(clump, buffer.ToArray(), Material("snow"), box, GeometryInstance3D.ShadowCastingSetting.On);
    }

    // --- paper and wooden trees ---

    private void BuildPaper(TreeShape shape)
    {
        AddPole(shape, 0.45f, shape.Tiers[^1].Bottom + 0.4f * (shape.Height - shape.Tiers[^1].Bottom));
        AddMesh(PaperTree.Cones(shape, Material("paper")));
        if (shape.Options.Snow > 0) AddMesh(PaperTree.Snow(shape, Material("snow")));
    }

    private void BuildPlanks(TreeShape shape)
    {
        AddPole(shape, 0.4f, shape.Height);
        var data = new float[shape.Planks.Count * 16];
        for (int i = 0; i < shape.Planks.Count; i++)
        {
            var plank = shape.Planks[i];
            var along = TreeShape.Direction(plank.Angle);
            Write(data, i * 16, along, Vector3.Up, along.Cross(Vector3.Up), Vector3.Up * plank.Y, plank.Length, plank.Thickness, plank.Thickness * PlankTree.Depth, Random(i + 7 * shape.Options.Seed));
        }
        AddMany(PlankTree.Block, data, Material("planks"), Box(shape), GeometryInstance3D.ShadowCastingSetting.On);
        if (shape.Options.Snow > 0) AddMesh(PlankTree.Snow(shape, Material("snow")));
    }

    // a turned pole instead of a trunk
    private void AddPole(TreeShape shape, float share, float top)
    {
        float radius = Math.Max(shape.TrunkRadius * share, 0.007f);
        var kit = new MeshKit { Tint = new Color(0.8f, 0, 0) };
        kit.Lathe(new Vector2[] { new(0, 0.03f), new(radius, 0.03f), new(radius, top - 1.6f * radius), new(0.7f * radius, top - 0.5f * radius), new(0, top) }, 24);
        AddMesh(kit.ToMesh(Material("bark")));
    }

    // --- the wood of needled trees ---

    private void AddWood(TreeShape shape, Openness open)
    {
        var kit = new MeshKit();
        var rng = new Rng(shape.Options.Seed, 11);
        bool grown = shape.Options.Style != TreeStyle.Tinsel;
        int rows = Math.Clamp((int)(shape.Height / 0.05f), 8, 60);
        var path = new List<Vector3>(); var radii = new List<float>();
        float phase = rng.Range(0, 6), lean = grown ? 0.35f * TrunkRadius(shape) * shape.Options.Irregularity : 0;
        for (int i = 0; i <= rows; i++)
        {
            float t = i / (float)rows, y = Mathf.Lerp(0.03f, shape.Height - 0.01f, t), free = Mathf.Sin(t * Mathf.Pi);
            path.Add(new Vector3(Mathf.Sin(phase + y * 5) * lean * free, y, Mathf.Sin(phase * 2 + y * 4) * lean * free));
            float flare = grown ? 0.18f * Mathf.Exp(-y / 0.06f) + rng.Around(0.05f) : 0;
            radii.Add(Mathf.Lerp(TrunkRadius(shape), 0.003f, Mathf.Pow(t, 0.9f)) * (1 + flare) * (grown ? 1 : 0.7f));
        }
        const int sides = 16;
        for (int i = 0; i <= rows; i++)
        {
            // it is dark behind the branches
            float shade = path[i].Y < shape.Bottom ? 1 : 0;
            for (int k = 0; k < 4; k++) shade += open.At(path[i] + TreeShape.Direction(k * Mathf.Pi / 2) * radii[i]) / 4;
            kit.Tint = new Color(Mathf.Clamp(shade, 0, 1), 1, 0);
            for (int k = 0; k <= sides; k++)
            {
                var way = TreeShape.Direction(k * Mathf.Tau / sides);
                kit.Vertex(path[i] + way * radii[i], way, new(k / (float)sides, path[i].Y));
            }
            for (int k = i == 0 ? sides : 0; k < sides; k++)
            {
                int n = i * (sides + 1) + k;
                kit.Triangle(n, n + 1, n - sides - 1); kit.Triangle(n + 1, n - sides, n - sides - 1);
            }
        }
        foreach (var branch in shape.Branches)
        {
            float shade = Mathf.Clamp(open.At(branch.At(0.55f)) * 1.35f, 0, 1);
            kit.Tint = new Color(shade, 0.35f, 0);
            var sizes = new float[branch.Points.Length];
            for (int i = 0; i < sizes.Length; i++) sizes[i] = branch.BaseRadius * Mathf.Lerp(1, 0.2f, i / (sizes.Length - 1f)) * (grown ? 1 : 0.6f);
            kit.Tube(branch.Points, sizes, 5, false, false);
        }
        AddMesh(kit.ToMesh(Material("bark")));
    }

    // --- helpers ---

    // a very slim tree has a slimmer trunk, or there would be nothing else to see
    private static float TrunkRadius(TreeShape shape) => Math.Min(shape.TrunkRadius, 0.1f * shape.Options.Width);

    private MultiMeshInstance3D AddMany(Mesh mesh, float[] buffer, Material material, Aabb box, GeometryInstance3D.ShadowCastingSetting shadow)
    {
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = buffer.Length / 16, CustomAabb = box };
        many.Buffer = buffer;
        var node = new MultiMeshInstance3D { Multimesh = many, MaterialOverride = material, CastShadow = shadow };
        AddChild(node);
        many.Dispose();
        return node;
    }

    // the node keeps the mesh; letting go of it here frees it with the node instead of at some garbage collection
    private void AddMesh(ArrayMesh mesh)
    {
        AddChild(new MeshInstance3D { Mesh = mesh });
        mesh.Dispose();
    }

    // everything on the tree fits in it, needles included
    private static Aabb Box(TreeShape shape)
    {
        float reach = shape.MaxRadius + 0.3f;
        return new Aabb(new Vector3(-reach, 0, -reach), new Vector3(2 * reach, shape.Height + 0.3f, 2 * reach));
    }

    // one instance in a MultiMesh buffer: the transform by rows, then the custom data
    private static void Write(float[] data, int at, Vector3 x, Vector3 y, Vector3 z, Vector3 origin, float a, float b, float c, float d)
    {
        data[at] = x.X; data[at + 1] = y.X; data[at + 2] = z.X; data[at + 3] = origin.X;
        data[at + 4] = x.Y; data[at + 5] = y.Y; data[at + 6] = z.Y; data[at + 7] = origin.Y;
        data[at + 8] = x.Z; data[at + 9] = y.Z; data[at + 10] = z.Z; data[at + 11] = origin.Z;
        data[at + 12] = a; data[at + 13] = b; data[at + 14] = c; data[at + 15] = d;
    }

    private static float Random(int i) => Rng.Mix(i, 4711) % 4096 / 4096f;
}
