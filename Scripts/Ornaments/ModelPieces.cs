using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>What a piece of an ornament or topper is made of; the ornament shaders read it from the alpha of the vertex colour.</summary>
public enum Part
{
    /// <summary>The main colour with the pattern, in the chosen finish.</summary>
    Body,
    /// <summary>The second (pattern) colour in the chosen finish.</summary>
    Second,
    /// <summary>Polished metal of its own colour.</summary>
    Metal,
    /// <summary>Its own colour, dull.</summary>
    Own,
    /// <summary>Slanted stripes of both colours; UV as made by <see cref="MeshKit.Tube"/>.</summary>
    Candy,
    /// <summary>The second colour, like sugar icing, whatever the finish.</summary>
    Icing,
    /// <summary>The main colour in the chosen finish, without the pattern.</summary>
    Plain,
}

/// <summary>Pieces that the ornaments and the toppers are modelled from, besides those of <see cref="MeshKit"/>.</summary>
public static class ModelPieces
{
    public static readonly Color Gold = new("d9ab52"), Brass = new("b98a3c");

    /// <summary>Tone darkens the colour (hollows); shine is the share of the inner glow it lets out.</summary>
    public static void Paint(this MeshKit kit, Part part, float tone = 1, float shine = 1) => kit.Tint = new Color(tone, shine, 0, Code(part));
    /// <summary>For the parts with a colour of their own.</summary>
    public static void Paint(this MeshKit kit, Part part, Color color) => kit.Tint = new Color(color, Code(part));
    private static float Code(Part part) => ((int)part + 1) * 20 / 255f;

    /// <summary>A curved surface over u, v = 0..1, smooth, seen from the side away from its middle (or from the other side).</summary>
    public static void Surface(this MeshKit kit, Func<float, float, Vector3> at, int across, int along, bool inside = false)
    {
        var points = new Vector3[(across + 1) * (along + 1)];
        var normals = new Vector3[points.Length];
        var middle = Vector3.Zero;
        float facing = 0;
        for (int i = 0; i < points.Length; i++) middle += points[i] = at(i % (across + 1) / (float)across, i / (across + 1) / (float)along);
        middle /= points.Length;
        for (int i = 0; i < points.Length; i++)
        {
            normals[i] = NormalOf(at, i % (across + 1) / (float)across, i / (across + 1) / (float)along);
            facing += normals[i].Dot(points[i] - middle);
        }
        float sign = facing < 0 != inside ? -1 : 1;
        Grid(kit, points, normals, across, along, sign, 0);
    }

    /// <summary>A thin ribbon over u (across) and v (along), visible from both sides.</summary>
    public static void Ribbon(this MeshKit kit, Func<float, float, Vector3> at, int across, int along, float thickness = 0.006f)
    {
        var points = new Vector3[(across + 1) * (along + 1)];
        var normals = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            float u = i % (across + 1) / (float)across, v = i / (across + 1) / (float)along;
            points[i] = at(u, v); normals[i] = NormalOf(at, u, v);
        }
        Grid(kit, points, normals, across, along, 1, thickness / 2);
        Grid(kit, points, normals, across, along, -1, thickness / 2);
    }

    private static Vector3 NormalOf(Func<float, float, Vector3> at, float u, float v)
    {
        const float e = 0.002f;
        // the poles of round shapes have no direction of their own: look a little beside them
        for (float inset = 0; inset < 0.05f; inset += 0.01f)
        {
            float x = Mathf.Clamp(u, inset, 1 - inset), y = Mathf.Clamp(v, inset, 1 - inset);
            var normal = (at(x + e, y) - at(x - e, y)).Cross(at(x, y + e) - at(x, y - e));
            if (normal.LengthSquared() > 1e-19f) return normal.Normalized();
        }
        return Vector3.Up;
    }

    private static void Grid(MeshKit kit, Vector3[] points, Vector3[] normals, int across, int along, float sign, float offset)
    {
        int first = kit.VertexCount, row = across + 1;
        for (int i = 0; i < points.Length; i++) kit.Vertex(points[i] + normals[i] * sign * offset, normals[i] * sign, new(i % row / (float)across, i / row / (float)along));
        for (int v = 0; v < along; v++)
            for (int u = 0; u < across; u++)
            {
                int a = v * row + u, b = a + 1, c = a + row, d = c + 1;
                if (points[a].DistanceSquaredTo(points[b]) > 1e-12f) kit.Triangle(first + a, first + b, first + c);
                if (points[c].DistanceSquaredTo(points[d]) > 1e-12f) kit.Triangle(first + b, first + d, first + c);
            }
    }

    /// <summary>A flat facet whose shading bulges a little away from the centre, so that reflections run over it like over cut glass.</summary>
    public static void Facet(this MeshKit kit, Vector3 a, Vector3 b, Vector3 c, Vector3 center, float bulge = 0.22f)
    {
        var normal = (b - a).Cross(c - a).Normalized();
        var middle = (a + b + c) / 3;
        if (normal.Dot(middle - center) < 0) normal = -normal;
        kit.Triangle(Corner(a, 0, 0), Corner(b, 1, 0), Corner(c, 0.5f, 1));

        int Corner(Vector3 p, float u, float v) => kit.Vertex(p, normal + (p - middle).Normalized() * bulge, new(u, v));
    }

    /// <summary>A long crystal between two points: a ridge along the front and the back, pointed at both ends.</summary>
    public static void Crystal(this MeshKit kit, Vector3 from, Vector3 to, float width, float thickness, float point)
    {
        var along = (to - from).Normalized();
        var side = along.Cross(Vector3.Back).Normalized() * width / 2;
        var ridge = Vector3.Back * thickness / 2;
        point = Math.Min(point, from.DistanceTo(to) * 0.45f);
        Vector3 a = from + along * point, b = to - along * point, center = (from + to) / 2;
        for (int s = -1; s <= 1; s += 2)
            for (int f = -1; f <= 1; f += 2)
            {
                kit.Facet(a + side * s, b + side * s, b + ridge * f, center, 0.1f);
                kit.Facet(a + side * s, b + ridge * f, a + ridge * f, center, 0.1f);
                kit.Facet(from, a + side * s, a + ridge * f, center, 0.1f);
                kit.Facet(to, b + side * s, b + ridge * f, center, 0.1f);
            }
    }

    /// <summary>A flat star: ridges to the points, valleys between them, a thin rim. Lies in the XY plane, front and back alike.</summary>
    public static void FacetedStar(this MeshKit kit, Vector3 center, float outer, float inner, float bulge, int points = 5, float rim = 0.012f, float turn = Mathf.Pi / 2)
    {
        for (int i = 0; i < points * 2; i++)
        {
            Vector3 a = At(i), b = At(i + 1);
            for (int side = -1; side <= 1; side += 2) kit.Facet(center + Vector3.Back * bulge * side, a + Vector3.Back * rim * side, b + Vector3.Back * rim * side, center);
            var outward = (a + b) / 2 - center;
            kit.Quad(a + Vector3.Back * rim, b + Vector3.Back * rim, b - Vector3.Back * rim, a - Vector3.Back * rim, outward);
        }

        Vector3 At(int i)
        {
            float angle = turn + Mathf.Pi * i / points, r = i % 2 == 0 ? outer : inner;
            return center + new Vector3(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r, 0);
        }
    }

    /// <summary>A six-armed snowflake of crystals in the XY plane, one arm straight up. Radius 0.5 when the scale is 1.</summary>
    public static void Snowflake(this MeshKit kit, Vector3 center, float scale, float thickness = 0.05f)
    {
        var back = kit.Transform;
        for (int arm = 0; arm < 6; arm++)
        {
            kit.Transform = back * new Transform3D(new Basis(Vector3.Back, arm * Mathf.Pi / 3).Scaled(Vector3.One * scale), center);
            kit.Crystal(Vector3.Zero, Vector3.Up * 0.44f, 0.036f, thickness, 0.02f);
            kit.Crystal(Vector3.Up * 0.40f, Vector3.Up * 0.5f, 0.062f, thickness * 1.1f, 0.05f);
            Branch(0.135f, 0.10f); Branch(0.235f, 0.17f); Branch(0.335f, 0.105f);
            // the star in the middle
            var out1 = new Vector3(Mathf.Sin(Mathf.Pi / 6), Mathf.Cos(Mathf.Pi / 6), 0);
            kit.Crystal(Vector3.Zero, out1 * 0.15f, 0.06f, thickness * 1.25f, 0.06f);
            kit.Crystal(Vector3.Up * 0.085f, out1 * 0.085f, 0.022f, thickness, 0.01f);
            kit.Crystal(out1 * 0.085f, new Vector3(Mathf.Sin(Mathf.Pi / 3), Mathf.Cos(Mathf.Pi / 3), 0) * 0.085f, 0.022f, thickness, 0.01f);
        }
        kit.Transform = back;

        void Branch(float y, float length)
        {
            for (int side = -1; side <= 1; side += 2)
                kit.Crystal(new(0, y, 0), new(side * length * 0.866f, y + length * 0.5f, 0), 0.03f, thickness * 0.8f, 0.03f);
        }
    }

    /// <summary>
    /// An outline in the XY plane given a thickness, with a rounded rim like a biscuit. The outline must be much rounder
    /// than the rim, except where it has real corners.
    /// </summary>
    public static void Slab(this MeshKit kit, Vector2[] outline, float depth, float round, int steps = 4)
    {
        if (Geometry2D.IsPolygonClockwise(outline)) Array.Reverse(outline);
        int count = outline.Length;
        Vector2[] before = new Vector2[count], after = new Vector2[count], corner = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            var next = (outline[(i + 1) % count] - outline[i]).Normalized();
            after[i] = new(next.Y, -next.X); before[(i + 1) % count] = after[i];
        }
        for (int i = 0; i < count; i++)
        {
            var middle = (before[i] + after[i]).Normalized();
            corner[i] = middle / Math.Max(middle.Dot(after[i]), 0.5f);
            if (before[i].Dot(after[i]) > 0.8f) before[i] = after[i] = middle;
        }
        // rows of the rim from the front face to the back face
        int rows = steps * 2 + 2;
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % count, first = kit.VertexCount;
            for (int r = 0; r < rows; r++)
            {
                (float inset, float z, float angle) = Rim(r);
                kit.Vertex(P(outline[i] - corner[i] * inset, z), Turned(after[i], angle), new(0, r / (rows - 1f)));
                kit.Vertex(P(outline[j] - corner[j] * inset, z), Turned(before[j], angle), new(1, r / (rows - 1f)));
            }
            for (int r = 0; r < rows - 1; r++) { int k = first + r * 2; kit.Triangle(k, k + 1, k + 2); kit.Triangle(k + 1, k + 3, k + 2); }
        }
        var inner = new Vector2[count];
        for (int i = 0; i < count; i++) inner[i] = outline[i] - corner[i] * round;
        var triangles = Geometry2D.TriangulatePolygon(inner);
        for (int side = -1; side <= 1; side += 2)
        {
            int first = kit.VertexCount;
            foreach (var p in inner) kit.Vertex(P(p, side * depth / 2), Vector3.Back * side, p);
            for (int i = 0; i + 2 < triangles.Length; i += 3) kit.Triangle(first + triangles[i], first + triangles[i + 1], first + triangles[i + 2]);
        }

        (float, float, float) Rim(int r)
        {
            bool front = r <= steps;
            float a = (front ? r : r - 1) / (steps * 2f) * Mathf.Pi;
            return (round * (1 - Mathf.Sin(a)), (depth / 2 - round) * (front ? 1 : -1) + round * Mathf.Cos(a), a);
        }
        static Vector3 Turned(Vector2 way, float a) => new(way.X * Mathf.Sin(a), way.Y * Mathf.Sin(a), Mathf.Cos(a));
        static Vector3 P(Vector2 p, float z) => new(p.X, p.Y, z);
    }

    /// <summary>A round ring of wire.</summary>
    public static void Ring(this MeshKit kit, Vector3 center, Vector3 axis, float radius, float wire, int sides = 16, int wireSides = 6)
    {
        var a = Mathf.Abs(axis.Y) > 0.9f ? Vector3.Right : axis.Cross(Vector3.Up).Normalized();
        var b = axis.Cross(a);
        var path = new Vector3[sides];
        for (int i = 0; i < sides; i++) path[i] = center + (a * Mathf.Cos(Mathf.Tau * i / sides) + b * Mathf.Sin(Mathf.Tau * i / sides)) * radius;
        kit.Tube(path, new[] { wire }, wireSides, closed: true);
    }

    /// <summary>One loop of a bow to the right of the knot: gathered at the knot, wide and round at its end, open to the side.</summary>
    public static void BowLoop(this MeshKit kit, Vector3 knot, float length, float width, float depth, float rise, int detail = 1)
    {
        kit.Ribbon((u, v) =>
        {
            float across = u * 2 - 1, turn = v * Mathf.Tau, reach = (1 - Mathf.Cos(turn)) / 2;
            float open = Mathf.Lerp(0.26f, 1, Mathf.SmoothStep(0, 0.75f, reach));
            float pleat = Mathf.Cos(across * Mathf.Pi * 2.5f) * 0.035f * (1 - Mathf.SmoothStep(0.1f, 0.8f, reach)) * width / 0.3f;
            float x = length * reach * (1 - 0.10f * across * across), z = depth * Mathf.Sin(turn) * (0.35f + 0.65f * reach) + pleat + (v < 0.5f ? 0.012f : -0.012f);
            return knot + new Vector3(x, rise * reach * reach + across * width / 2 * open, z);
        }, 8 * detail, 22 * detail);
    }

    /// <summary>A smooth curve through points.</summary>
    public static Vector2[] Smooth(IReadOnlyList<Vector2> points, int steps)
    {
        var curve = new List<Vector2>();
        for (int i = 0; i + 1 < points.Count; i++)
        {
            Vector2 a = points[Math.Max(i - 1, 0)], b = points[i], c = points[i + 1], d = points[Math.Min(i + 2, points.Count - 1)];
            for (int s = 0; s < steps; s++) curve.Add(b.CubicInterpolate(c, a, d, s / (float)steps));
        }
        curve.Add(points[^1]);
        return curve.ToArray();
    }

    /// <summary>The union of round-ended bars (from, to, radius), its inner corners filled, as one smooth outline.</summary>
    public static Vector2[] Blob(IReadOnlyList<(Vector2 From, Vector2 To, float R1, float R2)> bars, float fillet, float spacing)
    {
        Vector2[] outline = null;
        foreach (var (from, to, r1, r2) in bars)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < 28; i++) { var way = Vector2.Right.Rotated(Mathf.Tau * i / 28); points.Add(from + way * r1); points.Add(to + way * r2); }
            var hull = Geometry2D.ConvexHull(points.ToArray())[..^1];
            outline = outline == null ? hull : Geometry2D.MergePolygons(outline, hull)[0];
        }
        outline = Geometry2D.OffsetPolygon(outline, fillet, Geometry2D.PolyJoinType.Round)[0];
        outline = Geometry2D.OffsetPolygon(outline, -fillet, Geometry2D.PolyJoinType.Round)[0];
        // evenly spaced points, then rounded off
        float total = 0;
        for (int i = 0; i < outline.Length; i++) total += outline[i].DistanceTo(outline[(i + 1) % outline.Length]);
        int count = Math.Max((int)(total / spacing), 12), at = 0;
        var even = new Vector2[count];
        float passed = 0;
        for (int i = 0; i < count; i++)
        {
            float wanted = total * i / count, piece;
            while (passed + (piece = outline[at].DistanceTo(outline[(at + 1) % outline.Length])) < wanted && at < outline.Length - 1) { passed += piece; at++; }
            even[i] = outline[at].Lerp(outline[(at + 1) % outline.Length], Mathf.Clamp((wanted - passed) / Math.Max(piece, 1e-6f), 0, 1));
        }
        for (int pass = 0; pass < 2; pass++)
        {
            var copy = (Vector2[])even.Clone();
            for (int i = 0; i < count; i++) even[i] = (copy[i] * 2 + copy[(i + 1) % count] + copy[(i + count - 1) % count]) / 4;
        }
        return even;
    }
}
