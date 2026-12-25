using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>Tinsel, beads, ribbons and the like wound around the tree, or hung on it in rows of festoons.</summary>
public partial class Garlands : StagePart
{
    // the most pieces in one garland; longer garlands have them stretched or farther apart
    private const int MaxTinsel = 2200, MaxPieces = 5000, MaxPopcorn = 2400, MaxRibbonRows = 5000;

    private readonly Dictionary<string, ArrayMesh> _meshes = new();
    private int _strips;

    protected override object[] Inputs(TreeDesign design) => new object[] { design.Garlands };

    protected override void Rebuild(TreeDesign design, TreeShape shape)
    {
        Clear();
        var router = new Router(shape, false, true);
        var before = new List<Garland>();
        for (int index = 0; index < design.Garlands.Count; index++)
        {
            var options = design.Garlands[index];
            if (!options.Enabled) continue;
            // one that takes the very same way as another starts elsewhere, so that both are seen
            int same = before.FindAll(g => g.Path == options.Path && g.Turns == options.Turns && g.Phase == options.Phase && g.Reverse == options.Reverse && g.From == options.From && g.To == options.To).Count;
            before.Add(options);
            Add(options, Routes(options, Mathf.DegToRad(options.Phase) + Mathf.Tau * 0.618034f * same, shape, router, new Rng(index, 201)), new Rng(index, 200));
        }
        Layers.Set(this, Layers.Tree);
    }

    private static List<SurfacePath> Routes(Garland options, float phase, TreeShape shape, Router router, Rng rng)
    {
        var paths = new List<SurfacePath>();
        float low = Math.Min(options.From, 0.95f), high = Math.Clamp(options.To, low, 0.97f), size = options.Thickness / 100;
        float band = router.Slope(high) - router.Slope(low);
        float lift = 0.006f + size * options.Type switch { GarlandType.Tinsel => 0.28f, GarlandType.Beads => 0.2f, GarlandType.Ribbon => 0.10f, GarlandType.PaperChain => 0.38f, GarlandType.Popcorn => 0.22f, _ => 0.08f };
        float step = Mathf.Clamp(size * 0.35f, 0.012f, 0.022f);
        float bend = options.Type is GarlandType.Tinsel or GarlandType.Ribbon ? Math.Min(0.02f + size * 0.8f, 0.09f) : 0.01f;
        if (options.Path == GarlandPath.Swags)
        {
            int rows = Math.Max(Mathf.RoundToInt(router.FittingTurns(low, high, Math.Max(Mathf.Round(options.Turns), 1), 0.02f)), 1);
            float pitch = band / Math.Max(rows - 1, 1);
            for (int row = 0; row < rows; row++)
            {
                float height = rows == 1 ? (low + high) / 2 : router.HeightAt(router.Slope(low) + pitch * row);
                float around = Mathf.Tau * shape.Envelope(height), want = Mathf.Lerp(0.2f, 0.42f, Mathf.Clamp(around / 3, 0, 1)) * shape.DetailScale;
                int festoons = Math.Max(Mathf.RoundToInt(around / want), 3);
                float span = around / festoons, drop = options.Sag * 0.75f * span;
                if (rows > 1) drop = Math.Min(drop, options.Sag * 1.3f * pitch);
                // each row hangs under the gaps of the one below
                float start = phase + Mathf.Tau * (row % 2) * 0.5f / festoons;
                Drape(router.Spiral(height, height, 1, start, options.Reverse), span, drop);
            }
        }
        else
        {
            float turns = router.FittingTurns(low, high, options.Turns, 0.02f), span = 0.30f * shape.DetailScale, drop = options.Sag * 0.45f * span;
            if (band > 0.05f) drop = Math.Min(drop, options.Sag * 0.8f * band / turns);
            Drape(router.Spiral(low, high, turns, phase, options.Reverse), span, drop);
        }
        return paths;

        void Drape(List<Vector2> plan, float span, float drop)
        {
            var path = router.Drape(plan, options.Depth, lift, span, drop, bend, step, rng);
            if (path.Points.Count > 1) paths.Add(path);
        }
    }

    private void Add(Garland options, List<SurfacePath> paths, Rng rng)
    {
        float size = options.Thickness / 100, shine = options.Shine, length = 0;
        foreach (var path in paths) length += path.Length;
        if (length < 0.01f) return;
        var colors = Array.ConvertAll(options.Colors.ToArray(), c => { var l = c.SrgbToLinear(); return new Vector3(l.R, l.G, l.B); });
        switch (options.Type)
        {
            case GarlandType.Tinsel:
            {
                int strips = Math.Max(Mathf.RoundToInt(110 * Quality.Needles), 36);
                if (strips != _strips) { _meshes.Remove("tinsel"); _strips = strips; }
                // each colour goes on for a while
                float gap = Math.Max(0.42f * size, length / MaxTinsel), run = Math.Max(3.2f * size, 0.10f);
                String(paths, gap, Mesh("tinsel", () => GarlandPieces.Tinsel(strips)), Foil(shine), (i, along) => new()
                {
                    Color = colors[(int)((along + rng.Around(0.25f * run)) / run + colors.Length) % colors.Length],
                    Size = new Vector3(1, gap / (0.42f * size), 1) * (size * rng.Range(0.85f, 1.12f)), Roll = rng.Range(0, Mathf.Tau), Lean = rng.Around(0.15f),
                });
                break;
            }
            case GarlandType.Beads:
            {
                float bead = Math.Max(0.45f * size, 0.004f), gap = Math.Max(bead * 1.03f, length / MaxPieces);
                int sides = length / gap > 2000 ? 8 : length / gap > 900 ? 12 : 18;
                float metal = Mathf.SmoothStep(0.5f, 1, shine);
                String(paths, gap, Mesh("bead" + sides, () => GarlandPieces.Bead(0.5f, sides)), Piece(0.8f * metal, Mathf.Lerp(0.75f, 0.14f, Mathf.Pow(shine, 0.7f)), 1 - Math.Abs(2 * shine - 1)),
                    (i, along) => new() { Color = colors[i % colors.Length], Size = Vector3.One * bead });
                AddThread(paths, options.Colors[0].Darkened(0.4f), 0.0009f);
                break;
            }
            case GarlandType.Popcorn:
            {
                float corn = Math.Max(0.5f * size, 0.005f), gap = Math.Max(corn * 0.82f, length / MaxPopcorn);
                // the first colour is the popcorn, the others the cranberries between them
                var berries = colors.Length > 1 ? colors[1..] : new[] { new Vector3(0.30f, 0.008f, 0.015f) };
                int count = 0;
                bool IsBerry(int i) => Rng.Mix(i, 77) % 100 < 17 && Rng.Mix(i - 1, 77) % 100 >= 17;
                var material = Piece(0, Mathf.Lerp(0.95f, 0.3f, shine), 0);
                for (int kind = 0; kind < 2; kind++)
                {
                    int k = kind;
                    String(paths, gap, Mesh("popcorn" + k, () => GarlandPieces.Popcorn(k)), material, (i, along) => IsBerry(i) || (i & 1) != k ? default : new()
                    {
                        Color = colors[0] * rng.Range(0.88f, 1), Size = new Vector3(rng.Range(0.9f, 1.15f), rng.Range(0.9f, 1.15f), rng.Range(0.9f, 1.15f)) * corn, Roll = rng.Range(0, Mathf.Tau), Lean = rng.Around(1.2f),
                    });
                }
                String(paths, gap, Mesh("berry", () => GarlandPieces.Bead(0.36f, 12, 1.18f)), Piece(0, 0.18f, 0), (i, along) => !IsBerry(i) ? default : new()
                    { Color = berries[count++ % berries.Length], Size = Vector3.One * corn * rng.Range(0.9f, 1.1f), Lean = rng.Around(0.3f) });
                AddThread(paths, new Color("e9e2d0"), 0.0008f);
                break;
            }
            case GarlandType.PaperChain:
            {
                float gap = Math.Max(0.76f * size, length / MaxPieces), stretch = gap / (0.76f * size);
                String(paths, gap, Mesh("loop", GarlandPieces.PaperLoop), Piece(0.75f * Mathf.SmoothStep(0.4f, 1, shine), Mathf.Lerp(0.95f, 0.28f, shine), 0), (i, along) => new()
                    { Color = colors[i % colors.Length], Size = new Vector3(1, stretch, 1) * size, Roll = (i & 1) * Mathf.Pi / 2 + 0.6f + rng.Around(0.25f), Lean = rng.Around(0.12f) });
                break;
            }
            case GarlandType.Stars:
            {
                float gap = Math.Max(1.45f * size, length / MaxPieces);
                String(paths, gap, Mesh("star", GarlandPieces.Star), Piece(0.8f * shine, Mathf.Lerp(0.85f, 0.2f, shine), 0), (i, along) => new()
                    { Color = colors[i % colors.Length], Size = Vector3.One * size * rng.Range(0.88f, 1.1f), Roll = rng.Around(0.5f), IsUpright = true, Lean = rng.Around(0.35f) });
                AddThread(paths, options.Colors[0].Darkened(0.3f), 0.0009f);
                break;
            }
            case GarlandType.Ribbon: AddRibbon(paths, size, length, colors, shine); break;
        }
    }

    /// <summary>A piece on the string; one without size is left out.</summary>
    private struct Bit
    {
        public Vector3 Color, Size;
        /// <summary>Turned around the string, and tilted away from it, in radians.</summary>
        public float Roll, Lean;
        /// <summary>Its top points up instead of along the string.</summary>
        public bool IsUpright;
    }

    // strings pieces at equal distances on the paths
    private void String(List<SurfacePath> paths, float gap, Mesh mesh, Material material, Func<int, float, Bit> bit)
    {
        const int stride = 16;
        int total = 0;
        foreach (var path in paths) total += Math.Max(Mathf.RoundToInt(path.Length / gap), 1);
        var buffer = new float[total * stride];
        int count = 0, index = 0;
        float before = 0, reach = 0;
        Vector3 low = Vector3.One * 1e9f, high = -low;
        foreach (var path in paths)
        {
            int pieces = Math.Max(Mathf.RoundToInt(path.Length / gap), 1);
            for (int i = 0; i < pieces; i++, index++)
            {
                float along = path.Length * (i + 0.5f) / pieces;
                var piece = bit(index, before + along);
                if (piece.Size == Vector3.Zero) continue;
                var place = path.At(along, out var tangent, out var outward);
                Vector3 y = tangent, z = outward;
                if (piece.IsUpright) { y = (Vector3.Up - outward * outward.Y).Normalized(); y = y.Rotated(z, piece.Roll); z = z.Rotated(y, piece.Lean); }
                else { z = z.Rotated(y, piece.Roll); var x0 = y.Cross(z); y = y.Rotated(x0, piece.Lean); z = z.Rotated(x0, piece.Lean); }
                var x = y.Cross(z) * piece.Size.X; y *= piece.Size.Y; z *= piece.Size.Z;
                int k = count++ * stride;
                buffer[k] = x.X; buffer[k + 1] = y.X; buffer[k + 2] = z.X; buffer[k + 3] = place.X;
                buffer[k + 4] = x.Y; buffer[k + 5] = y.Y; buffer[k + 6] = z.Y; buffer[k + 7] = place.Y;
                buffer[k + 8] = x.Z; buffer[k + 9] = y.Z; buffer[k + 10] = z.Z; buffer[k + 11] = place.Z;
                buffer[k + 12] = piece.Color.X; buffer[k + 13] = piece.Color.Y; buffer[k + 14] = piece.Color.Z; buffer[k + 15] = (index * 0.618034f) % 1;
                low = low.Min(place); high = high.Max(place); reach = Math.Max(reach, piece.Size.Length());
            }
            before += path.Length;
        }
        if (count == 0) return;
        Array.Resize(ref buffer, count * stride);
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = count };
        multi.Buffer = buffer;
        multi.CustomAabb = new Aabb(low, high - low).Grow(reach);
        var node = new MultiMeshInstance3D { Multimesh = multi, MaterialOverride = material };
        // the 3D model has simpler pieces
        foreach (var (name, known) in _meshes) if (known == mesh) node.SetMeta("piece", name);
        AddChild(node);
    }

    private void AddThread(List<SurfacePath> paths, Color color, float radius)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/wire.gdshader") };
        material.SetShaderParameter("color", color);
        material.SetShaderParameter("radius", radius);
        AddChild(new MeshInstance3D { Mesh = Thread.Mesh(paths, radius, material), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    // a flat band whose face looks away from the tree, in gentle waves
    private void AddRibbon(List<SurfacePath> paths, float width, float length, Vector3[] colors, float shine)
    {
        const int across = 6;
        float step = Math.Max(Mathf.Clamp(width * 0.3f, 0.008f, 0.02f), length / MaxRibbonRows), wave = Mathf.Clamp(width * 3.6f, 0.09f, 0.32f);
        int total = 0;
        foreach (var path in paths) total += Math.Max(Mathf.CeilToInt(path.Length / step), 2) + 1;
        var points = new Vector3[total * (across + 1)]; var normals = new Vector3[points.Length]; var uvs = new Vector2[points.Length];
        var indices = new int[(total - paths.Count) * across * 6];
        int v = 0, n = 0;
        foreach (var path in paths)
        {
            int rows = Math.Max(Mathf.CeilToInt(path.Length / step), 2);
            for (int i = 0; i <= rows; i++)
            {
                float along = path.Length * i / rows, x = along / wave * Mathf.Tau;
                var place = path.At(along, out var tangent, out var outward);
                float swing = 0.32f * Mathf.Sin(0.77f * x + 1) + 0.12f * Mathf.Sin(1.9f * x);
                var face = outward.Rotated(tangent, swing); var side = tangent.Cross(face);
                place += outward * (width * 0.10f * (1 + Mathf.Sin(x)));
                for (int s = 0; s <= across; s++)
                {
                    // slightly hollow, more so by turns at the upper and the lower edge
                    float u = s / (float)across, w = 2 * u - 1, curl = 0.10f + 0.10f * w * Mathf.Sin(1.31f * x);
                    points[v] = place + side * (w * width / 2) + face * (width * curl * w * w);
                    normals[v] = (face - side * (4 * curl * w)).Normalized();
                    uvs[v] = new(u, along / width);
                    if (i > 0 && s > 0)
                    {
                        int a = v - across - 2, b = v - across - 1, c = v - 1;
                        indices[n++] = a; indices[n++] = b; indices[n++] = c; indices[n++] = b; indices[n++] = v; indices[n++] = c;
                    }
                    v++;
                }
            }
        }
        // the face of a row that turns has to follow its neighbours: smooth normals out of the points themselves
        for (int i = across + 1; i < v - across - 1; i++)
        {
            var along = points[i + across + 1] - points[i - across - 1];
            var normal = normals[i] - along * (normals[i].Dot(along) / Math.Max(along.LengthSquared(), 1e-9f));
            if (normal.LengthSquared() > 0.2f && along.LengthSquared() < 9 * step * step) normals[i] = normal.Normalized();
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = points;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals;
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Godot.Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/garland_ribbon.gdshader") };
        var stripes = new Vector3[TreeDesign.MaxColors];
        colors.CopyTo(stripes, 0);
        material.SetShaderParameter("colors", stripes);
        material.SetShaderParameter("color_count", colors.Length);
        material.SetShaderParameter("shine", shine);
        mesh.SurfaceSetMaterial(0, material);
        AddChild(new MeshInstance3D { Mesh = mesh });
    }

    private ArrayMesh Mesh(string name, Func<MeshKit> make) => _meshes.TryGetValue(name, out var mesh) ? mesh : _meshes[name] = make().ToMesh();

    private static ShaderMaterial Foil(float shine)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/garland_tinsel.gdshader") };
        material.SetShaderParameter("shine", shine);
        return material;
    }

    private static ShaderMaterial Piece(float metallic, float roughness, float pearl)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/garland_piece.gdshader") };
        material.SetShaderParameter("metallic", metallic);
        material.SetShaderParameter("roughness", roughness);
        material.SetShaderParameter("pearl", pearl);
        return material;
    }
}
