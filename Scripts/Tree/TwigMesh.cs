using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>
/// A piece of shoot covered with needles or strips of foil, along +Y from 0 to <see cref="Piece"/> with its upper side
/// towards +Z. Only centre lines: foliage_ribbon.gdshaderinc gives the ribbons their width and explains the vertex data.
/// </summary>
public sealed class TwigMesh
{
    /// <summary>Length of the piece in metres, at a detail scale of 1.</summary>
    public const float Piece = 0.085f;

    private readonly List<Vector3> _points = new(), _normals = new();
    private readonly List<float> _tangents = new();
    private readonly List<Vector2> _uvs = new(), _widths = new();
    private readonly List<Color> _colors = new();
    private readonly List<int> _indices = new();

    /// <summary>Makes the mesh of a style. The end piece has needles closing over its tip. A shadow mesh has few but wide
    /// needles: the same shade for a fraction of the triangles.</summary>
    public static ArrayMesh Build(TreeStyle style, bool end, int variant, float needleLength, float share, bool shadow)
    {
        var rng = new Rng(variant * 2 + (end ? 1 : 0), 77 + (int)style);
        var mesh = new TwigMesh();
        // longer needles hide more of each other: fewer will do
        float amount = share * Mathf.Pow(needleLength, -0.25f), wide = Mathf.Pow(share, -0.6f);
        int count = Mathf.RoundToInt(amount * style switch { TreeStyle.Spruce => 104, TreeStyle.Pine => 74, TreeStyle.Tinsel => 62, _ => 88 });
        if (end) count = Mathf.RoundToInt(count * 1.15f);
        if (shadow) { count = Math.Max(count / 4, 8); wide *= 2.4f; }
        for (int i = 0; i < count; i++)
        {
            float t = (i + 0.5f + rng.Around(0.4f)) / count;
            // how much this needle belongs to the closing tip
            float close = end ? Mathf.SmoothStep(0.55f, 1, t) : 0;
            switch (style)
            {
                case TreeStyle.Spruce: mesh.SpruceNeedle(rng, i, t, close, needleLength, wide, shadow); break;
                case TreeStyle.Pine: mesh.PineNeedle(rng, i, t, close, needleLength, wide, shadow); break;
                case TreeStyle.Tinsel: mesh.Foil(rng, i, t, close, needleLength, wide, shadow); break;
                default: mesh.FirNeedle(rng, i, t, close, needleLength, wide, shadow); break;
            }
        }
        if (!shadow) mesh.Stem(style, end);
        return mesh.ToMesh();
    }

    // flat blades in two combed rows with shorter ones swept over the top, none underneath
    private void FirNeedle(Rng rng, int i, float t, float close, float size, float wide, bool shadow)
    {
        float side = i % 2 == 0 ? 1 : -1, row = rng.Value;
        // from the upper side: 0 on top, 100 a little under the horizontal
        float around = row < 0.62f ? rng.Range(62, 102) : rng.Range(4, 62), top = 1 - around / 100;
        float open = Mathf.Lerp(Mathf.Lerp(66, 38, top) + rng.Around(7), 14 + 16 * rng.Value, close);
        float length = 0.0265f * size * Mathf.Lerp(1, 0.66f, Math.Max(top, 0)) * rng.Range(0.84f, 1.1f) * Mathf.Lerp(1, 0.72f, close);
        Needle(t, side * around, open, length, 0.00105f * wide, 0.10f, rng, shadow, 1);
    }

    // stiff and sharp, all around the shoot, bent forwards
    private void SpruceNeedle(Rng rng, int i, float t, float close, float size, float wide, bool shadow)
    {
        float around = i * 137.5f + rng.Around(14), under = Mathf.Max(0, -Mathf.Cos(Mathf.DegToRad(around)));
        float open = Mathf.Lerp(56 + rng.Around(8), 10 + 24 * rng.Value, close);
        float length = 0.0205f * size * rng.Range(0.82f, 1.12f) * (1 - 0.25f * under) * Mathf.Lerp(1, 0.75f, close);
        Needle(t, around, open, length, 0.00078f * wide, -0.16f, rng, shadow, 0);
    }

    // pairs of long thin needles, swept forwards, a brush at the end
    private void PineNeedle(Rng rng, int i, float t, float close, float size, float wide, bool shadow)
    {
        float around = i / 2 * 137.5f + (i % 2 == 0 ? 7 : -7) + rng.Around(5);
        float open = Mathf.Lerp(40 + rng.Around(11), 8 + 34 * rng.Value, close) + (i % 2 == 0 ? 3 : -3);
        float length = 0.064f * size * rng.Range(0.75f, 1.12f);
        Needle(t, around, open, length, 0.00072f * wide, 0.10f * rng.Around(1) - 0.05f, rng, shadow, 0);
    }

    // curled strips standing out on all sides
    private void Foil(Rng rng, int i, float t, float close, float size, float wide, bool shadow)
    {
        float around = i * 137.5f + rng.Around(25), open = Mathf.Lerp(72 + rng.Around(16), 15 + 40 * rng.Value, close);
        float length = 0.040f * size * rng.Range(0.75f, 1.15f);
        Needle(t, around, open, length, 0.0013f * wide, rng.Around(0.35f), rng, shadow, 2);
    }

    /// <param name="around">Degrees around the shoot, 0 at its upper side.</param>
    /// <param name="open">Degrees between the needle and the shoot.</param>
    /// <param name="bend">How far the tip leaves the straight line, as a share of the length (positive: to the upper side of the needle).</param>
    /// <param name="shape">0 a spike, 1 a blade with parallel sides, 2 a twisted strip.</param>
    private void Needle(float t, float around, float open, float length, float halfWidth, float bend, Rng rng, bool shadow, int shape)
    {
        float a = Mathf.DegToRad(around), o = Mathf.DegToRad(open);
        var outward = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
        var direction = outward * Mathf.Sin(o) + Vector3.Up * Mathf.Cos(o);
        // the blade's upper side: towards the light above the shoot for flat needles, towards the shoot's end for the others
        var upper = shape == 1 ? Vector3.Back + Vector3.Up * 0.3f + new Vector3(rng.Around(0.35f), rng.Around(0.35f), 0) : shape == 2 ? rng.Direction() : Vector3.Up;
        upper -= direction * upper.Dot(direction);
        upper = upper.LengthSquared() > 1e-4f ? upper.Normalized() : direction.Cross(Vector3.Right).Normalized();
        var from = Vector3.Up * (t * Piece) + outward * 0.0012f;
        float random = rng.Value, high = 0.5f + 0.5f * Mathf.Cos(a);
        int steps = shadow ? 1 : shape == 2 ? 3 : 2;
        int first = _points.Count;
        float twist = shape == 2 && !shadow ? rng.Around(1.1f) : 0;
        for (int s = 0; s < steps || (s == steps && shape == 2); s++)
        {
            float u = shape == 0 || shadow ? s * 0.55f : shape == 1 ? s * 0.8f : s / (float)steps;
            var normal = (upper - direction * (2 * bend * u)).Normalized();
            var across = direction.Cross(normal).Normalized();
            if (twist != 0) { normal = normal.Rotated(direction, twist * s); across = direction.Cross(normal).Normalized(); normal = across.Cross(direction).Normalized(); }
            float width = halfWidth * (shape == 0 ? (s == 0 ? 0.9f : 0.75f) : shape == 1 ? (s == 0 ? 0.62f : 1) : 1);
            var at = from + direction * (u * length) + upper * (bend * u * u * length);
            for (int side = -1; side <= 1; side += 2) Add(at, normal, across, side, u, width, halfWidth, new Color(random, high, t, 0));
        }
        if (shape == 2 && !shadow)
        {
            for (int s = 0; s < steps; s++) Quad(first + 2 * s);
            return;
        }
        for (int s = 0; s < steps - 1; s++) Quad(first + 2 * s);
        var end = (upper - direction * (2 * bend)).Normalized();
        int last = Add(from + direction * length + upper * (bend * length), end, direction.Cross(end).Normalized(), 0, 1, 0, halfWidth, new Color(random, high, t, 0));
        int row = first + 2 * (steps - 1);
        _indices.Add(row); _indices.Add(row + 1); _indices.Add(last);
    }

    // the wood of the shoot, with a bud at the end
    private void Stem(TreeStyle style, bool end)
    {
        float thick = style == TreeStyle.Pine ? 0.0021f : style == TreeStyle.Tinsel ? 0.0012f : 0.0015f;
        int first = _points.Count;
        for (int s = 0; s < 2; s++)
            for (int side = -1; side <= 1; side += 2) Add(Vector3.Up * (s * Piece * (end ? 0.97f : 1.02f)), Vector3.Back, Vector3.Right, side, s, thick * (end && s == 1 ? 0.6f : 1), thick, new Color(0.5f, 0.5f, s, 1));
        Quad(first);
        if (!end || style == TreeStyle.Tinsel) return;
        first = _points.Count;
        float bud = style == TreeStyle.Pine ? 0.015f : 0.007f;
        for (int s = 0; s < 3; s++)
            for (int side = -1; side <= 1; side += 2) Add(Vector3.Up * (Piece * 0.97f + bud * s * 0.5f), Vector3.Back, Vector3.Right, side, 0, bud * (s == 1 ? 0.15f : s == 0 ? 0.12f : 0.02f), bud * 0.15f, new Color(1, 0.8f, 1, 1));
        Quad(first); Quad(first + 2);
    }

    private int Add(Vector3 at, Vector3 normal, Vector3 across, float side, float along, float halfWidth, float greatest, Color data)
    {
        _points.Add(at); _normals.Add(normal);
        _tangents.Add(across.X); _tangents.Add(across.Y); _tangents.Add(across.Z); _tangents.Add(1);
        _uvs.Add(new(side, along)); _widths.Add(new(halfWidth, greatest)); _colors.Add(data);
        return _points.Count - 1;
    }

    private void Quad(int i)
    {
        _indices.Add(i); _indices.Add(i + 1); _indices.Add(i + 2);
        _indices.Add(i + 1); _indices.Add(i + 3); _indices.Add(i + 2);
    }

    private ArrayMesh ToMesh()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Tangent] = _tangents.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _widths.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
