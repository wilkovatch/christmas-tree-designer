using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>A line laid on the tree: points close to each other, with the outward direction at each.</summary>
public sealed class SurfacePath
{
    public readonly List<Vector3> Points = new(), Outward = new();
    private readonly List<float> _along = new();

    public float Length => _along.Count == 0 ? 0 : _along[^1];

    public void Add(Vector3 point, Vector3 outward)
    {
        if (Points.Count > 0 && point.DistanceSquaredTo(Points[^1]) < 1e-7f) return;
        _along.Add(Points.Count == 0 ? 0 : Length + point.DistanceTo(Points[^1]));
        Points.Add(point); Outward.Add(outward);
    }

    public float Along(int index) => _along[index];

    /// <summary>The place at a distance from the start. The path has at least two points.</summary>
    public Vector3 At(float along, out Vector3 tangent, out Vector3 outward)
    {
        int i = _along.BinarySearch(along);
        i = Math.Clamp(i < 0 ? ~i - 1 : i, 0, Points.Count - 2);
        float t = Mathf.Clamp((along - _along[i]) / (_along[i + 1] - _along[i]), 0, 1);
        tangent = (Points[i + 1] - Points[i]).Normalized();
        outward = Outward[i].Lerp(Outward[i + 1], t);
        outward = (outward - tangent * outward.Dot(tangent)).Normalized();
        if (outward.LengthSquared() < 0.5f) outward = tangent.Cross(Mathf.Abs(tangent.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        return Points[i].Lerp(Points[i + 1], t);
    }
}

/// <summary>
/// Plans lines over the tree as angles (x) and height shares (y), and lays them on its surface. Heights are spread by the
/// distance along the slope of the tree, so that rows look equally far apart on round shapes too.
/// </summary>
public sealed class Router
{
    private const int Steps = 64;
    /// <summary>Distance between the points of a plan, in metres.</summary>
    private const float PlanStep = 0.03f;

    private readonly TreeShape _shape;
    private readonly float[] _slope = new float[Steps + 1];
    private readonly bool _isPaper;
    // for a tree of slats, lines that go around it are pulled tight over the ends of the slats at their height
    private readonly bool _isTight;
    // the hang points in a grid of cells: the last one of each cell and the one before each
    private readonly Dictionary<(int, int, int), int> _cells = new();
    private readonly int[] _next;
    private const float Cell = 0.1f;

    /// <summary>"snaps" is for lines that rest on branches (see <see cref="Rest"/>), "goesAround" for those that go around the tree rather than up and down.</summary>
    public Router(TreeShape shape, bool snaps, bool goesAround)
    {
        _shape = shape;
        _isTight = goesAround && shape.Options.Style == TreeStyle.Planks;
        _isPaper = shape.Options.Style == TreeStyle.Paper;
        for (int i = 1; i <= Steps; i++)
        {
            float low = (i - 1f) / Steps, high = i / (float)Steps;
            _slope[i] = _slope[i - 1] + new Vector2(shape.Envelope(high) - shape.Envelope(low), shape.Y(high) - shape.Y(low)).Length();
        }
        if (!snaps || _isPaper || _isTight) return;
        _next = new int[shape.HangPoints.Count];
        for (int i = 0; i < _next.Length; i++)
        {
            var cell = CellOf(shape.HangPoints[i].Position);
            _next[i] = _cells.TryGetValue(cell, out int last) ? last : -1;
            _cells[cell] = i;
        }
    }

    /// <summary>Metres along the slope from the bottom of the foliage to a height share.</summary>
    public float Slope(float height)
    {
        float x = Mathf.Clamp(height, 0, 1) * Steps; int i = Math.Min((int)x, Steps - 1);
        return Mathf.Lerp(_slope[i], _slope[i + 1], x - i);
    }

    public float HeightAt(float slope)
    {
        int i = Array.BinarySearch(_slope, slope);
        i = Math.Clamp(i < 0 ? ~i - 1 : i, 0, Steps - 1);
        return Mathf.Clamp((i + (slope - _slope[i]) / (_slope[i + 1] - _slope[i])) / Steps, 0, 1);
    }

    /// <summary>The area of the tree's surface between two heights, in square metres.</summary>
    public float Area(float from, float to)
    {
        float area = 0;
        for (int i = 0; i < 16; i++)
        {
            float a = Mathf.Lerp(from, to, i / 16f), b = Mathf.Lerp(from, to, (i + 1) / 16f);
            area += Mathf.Tau * _shape.Envelope((a + b) / 2) * (Slope(b) - Slope(a));
        }
        return area;
    }

    /// <summary>Times around that still leave a gap between the rows when the band is thin.</summary>
    public float FittingTurns(float from, float to, float turns, float gap) => Math.Min(turns, Math.Max(1, (Slope(to) - Slope(from)) / gap));

    public List<Vector2> Spiral(float from, float to, float turns, float phase, bool reverse = false)
    {
        var plan = new List<Vector2>();
        float low = Slope(from), high = Slope(to), total = Mathf.Tau * turns, angle = 0, rise = (high - low) / total;
        while (true)
        {
            float height = HeightAt(low + rise * angle);
            plan.Add(new(phase + (reverse ? -angle : angle), height));
            if (angle >= total) return plan;
            angle = Math.Min(angle + Math.Min(PlanStep / new Vector2(_shape.Envelope(height), rise).Length(), 0.35f), total);
        }
    }

    /// <summary>A line straight over the slope between two places.</summary>
    public void LineTo(List<Vector2> plan, float angle, float height)
    {
        if (plan.Count == 0) { plan.Add(new(angle, height)); return; }
        var from = plan[^1];
        float low = Slope(from.Y), high = Slope(height);
        int steps = Math.Max(Mathf.CeilToInt(Math.Max(Math.Abs(high - low) / PlanStep, Math.Abs(angle - from.X) / 0.35f)), 1);
        for (int i = 1; i <= steps; i++) plan.Add(new(Mathf.Lerp(from.X, angle, i / (float)steps), HeightAt(Mathf.Lerp(low, high, i / (float)steps))));
    }

    /// <summary>The greatest height share (up to "to") at which this many lines around the tree still have a gap between them.</summary>
    public float HighestWithGap(int lines, float gap, float from, float to)
    {
        float need = lines * gap / Mathf.Tau;
        for (int i = 0; i < 40; i++)
        {
            float height = Mathf.Lerp(to, from, i / 40f);
            if (_shape.Envelope(height) >= need) return height;
        }
        return Mathf.Lerp(to, from, 0.6f);
    }

    /// <summary>Lays a plan as a wire that rests on branches near it and sags a little between them.</summary>
    public SurfacePath Rest(List<Vector2> plan, float depth, float sag, float step, Rng rng)
    {
        float span = _isPaper ? 0.1f : 0.17f * _shape.DetailScale;
        var supports = new List<Vector3>(); // angle, height in metres, radius
        float since = 0, next = 0;
        var before = Vector3.Zero;
        for (int i = 0; i < plan.Count; i++)
        {
            float angle = plan[i].X, height = plan[i].Y;
            var place = Surface(height, angle, depth);
            if (i > 0) since += place.DistanceTo(before);
            before = place;
            if (since < next && i < plan.Count - 1) continue;
            next = since + span * rng.Range(0.75f, 1.3f);
            float radius = new Vector2(place.X, place.Z).Length();
            if (_next != null && radius > 0.07f)
            {
                int hang = Nearest(place, 0.065f * _shape.DetailScale);
                if (hang >= 0)
                {
                    var point = _shape.HangPoints[hang];
                    angle += Mathf.AngleDifference(angle, point.Angle);
                    supports.Add(new(angle, point.Position.Y + 0.006f, new Vector2(point.Position.X, point.Position.Z).Length() + 0.004f));
                    continue;
                }
                place.Y += rng.Around(0.012f); radius += rng.Around(0.01f);
            }
            supports.Add(new(angle, place.Y, radius));
        }

        var path = new SurfacePath();
        for (int i = 0; i + 1 < supports.Count; i++)
        {
            Vector3 a = supports[Math.Max(i - 1, 0)], b = supports[i], c = supports[i + 1], d = supports[Math.Min(i + 2, supports.Count - 1)];
            float length = new Vector3((c.X - b.X) * (b.Z + c.Z) / 2, c.Y - b.Y, c.Z - b.Z).Length(), drop = sag * length * rng.Range(0.5f, 1.2f);
            int count = Math.Clamp(Mathf.CeilToInt(Math.Max(length / step, Math.Abs(c.X - b.X) / 0.3f)), 1, 40);
            for (int k = i == 0 ? 0 : 1; k <= count; k++)
            {
                float t = k / (float)count;
                var p = b.CubicInterpolate(c, a, d, t);
                p.Y -= drop * 4 * t * (1 - t);
                if (_isPaper) { p.X = Mathf.Lerp(b.X, c.X, t); p.Z = PaperRadius(p.Y); }
                var outward = TreeShape.Direction(p.X);
                path.Add(outward * Math.Max(p.Z, 0.004f) + Vector3.Up * p.Y, outward);
            }
        }
        return path;
    }

    /// <summary>
    /// Lays a plan as something heavier that is hooked on the outer branches at regular distances ("span", metres) and hangs in arcs
    /// between them, about "drop" metres low. Stays outside of the foliage by "lift". The stiffer it is ("bend": metres), the rounder it
    /// goes over the hooks.
    /// </summary>
    public SurfacePath Drape(List<Vector2> plan, float depth, float lift, float span, float drop, float bend, float step, Rng rng)
    {
        var path = new SurfacePath();
        float total = 0;
        var along = new float[plan.Count];
        for (int i = 1; i < plan.Count; i++) along[i] = total += Surface(plan[i].Y, plan[i].X, 0).DistanceTo(Surface(plan[i - 1].Y, plan[i - 1].X, 0));
        if (total < 1e-3f) return path;
        int spans = Math.Max(Mathf.RoundToInt(total / span), 1), count = Math.Max(Mathf.CeilToInt(total / step), spans * 4);
        var places = new Vector3[count + 1]; // angle, height in metres, radius
        var drops = new float[spans + 1];
        for (int i = 0; i <= spans; i++) drops[i] = drop * rng.Range(0.8f, 1.2f);
        for (int i = 0, k = 0; i <= count; i++)
        {
            float at = total * i / count, x = at / total * spans, t = x - Mathf.Floor(x);
            while (k < plan.Count - 2 && along[k + 1] < at) k++;
            var p = plan[k].Lerp(plan[k + 1], Mathf.Clamp((at - along[k]) / Math.Max(along[k + 1] - along[k], 1e-6f), 0, 1));
            float y = Math.Max(_shape.Y(p.Y) - drops[Math.Min((int)x, spans)] * 4 * t * (1 - t), 0.02f);
            places[i] = new(p.X, y, Outside(y, p.X, lift) * (_isPaper ? 1 : 1 - depth));
        }
        int around = Mathf.RoundToInt(bend / step);
        for (int i = 0; i <= count; i++)
        {
            float y = 0, parts = 0;
            for (int k = Math.Max(i - around, 0); k <= Math.Min(i + around, count); k++) { float w = around + 1 - Math.Abs(k - i); y += places[k].Y * w; parts += w; }
            y /= parts;
            // the average of its neighbours' radius: it doesn't follow every dent of the foliage
            float radius = 0, weights = 0;
            for (int k = Math.Max(i - 4, 0); k <= Math.Min(i + 4, count); k++) { float w = 5 - Math.Abs(k - i); radius += places[k].Z * w; weights += w; }
            float angle = places[i].X, height = _shape.HeightOf(y);
            const float e = 0.06f;
            float lean = (_shape.Envelope(height - e) - _shape.Envelope(height + e)) / (_shape.Y(Math.Min(height + e, 1)) - _shape.Y(Math.Max(height - e, 0)));
            var outward = (TreeShape.Direction(angle) + Vector3.Up * Mathf.Clamp(lean, -0.5f, 1.2f)).Normalized();
            path.Add(TreeShape.Direction(angle) * (radius / weights) + Vector3.Up * y + outward * lift, outward);
        }
        return path;
    }

    private Vector3 Surface(float height, float angle, float depth)
    {
        if (!_isPaper && !_isTight) return _shape.SurfacePoint(height, angle, depth);
        float y = _shape.Y(height);
        return TreeShape.Direction(angle) * (_isPaper ? PaperRadius(y) : TightRadius(y, angle)) + Vector3.Up * y;
    }

    // the outline around the slats near a height: straight from one end to the next. Slats farther away count as shorter, so
    // that the outline turns smoothly from slat to slat
    private float TightRadius(float y, float angle)
    {
        int count = _shape.Planks.Count;
        float pitch = (_shape.Top - _shape.Bottom) / count, reach = 2.2f * pitch;
        int middle = Mathf.RoundToInt((y - _shape.Planks[0].Y) / pitch);
        Span<float> angles = stackalloc float[8], lengths = stackalloc float[8];
        int near = 0;
        for (int i = Math.Max(middle - 3, 0); i <= Math.Min(middle + 3, count - 1); i++)
        {
            var plank = _shape.Planks[i]; float away = (plank.Y - y) / reach;
            if (Math.Abs(away) >= 1) continue;
            angles[near] = Mathf.PosMod(plank.Angle - angle, Mathf.Pi); lengths[near++] = 0.03f + plank.Length / 2 * Mathf.Sqrt(1 - away * away);
        }
        if (near == 0) return _shape.TrunkRadius + 0.02f;
        float radius = 0.045f;
        // every pair of ends with this direction between them: one at an angle a before it, the other at b after it
        for (int i = 0; i < near; i++)
        {
            float after = angles[i];
            for (int k = 0; k < near; k++)
            {
                float before = Mathf.Pi - angles[k], sin = Mathf.Sin(before + after);
                if (after < 1e-3f || before < 1e-3f) { radius = Math.Max(radius, lengths[after < 1e-3f ? i : k]); continue; }
                if (before + after < Mathf.Pi - 1e-3f) radius = Math.Max(radius, lengths[i] * lengths[k] * sin / (lengths[k] * Mathf.Sin(before) + lengths[i] * Mathf.Sin(after)));
            }
        }
        return radius + 0.004f;
    }

    // just outside of the paper cones and over their edges
    private float PaperRadius(float y)
    {
        float radius = 0;
        for (int i = -1; i <= 1; i++) radius = Math.Max(radius, _shape.Radius(_shape.HeightOf(y + i * 0.012f), 0));
        return radius + 0.003f;
    }

    private float Outside(float y, float angle, float reach)
    {
        if (_isTight) return TightRadius(y, angle);
        float radius = 0;
        for (int i = -1; i <= 1; i++) for (int k = -1; k <= 1; k++) radius = Math.Max(radius, _shape.Radius(_shape.HeightOf(y + i * (0.01f + reach)), angle + k * 0.05f));
        return radius;
    }

    private static (int, int, int) CellOf(Vector3 p) => (Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Y / Cell), Mathf.FloorToInt(p.Z / Cell));

    private int Nearest(Vector3 place, float reach)
    {
        (int x, int y, int z) = CellOf(place);
        int best = -1; float distance = reach * reach;
        for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++)
        {
            if (!_cells.TryGetValue((x + i, y + j, z + k), out int hang)) continue;
            for (; hang >= 0; hang = _next[hang])
            {
                float d = _shape.HangPoints[hang].Position.DistanceSquaredTo(place);
                if (d < distance) { distance = d; best = hang; }
            }
        }
        return best;
    }
}

/// <summary>Thin tubes along paths: wires and threads. Made straight into arrays, as they are long and made again at every change.</summary>
public static class Thread
{
    private const int Sides = 5;

    public static ArrayMesh Mesh(IReadOnlyList<SurfacePath> paths, float radius, Material material)
    {
        int rows = 0, pieces = 0;
        foreach (var path in paths) if (path.Points.Count > 1) { rows += path.Points.Count; pieces += path.Points.Count - 1; }
        var mesh = new ArrayMesh();
        if (pieces == 0) return mesh;
        var points = new Vector3[rows * (Sides + 1)]; var normals = new Vector3[points.Length]; var uvs = new Vector2[points.Length];
        var indices = new int[pieces * Sides * 6];
        int v = 0, n = 0;
        foreach (var path in paths)
        {
            int count = path.Points.Count;
            if (count < 2) continue;
            for (int i = 0; i < count; i++)
            {
                var tangent = (path.Points[Math.Min(i + 1, count - 1)] - path.Points[Math.Max(i - 1, 0)]).Normalized();
                var up = path.Outward[i] - tangent * path.Outward[i].Dot(tangent);
                up = up.LengthSquared() > 1e-4f ? up.Normalized() : tangent.Cross(Mathf.Abs(tangent.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
                var side = tangent.Cross(up);
                for (int s = 0; s <= Sides; s++)
                {
                    (float sin, float cos) = MathF.SinCos(Mathf.Tau * s / Sides);
                    var normal = up * cos + side * sin;
                    points[v] = path.Points[i] + normal * radius; normals[v] = normal; uvs[v] = new(s / (float)Sides, path.Along(i));
                    if (i > 0 && s > 0)
                    {
                        int a = v - Sides - 2, b = v - Sides - 1, c = v - 1;
                        indices[n++] = a; indices[n++] = b; indices[n++] = c; indices[n++] = b; indices[n++] = v; indices[n++] = c;
                    }
                    v++;
                }
            }
        }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Godot.Mesh.ArrayType.Max);
        arrays[(int)Godot.Mesh.ArrayType.Vertex] = points;
        arrays[(int)Godot.Mesh.ArrayType.Normal] = normals;
        arrays[(int)Godot.Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Godot.Mesh.ArrayType.Index] = indices;
        mesh.AddSurfaceFromArrays(Godot.Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, material);
        return mesh;
    }
}
