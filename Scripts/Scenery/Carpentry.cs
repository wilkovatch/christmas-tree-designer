using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>What a piece of a prop is made of: goes with its colour into the vertices, and room_prop.gdshader draws it. Wood has its grain along an axis.</summary>
public enum Stuff { Paint = 1, WoodX, WoodY, WoodZ, Fabric, Metal, Lamp, Brick, Marble, Embers, Flame, Picture, Greenery, Snow, LitWindow, Plaster, Glaze, Earth, Mirror }

/// <summary>The numbers of a MultiMesh, put together here and set all at once: only then can they be read back in a run without a screen.</summary>
public sealed class Instances
{
    private readonly List<float> _data = new();

    public Instances Add(Transform3D place)
    {
        for (int row = 0; row < 3; row++) { _data.Add(place.Basis.Column0[row]); _data.Add(place.Basis.Column1[row]); _data.Add(place.Basis.Column2[row]); _data.Add(place.Origin[row]); }
        return this;
    }

    /// <summary>The colour or the custom data of the one added last.</summary>
    public Instances With(Color numbers) { for (int i = 0; i < 4; i++) _data.Add(numbers[i]); return this; }

    public void Fill(MultiMesh mesh)
    {
        int count = _data.Count / (12 + (mesh.UseColors ? 4 : 0) + (mesh.UseCustomData ? 4 : 0));
        if (mesh.InstanceCount != count) mesh.InstanceCount = count;
        if (count > 0) mesh.Buffer = _data.ToArray();
        _data.Clear();
    }

    /// <summary>
    /// A MultiMesh from 16 numbers for each instance: the transform and the custom data. It gets white colours too: without them the
    /// OpenGL renderer multiplies the colours of the mesh by numbers that mean something else.
    /// </summary>
    public static MultiMesh Many(Mesh mesh, float[] numbers)
    {
        int count = numbers.Length / 16;
        var buffer = new float[count * 20];
        for (int i = 0; i < count; i++)
        {
            Array.Copy(numbers, i * 16, buffer, i * 20, 12);
            Array.Fill(buffer, 1, i * 20 + 12, 4);
            Array.Copy(numbers, i * 16 + 12, buffer, i * 20 + 16, 4);
        }
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = count };
        if (count > 0) many.Buffer = buffer;
        return many;
    }
}

/// <summary>Pieces of furniture and buildings for <see cref="MeshKit"/>.</summary>
public static class Carpentry
{
    public static MeshKit Use(this MeshKit kit, Stuff stuff, Color color)
    {
        kit.Tint = new Color(color, (int)stuff / 20f);
        return kit;
    }

    public static MeshKit Use(this MeshKit kit, Stuff stuff, string color) => kit.Use(stuff, new Color(color));

    /// <summary>The next pieces are placed here, turned around Y (degrees).</summary>
    public static MeshKit At(this MeshKit kit, float x, float y, float z, float turn = 0, float scale = 1)
    {
        kit.Transform = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(turn)).Scaled(Vector3.One * scale), new Vector3(x, y, z));
        return kit;
    }

    /// <summary>A box with cut edges that stands on a point.</summary>
    public static void Block(this MeshKit kit, float x, float y, float z, float width, float height, float depth, float bevel = 0.004f)
        => kit.Bevelled(new Vector3(x, y + height / 2, z), new Vector3(width, height, depth), bevel);

    public static void Bevelled(this MeshKit kit, Vector3 center, Vector3 size, float bevel)
    {
        var h = size / 2;
        bevel = Math.Min(bevel, Math.Min(h.X, Math.Min(h.Y, h.Z)) * 0.6f);
        Vector3 Corner(int x, int y, int z, int axis) => center + new Vector3(x * (axis == 0 ? h.X : h.X - bevel), y * (axis == 1 ? h.Y : h.Y - bevel), z * (axis == 2 ? h.Z : h.Z - bevel));
        for (int s = -1; s <= 1; s += 2)
        {
            kit.Quad(Corner(s, -1, -1, 0), Corner(s, 1, -1, 0), Corner(s, 1, 1, 0), Corner(s, -1, 1, 0), new(s, 0, 0));
            kit.Quad(Corner(-1, s, -1, 1), Corner(1, s, -1, 1), Corner(1, s, 1, 1), Corner(-1, s, 1, 1), new(0, s, 0));
            kit.Quad(Corner(-1, -1, s, 2), Corner(1, -1, s, 2), Corner(1, 1, s, 2), Corner(-1, 1, s, 2), new(0, 0, s));
            for (int t = -1; t <= 1; t += 2)
            {
                kit.Quad(Corner(s, t, -1, 0), Corner(s, t, 1, 0), Corner(s, t, 1, 1), Corner(s, t, -1, 1), new(s, t, 0));
                kit.Quad(Corner(s, -1, t, 0), Corner(s, 1, t, 0), Corner(s, 1, t, 2), Corner(s, -1, t, 2), new(s, 0, t));
                kit.Quad(Corner(-1, s, t, 1), Corner(1, s, t, 1), Corner(1, s, t, 2), Corner(-1, s, t, 2), new(0, s, t));
                for (int u = -1; u <= 1; u += 2) kit.FlatTriangle(Corner(s, t, u, 0), Corner(s, t, u, 1), Corner(s, t, u, 2), new(s, t, u));
            }
        }
    }

    /// <summary>A soft box: the lower "square" the rounder (1 is an ellipsoid, 0.2 nearly a box).</summary>
    public static void Cushion(this MeshKit kit, Vector3 center, Vector3 size, float square = 0.4f, int sides = 28, int rings = 14)
    {
        int first = kit.VertexCount;
        var h = size / 2;
        static float Power(float v, float e) => Mathf.Sign(v) * Mathf.Pow(Math.Abs(v), e);
        for (int r = 0; r <= rings; r++)
            for (int s = 0; s <= sides; s++)
            {
                float a = s * Mathf.Tau / sides, b = Mathf.Pi * r / rings - Mathf.Pi / 2, n = 2 - square;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a), cb = Mathf.Max(Mathf.Cos(b), 0), sb = Mathf.Sin(b);
                var p = new Vector3(Power(cb, square) * Power(ca, square), Power(sb, square), Power(cb, square) * Power(sa, square));
                var normal = new Vector3(Power(cb, n) * Power(ca, n) / h.X, Power(sb, n) / h.Y, Power(cb, n) * Power(sa, n) / h.Z);
                kit.Vertex(center + p * h, normal, new(s / (float)sides, r / (float)rings));
            }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int k = first + r * (sides + 1) + s;
                if (r > 0) kit.Triangle(k, k + 1, k + sides + 1);
                if (r < rings - 1) kit.Triangle(k + 1, k + sides + 2, k + sides + 1);
            }
    }

    /// <summary>
    /// A moulding along a path that lies in a plane with the normal "off", with mitred corners. Profile: x to the left of
    /// the path (seen from the tip of "off"), y off the plane; it goes from low to high x.
    /// </summary>
    public static void Moulding(this MeshKit kit, IReadOnlyList<Vector3> path, bool closed, Vector3 off, IReadOnlyList<Vector2> profile)
    {
        int count = path.Count;
        Vector3 Side(int i) => off.Cross(path[(i + 1) % count] - path[i]).Normalized();
        Vector3 Mitre(int i)
        {
            if (!closed && i == 0) return Side(0);
            if (!closed && i == count - 1) return Side(count - 2);
            Vector3 a = Side((i + count - 1) % count), b = Side(i);
            return (a + b) / (1 + a.Dot(b));
        }
        for (int i = 0; i < (closed ? count : count - 1); i++)
        {
            int j = (i + 1) % count;
            Vector3 from = Mitre(i), to = Mitre(j), side = Side(i);
            for (int k = 1; k < profile.Count; k++)
            {
                Vector2 a = profile[k - 1], b = profile[k], d = b - a;
                kit.Quad(path[i] + from * a.X + off * a.Y, path[j] + to * a.X + off * a.Y, path[j] + to * b.X + off * b.Y, path[i] + from * b.X + off * b.Y, off * d.X - side * d.Y);
            }
        }
    }

    /// <summary>A mitred frame around a rectangle in a plane facing +Z. The profile's x goes from the rectangle outwards.</summary>
    public static void Frame(this MeshKit kit, float left, float bottom, float right, float top, float z, IReadOnlyList<Vector2> profile)
        => kit.Moulding(new Vector3[] { new(left, bottom, z), new(left, top, z), new(right, top, z), new(right, bottom, z) }, true, Vector3.Back, profile);

    /// <summary>A flat face towards +Z with holes in it (left, bottom, right, top); the holes must not overlap in x.</summary>
    public static void WallFace(this MeshKit kit, float left, float right, float bottom, float top, float z, List<Rect2> holes)
    {
        float x = left;
        holes.Sort((a, b) => a.Position.X.CompareTo(b.Position.X));
        foreach (var hole in holes)
        {
            Face(x, hole.Position.X, bottom, top);
            Face(hole.Position.X, hole.End.X, bottom, hole.Position.Y);
            Face(hole.Position.X, hole.End.X, hole.End.Y, top);
            x = hole.End.X;
        }
        Face(x, right, bottom, top);

        void Face(float x0, float x1, float y0, float y1)
        {
            if (x1 - x0 < 1e-4f || y1 - y0 < 1e-4f) return;
            kit.Quad(new(x0, y0, z), new(x1, y0, z), new(x1, y1, z), new(x0, y1, z), Vector3.Back);
        }
    }

    /// <summary>A bundle of needles around a path, like a fir garland or a wreath.</summary>
    public static void Needles(this MeshKit kit, Func<float, Vector3> path, int count, float radius, float length, Color dark, Color light, Rng rng)
    {
        for (int i = 0; i < count; i++)
        {
            float t = rng.Value;
            Vector3 p = path(t), along = (path(t + 0.01f) - path(t - 0.01f)).Normalized(), out0 = rng.Direction();
            out0 = (out0 - along * out0.Dot(along)).Normalized();
            Vector3 way = (out0 + along * rng.Around(0.9f)).Normalized(), wide = way.Cross(along).Normalized() * length * 0.11f;
            var root = p + out0 * radius * rng.Value;
            kit.Use(Stuff.Greenery, dark.Lerp(light, rng.Value * rng.Value));
            kit.Triangle(kit.Vertex(root - wide, out0, new(0, 0)), kit.Vertex(root + wide, out0, new(1, 0)), kit.Vertex(root + way * length, out0, new(0, 1)));
        }
    }

    /// <summary>A bow of ribbon in the XY plane, "size" wide.</summary>
    public static void Bow(this MeshKit kit, float size)
    {
        var before = kit.Transform;
        foreach (int side in new[] { -1, 1 })
        {
            // a loop, flattened out of a tube, and a tail
            var loop = new List<Vector3>();
            for (int i = 0; i <= 10; i++)
            {
                float a = Mathf.Tau * i / 10;
                loop.Add(new Vector3(side * size * 0.25f * (1 - Mathf.Cos(a)), size * 0.16f * Mathf.Sin(a) + size * 0.05f * (1 - Mathf.Cos(a)), 0));
            }
            kit.Transform = before * new Transform3D(Basis.Identity.Scaled(new Vector3(1, 1, 3.2f)), Vector3.Zero);
            kit.Tube(loop, new[] { size * 0.022f }, 6);
            kit.Tube(new Vector3[] { new(0, 0, 0), new(side * size * 0.12f, -size * 0.2f, 0), new(side * size * 0.17f, -size * 0.48f, 0) },
                new[] { size * 0.02f, size * 0.026f, size * 0.03f }, 6);
        }
        kit.Transform = before;
        kit.Ellipsoid(Vector3.Zero, new Vector3(0.07f, 0.07f, 0.08f) * size, 10, 6);
    }
}
