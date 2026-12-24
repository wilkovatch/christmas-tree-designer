using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>
/// Builds meshes out of simple pieces: lathes, tubes, boxes, spheres, extruded outlines. Each piece is added under
/// <see cref="Transform"/> with the vertex colour <see cref="Tint"/>. Faces are visible from outside (Godot's clockwise winding).
/// </summary>
public sealed class MeshKit
{
    public Transform3D Transform = Transform3D.Identity;
    public Color Tint = Colors.White;

    private readonly List<Vector3> _points = new(), _normals = new();
    private readonly List<Vector2> _uvs = new();
    private readonly List<Color> _colors = new();
    private readonly List<int> _indices = new();

    public int VertexCount => _points.Count;
    public bool IsEmpty => _indices.Count == 0;

    public int Vertex(Vector3 point, Vector3 normal, Vector2 uv)
    {
        _points.Add(Transform * point);
        _normals.Add((Transform.Basis.Inverse().Transposed() * normal).Normalized());
        _uvs.Add(uv); _colors.Add(Tint);
        return _points.Count - 1;
    }

    /// <summary>A triangle of existing vertices, turned to face the side their normals point to.</summary>
    public void Triangle(int a, int b, int c)
    {
        var face = (_points[b] - _points[a]).Cross(_points[c] - _points[a]);
        bool counter = face.Dot(_normals[a] + _normals[b] + _normals[c]) > 0;
        _indices.Add(a);
        if (counter) { _indices.Add(c); _indices.Add(b); } else { _indices.Add(b); _indices.Add(c); }
    }

    /// <summary>A flat triangle facing the side of "outward".</summary>
    public void FlatTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
    {
        var normal = (b - a).Cross(c - a).Normalized();
        if (normal.Dot(outward) < 0) normal = -normal;
        Triangle(Vertex(a, normal, new(0, 0)), Vertex(b, normal, new(1, 0)), Vertex(c, normal, new(0.5f, 1)));
    }

    /// <summary>A flat four-sided face with corners in order around it, facing the side of "outward".</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
    {
        var normal = (b - a).Cross(c - a).Normalized();
        if (normal.Dot(outward) < 0) normal = -normal;
        int i = Vertex(a, normal, new(0, 0)); Vertex(b, normal, new(1, 0)); Vertex(c, normal, new(1, 1)); Vertex(d, normal, new(0, 1));
        Triangle(i, i + 1, i + 2); Triangle(i, i + 2, i + 3);
    }

    /// <summary>A profile (x = radius, y = height, from bottom to top) turned around the Y axis. UV: around, along the profile.
    /// Smooth across the profile unless the corner between two of its segments is sharper than 40°.</summary>
    public void Lathe(IReadOnlyList<Vector2> profile, int sides = 24)
    {
        float total = 0;
        for (int i = 1; i < profile.Count; i++) total += profile[i].DistanceTo(profile[i - 1]);
        float at = 0;
        for (int i = 1; i < profile.Count; i++)
        {
            Vector2 a = profile[i - 1], b = profile[i], normal = Normal(i);
            float length = a.DistanceTo(b);
            if (length < 1e-6f) continue;
            var low = Blend(i, i - 1, normal); var high = Blend(i, i + 1, normal);
            int row = _points.Count;
            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides; var way = TreeShape.Direction(u * Mathf.Tau);
                Vertex(way * a.X + Vector3.Up * a.Y, way * low.X + Vector3.Up * low.Y, new(u, at / total));
                Vertex(way * b.X + Vector3.Up * b.Y, way * high.X + Vector3.Up * high.Y, new(u, (at + length) / total));
            }
            for (int s = 0; s < sides; s++)
            {
                int k = row + 2 * s;
                if (a.X > 1e-6f) Triangle(k, k + 2, k + 1);
                if (b.X > 1e-6f) Triangle(k + 2, k + 3, k + 1);
            }
            at += length;
        }

        Vector2 Normal(int i) { var d = profile[i] - profile[i - 1]; return new Vector2(d.Y, -d.X).Normalized(); }
        Vector2 Blend(int i, int other, Vector2 normal)
        {
            if (other < 1 || other >= profile.Count || profile[other].DistanceTo(profile[other - 1]) < 1e-6f) return normal;
            var next = Normal(other);
            return next.Dot(normal) > 0.766f ? (next + normal).Normalized() : normal;
        }
    }

    public void Sphere(Vector3 center, float radius, int sides = 20, int rings = 12) => Ellipsoid(center, Vector3.One * radius, sides, rings);

    public void Ellipsoid(Vector3 center, Vector3 radii, int sides = 20, int rings = 12)
    {
        int first = _points.Count;
        for (int r = 0; r <= rings; r++)
            for (int s = 0; s <= sides; s++)
            {
                float v = r / (float)rings, u = s / (float)sides, polar = Mathf.Pi * v - Mathf.Pi / 2;
                var way = TreeShape.Direction(u * Mathf.Tau) * Mathf.Cos(polar) + Vector3.Up * Mathf.Sin(polar);
                Vertex(center + way * radii, way / radii, new(u, v));
            }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int k = first + r * (sides + 1) + s;
                if (r > 0) Triangle(k, k + 1, k + sides + 1);
                if (r < rings - 1) Triangle(k + 1, k + sides + 2, k + sides + 1);
            }
    }

    /// <summary>A box centred on a point, with flat faces.</summary>
    public void Box(Vector3 center, Vector3 size)
    {
        var h = size / 2;
        foreach (var n in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            var u = Mathf.Abs(n.Y) > 0.5f ? Vector3.Right : Vector3.Up; var v = n.Cross(u);
            var c = center + n * h; Vector3 a = u * h, b = v * h;
            Quad(c - a - b, c + a - b, c + a + b, c - a + b, n);
        }
    }

    /// <summary>A round tube along a path, with a radius for each point (one value: the same for all). UV: around, length along in metres.</summary>
    public void Tube(IReadOnlyList<Vector3> path, IReadOnlyList<float> radii, int sides = 8, bool closed = false, bool caps = true)
    {
        int count = path.Count;
        if (count < 2) return;
        var tangent = Way(0);
        var normal = Mathf.Abs(tangent.Y) < 0.9f ? tangent.Cross(Vector3.Up).Normalized() : tangent.Cross(Vector3.Right).Normalized();
        int first = _points.Count, rows = closed ? count + 1 : count;
        float along = 0;
        for (int i = 0; i < rows; i++)
        {
            var next = Way(i);
            var axis = tangent.Cross(next);
            if (axis.LengthSquared() > 1e-10f) normal = normal.Rotated(axis.Normalized(), tangent.AngleTo(next));
            tangent = next;
            normal = (normal - tangent * normal.Dot(tangent)).Normalized();
            var other = tangent.Cross(normal);
            if (i > 0) along += path[i % count].DistanceTo(path[i - 1]);
            float r = radii[Math.Min(i % count, radii.Count - 1)];
            for (int s = 0; s <= sides; s++)
            {
                float u = s / (float)sides; var way = normal * Mathf.Cos(u * Mathf.Tau) + other * Mathf.Sin(u * Mathf.Tau);
                Vertex(path[i % count] + way * r, way, new(u, along));
            }
        }
        for (int i = 0; i < rows - 1; i++)
            for (int s = 0; s < sides; s++)
            {
                int k = first + i * (sides + 1) + s;
                Triangle(k, k + 1, k + sides + 1); Triangle(k + 1, k + sides + 2, k + sides + 1);
            }
        if (closed || !caps) return;
        Cap(path[0], -Way(0), first, radii[0]); Cap(path[^1], Way(count - 1), first + (rows - 1) * (sides + 1), radii[^1]);

        void Cap(Vector3 center, Vector3 outward, int ring, float radius)
        {
            if (radius < 1e-6f) return;
            int c = Vertex(center, outward, new(0.5f, 0.5f)), row = _points.Count;
            var back = Transform.AffineInverse();
            for (int s = 0; s <= sides; s++) Vertex(back * _points[ring + s], outward, new(0.5f, 0.5f));
            for (int s = 0; s < sides; s++) Triangle(c, row + s, row + s + 1);
        }

        Vector3 Way(int i)
        {
            Vector3 d;
            if (closed) d = path[(i + 1) % count] - path[(i + count - 1) % count];
            else d = path[Math.Min(i + 1, count - 1)] - path[Math.Max(i - 1, 0)];
            return d.LengthSquared() > 1e-14f ? d.Normalized() : Vector3.Up;
        }
    }

    /// <summary>
    /// An outline in the XY plane given a thickness along Z (centred on 0). With a bevel the rim is cut at 45° (the outline
    /// shrinks by the bevel at the front and back). UV: the outline's bounds. Any simple polygon, in either direction.
    /// </summary>
    public void Extrude(Vector2[] outline, float depth, float bevel = 0)
    {
        if (Geometry2D.IsPolygonClockwise(outline)) { outline = (Vector2[])outline.Clone(); Array.Reverse(outline); }
        int count = outline.Length;
        Vector2 min = outline[0], max = outline[0];
        foreach (var p in outline) { min = min.Min(p); max = max.Max(p); }
        var size = max - min;
        var inner = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            Vector2 before = (outline[i] - outline[(i + count - 1) % count]).Normalized(), after = (outline[(i + 1) % count] - outline[i]).Normalized();
            Vector2 a = new(-before.Y, before.X), b = new(-after.Y, after.X), mid = (a + b).Normalized();
            inner[i] = outline[i] + mid * (bevel / Math.Max(mid.Dot(a), 0.4f));
        }
        var triangles = Geometry2D.TriangulatePolygon(inner);
        if (triangles.Length == 0) { inner = outline; triangles = Geometry2D.TriangulatePolygon(outline); }
        float half = depth / 2, edge = Math.Max(half - bevel, 0);
        foreach (int side in new[] { 1, -1 })
        {
            int first = _points.Count;
            foreach (var p in inner) Vertex(new(p.X, p.Y, side * half), new(0, 0, side), (p - min) / size);
            for (int i = 0; i + 2 < triangles.Length; i += 3) Triangle(first + triangles[i], first + triangles[i + 1], first + triangles[i + 2]);
        }
        for (int i = 0; i < count; i++)
        {
            int j = (i + 1) % count;
            var way = outline[j] - outline[i];
            var outward = new Vector3(way.Y, -way.X, 0).Normalized();
            if (edge > 0) Quad(P(outline[i], -edge), P(outline[j], -edge), P(outline[j], edge), P(outline[i], edge), outward);
            if (bevel <= 0) continue;
            Quad(P(outline[i], edge), P(outline[j], edge), P(inner[j], half), P(inner[i], half), outward + Vector3.Back);
            Quad(P(outline[i], -edge), P(outline[j], -edge), P(inner[j], -half), P(inner[i], -half), outward + Vector3.Forward);
        }

        static Vector3 P(Vector2 p, float z) => new(p.X, p.Y, z);
    }

    /// <summary>The mesh, with tangents when it needs them for normal maps. Adds a surface to "mesh" when one is given.</summary>
    public ArrayMesh ToMesh(Material material = null, ArrayMesh mesh = null, bool tangents = false)
    {
        mesh ??= new ArrayMesh();
        if (IsEmpty) return mesh;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _uvs.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colors.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
        if (tangents)
        {
            var tool = new SurfaceTool();
            tool.CreateFromArrays(arrays);
            tool.GenerateTangents();
            arrays = tool.CommitToArrays();
        }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        if (material != null) mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
        return mesh;
    }
}
