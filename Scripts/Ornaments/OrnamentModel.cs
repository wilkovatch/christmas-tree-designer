using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The model of a type of ornament. Its size is 1 (the diameter of a ball; about the largest side of the others); it hangs from the
/// origin, down along -Y, and its front looks along +Z.
/// </summary>
public sealed class OrnamentModel
{
    /// <summary>How the shader lays patterns on it: around a ball, flat from the front, on the sides of a box, around any turned shape.</summary>
    public enum Mappings { Ball, Flat, Box, Turned }

    public ArrayMesh Mesh { get; private init; }
    public Mappings Mapping { get; private init; }
    /// <summary>The middle of the body.</summary>
    public Vector3 Center { get; private init; }
    /// <summary>The height of its lowest point.</summary>
    public float Lowest => _lowest ??= Mesh.GetAabb().Position.Y;
    private float? _lowest;
    /// <summary>The room it takes, as a sphere around the middle.</summary>
    public float Radius { get; private init; }
    /// <summary>Half the height of the body: the scale of the patterns.</summary>
    public float Extent { get; private init; }
    /// <summary>It has a front that should look away from the tree.</summary>
    public bool HasFront => Mapping is Mappings.Flat;

    /// <summary>Detail 1 for close views, less for slow computers.</summary>
    public static OrnamentModel Build(OrnamentType type, float detail)
    {
        var kit = new MeshKit();
        int sides = Math.Max(Mathf.RoundToInt(40 * detail), 14);
        return type switch
        {
            OrnamentType.Teardrop => Teardrop(kit, sides),
            OrnamentType.Icicle => Icicle(kit, sides),
            OrnamentType.Star => Star(kit),
            OrnamentType.Heart => Heart(kit, sides),
            OrnamentType.Snowflake => Snowflake(kit),
            OrnamentType.Bell => Bell(kit, sides),
            OrnamentType.CandyCane => CandyCane(kit, sides),
            OrnamentType.Pinecone => Pinecone(kit),
            OrnamentType.Bow => Bow(kit),
            OrnamentType.Gift => Gift(kit),
            OrnamentType.Gingerbread => Gingerbread(kit),
            _ => Ball(kit, sides),
        };
    }

    private const float CapHeight = 0.155f;

    /// <summary>The metal cap of a glass ornament and the ring in it; the glass begins at -CapHeight.</summary>
    private static void Cap(MeshKit kit, float radius, float bottom = -CapHeight - 0.012f)
    {
        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Ring(new(0, -0.042f, 0), Vector3.Back, 0.036f, 0.0065f, 14, 5);
        float top = -0.082f;
        kit.Surface((u, v) =>
        {
            // over the top, down the side and out at the crimped lower edge
            float side = Mathf.Clamp((v - 0.35f) / 0.65f, 0, 1), r = radius * (v < 0.35f ? Mathf.Sin(v / 0.35f * Mathf.Pi / 2) * 0.93f : 0.93f + 0.10f * side * side);
            r *= 1 + 0.045f * Mathf.Cos(u * Mathf.Tau * 14) * side;
            float y = v < 0.35f ? top - 0.016f * (1 - Mathf.Cos(v / 0.35f * Mathf.Pi / 2)) : Mathf.Lerp(top - 0.016f, bottom, side);
            return TreeShape.Direction(u * Mathf.Tau) * r + Vector3.Up * y;
        }, 42, 9);
    }

    /// <summary>A little loop of wire, for ornaments without a cap.</summary>
    private static void Loop(MeshKit kit, float radius = 0.034f, float y = 0)
    {
        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Ring(new(0, y - radius - 0.006f, 0), Vector3.Back, radius, 0.006f, 14, 5);
    }

    private static OrnamentModel Ball(MeshKit kit, int sides)
    {
        var center = Vector3.Down * (CapHeight + 0.488f);
        kit.Paint(Part.Body);
        kit.Sphere(center, 0.5f, sides, sides * 5 / 8);
        Cap(kit, 0.108f);
        return new() { Mesh = kit.ToMesh(), Center = center, Radius = 0.5f, Extent = 0.5f, Mapping = Mappings.Ball };
    }

    private static OrnamentModel Teardrop(MeshKit kit, int sides)
    {
        const float half = 0.66f, wide = 0.565f;
        var profile = new List<Vector2>();
        for (int i = 0; i <= 26; i++)
        {
            float s = Mathf.Lerp(Mathf.Pi, 0.36f, i / 26f);
            profile.Add(new(wide * Mathf.Sin(s) * Mathf.Pow(Mathf.Sin(s / 2), 1.35f), -CapHeight - half * 0.94f + half * Mathf.Cos(s)));
        }
        kit.Paint(Part.Body);
        kit.Lathe(profile, sides);
        Cap(kit, 0.086f);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * (CapHeight + 0.72f), Radius = 0.55f, Extent = half, Mapping = Mappings.Turned };
    }

    private static OrnamentModel Icicle(MeshKit kit, int sides)
    {
        const float length = 1.75f;
        kit.Paint(Part.Body);
        kit.Surface((u, v) =>
        {
            float r = 0.112f * Mathf.Pow(1 - v, 0.80f) * Mathf.Lerp(0.55f, 1, Mathf.SmoothStep(0, 0.10f, v)), a = u * Mathf.Tau;
            r *= 1 + 0.21f * Mathf.Cos(4 * a - v * 42) * Mathf.SmoothStep(0, 0.08f, v);
            return TreeShape.Direction(a) * Math.Max(r, 0.0025f * (1 - v)) + Vector3.Down * (CapHeight - 0.03f + length * v);
        }, sides, 110);
        Cap(kit, 0.07f, -CapHeight + 0.01f);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * 0.85f, Radius = 0.45f, Extent = length / 2, Mapping = Mappings.Turned };
    }

    private static OrnamentModel Star(MeshKit kit)
    {
        var center = Vector3.Down * 0.62f;
        kit.Paint(Part.Body);
        kit.FacetedStar(center, 0.55f, 0.235f, 0.165f);
        Loop(kit);
        return new() { Mesh = kit.ToMesh(), Center = center, Radius = 0.46f, Extent = 0.5f, Mapping = Mappings.Flat };
    }

    private static OrnamentModel Heart(MeshKit kit, int sides)
    {
        const float top = 0.235f;
        var middle = new Vector3(0, -top - 0.12f, 0);
        kit.Paint(Part.Body);
        for (int side = -1; side <= 1; side += 2)
            kit.Surface((u, v) =>
            {
                // from the middle of the front over the rim to the middle of the back
                float t = u * Mathf.Pi * side, polar = v * Mathf.Pi, s = Mathf.Pow(Math.Max(Mathf.Sin(polar), 0), 0.86f), x = Mathf.Sin(t);
                float y = 13 * Mathf.Cos(t) - 5 * Mathf.Cos(2 * t) - 2 * Mathf.Cos(3 * t) - Mathf.Cos(4 * t);
                var rim = new Vector3(0.5f * x * x * x, (y - 5) / 32 - top, 0);
                // round in the middle, so that no crease runs up to the notch
                var round = middle + new Vector3(Mathf.Sin(t) * 0.42f, Mathf.Cos(t) * 0.36f - 0.02f, 0);
                return middle.Lerp(round.Lerp(rim, s * s * s), s) + Vector3.Back * 0.235f * Mathf.Cos(polar);
            }, sides * 3 / 4, 24);
        Loop(kit);
        kit.Tube(new[] { Vector3.Down * 0.07f, Vector3.Down * (top + 0.05f) }, new[] { 0.007f }, 5);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * 0.45f, Radius = 0.46f, Extent = 0.47f, Mapping = Mappings.Flat };
    }

    private static OrnamentModel Snowflake(MeshKit kit)
    {
        var center = Vector3.Down * 0.65f;
        kit.Paint(Part.Body);
        kit.Snowflake(center, 1.16f);
        Loop(kit);
        return new() { Mesh = kit.ToMesh(), Center = center, Radius = 0.48f, Extent = 0.55f, Mapping = Mappings.Flat };
    }

    private static OrnamentModel Bell(MeshKit kit, int sides)
    {
        const float top = -0.115f;
        var outside = ModelPieces.Smooth(new Vector2[]
        {
            new(0.485f, -0.80f), new(0.445f, -0.755f), new(0.385f, -0.68f), new(0.33f, -0.56f), new(0.295f, -0.42f), new(0.262f, -0.29f), new(0.19f, -0.175f), new(0.09f, -0.125f), new(0, top),
        }, 5);
        kit.Paint(Part.Body);
        kit.Lathe(outside, sides);
        // the rolled lower edge and the hollow inside
        kit.Paint(Part.Plain);
        kit.Ring(new(0, -0.80f, 0), Vector3.Up, 0.475f, 0.019f, sides, 8);
        kit.Paint(Part.Plain, 0.35f);
        var hollow = new Vector2[outside.Length];
        for (int i = 0; i < hollow.Length; i++) { var p = outside[^(i + 1)]; hollow[i] = new(Math.Max(p.X - 0.025f, 0), p.Y - 0.02f); }
        kit.Lathe(hollow, sides);
        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Tube(new[] { new Vector3(0, -0.2f, 0), new Vector3(0, -0.8f, 0) }, new[] { 0.012f }, 6);
        kit.Sphere(new(0, -0.835f, 0), 0.098f, 18, 12);
        kit.Ring(new(0, -0.665f, 0), Vector3.Up, 0.382f, 0.011f, sides, 6);
        kit.Ring(new(0, -0.62f, 0), Vector3.Up, 0.360f, 0.007f, sides, 6);
        kit.Lathe(new Vector2[] { new(0.062f, -0.14f), new(0.055f, -0.105f), new(0.03f, -0.088f), new(0, -0.082f) }, 14);
        Loop(kit, 0.04f);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * 0.52f, Radius = 0.47f, Extent = 0.36f, Mapping = Mappings.Turned };
    }

    private static OrnamentModel CandyCane(MeshKit kit, int sides)
    {
        const float r = 0.066f, crook = 0.2f, height = 1.5f;
        var path = new List<Vector3>(); var radii = new List<float>();
        float x = crook, y = -0.06f - r - crook;
        End(new(-x, -height, 0), Vector3.Up, true);
        for (int i = 0; i <= 12; i++) Add(new(-x, Mathf.Lerp(-height + 0.06f, y, i / 12f), 0));
        for (int i = 1; i < 22; i++) { float a = Mathf.Pi * (1 - i / 22f); Add(new(Mathf.Cos(a) * crook, y + Mathf.Sin(a) * crook, 0)); }
        Add(new(x, y, 0)); Add(new(x, y - 0.07f, 0));
        End(new(x, y - 0.14f, 0), Vector3.Up, false);
        kit.Paint(Part.Candy);
        kit.Tube(path, radii, Math.Max(sides / 2, 10));
        Loop(kit, 0.03f);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * 0.72f, Radius = 0.5f, Extent = height / 2, Mapping = Mappings.Flat };

        void Add(Vector3 p) { path.Add(p); radii.Add(r); }
        void End(Vector3 tip, Vector3 inward, bool first)
        {
            for (int i = 0; i <= 5; i++)
            {
                float a = (first ? i : 5 - i) / 5f * Mathf.Pi / 2;
                path.Add(tip + inward * 0.045f * (1 - Mathf.Cos(a))); radii.Add(r * Mathf.Pow(Mathf.Sin(a), 0.7f));
            }
        }
    }

    private static OrnamentModel Pinecone(MeshKit kit)
    {
        const float length = 1.12f, top = -0.13f;
        kit.Paint(Part.Plain, 0.22f);
        kit.Ellipsoid(new(0, top - length * 0.49f, 0), new(0.20f, length * 0.46f, 0.20f), 12, 10);
        const int scales = 92;
        for (int i = 0; i < scales; i++)
        {
            float t = (i + 0.5f) / scales, along = 1 - Mathf.Pow(1 - t, 0.9f), angle = i * 2.39996f;
            // the outline of the cone: round shoulders at the stem, narrow at the hanging tip
            float girth = Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Pow(Mathf.Lerp(0.045f, 0.97f, along), 0.80f)), 0.72f), size = Mathf.Lerp(0.10f, 0.215f, girth) * 0.9f;
            float open = Mathf.Lerp(0.55f, 1.25f, 1 - along) - 0.15f;
            var outward = TreeShape.Direction(angle);
            var way = (outward * Mathf.Sin(open) + Vector3.Down * Mathf.Cos(open)).Normalized();
            var side = outward.Cross(Vector3.Up).Normalized();
            var over = side.Cross(way).Normalized();
            if (over.Dot(outward) < 0) over = -over;
            var root = new Vector3(0, top - length * (0.02f + 0.90f * along), 0) + outward * 0.27f * girth * 0.6f;
            Scale(root, way, side, over, size);
        }
        kit.Paint(Part.Own, new Color("5b4029"));
        kit.Tube(new[] { new Vector3(0, -0.06f, 0), new Vector3(0, top - 0.1f, 0) }, new[] { 0.03f, 0.045f }, 8);
        Loop(kit);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * 0.68f, Radius = 0.45f, Extent = length / 2, Mapping = Mappings.Turned };

        // a woody scale: a rounded shield, thick and light at its free end
        void Scale(Vector3 root, Vector3 way, Vector3 side, Vector3 over, float size)
        {
            float w = size * 0.62f, thick = size * 0.17f;
            Vector3 lift = over * size * 0.10f;
            Vector3[] rim = { root - side * w * 0.35f, root + way * size * 0.55f - side * w, root + way * size * 0.92f - side * w * 0.62f + lift, root + way * size * 1.06f + lift * 1.6f,
                root + way * size * 0.92f + side * w * 0.62f + lift, root + way * size * 0.55f + side * w, root + side * w * 0.35f };
            float[] tones = { 0.30f, 0.62f, 0.95f, 1, 0.95f, 0.62f, 0.30f };
            Vector3 hub = root + way * size * 0.66f + over * thick * 1.2f, below = root + way * size * 0.55f - over * thick * 0.9f;
            kit.Paint(Part.Body, 0.72f); int h = kit.Vertex(hub, over, default);
            kit.Paint(Part.Body, 0.3f); int b = kit.Vertex(below, -over, default);
            int first = kit.VertexCount;
            for (int i = 0; i < rim.Length; i++)
            {
                var out1 = (rim[i] - root - way * size * 0.55f).Normalized();
                kit.Paint(Part.Body, tones[i]); kit.Vertex(rim[i] + over * thick * 0.4f, over + out1 * 0.5f, default);
                kit.Vertex(rim[i] + over * thick * 0.4f, out1, default);
                kit.Paint(Part.Body, tones[i] * 0.6f); kit.Vertex(rim[i] - over * thick * 0.4f, out1 - over * 0.5f, default);
            }
            for (int i = 0; i + 1 < rim.Length; i++)
            {
                int a = first + i * 3, c = a + 3;
                kit.Triangle(h, a, c); kit.Triangle(a + 1, c + 1, a + 2); kit.Triangle(c + 1, c + 2, a + 2); kit.Triangle(b, a + 2, c + 2);
            }
        }
    }

    private static OrnamentModel Bow(MeshKit kit)
    {
        var knot = new Vector3(0, -0.17f, 0);
        kit.Paint(Part.Body);
        var straight = kit.Transform;
        foreach (int side in new[] { 1, -1 })
        {
            kit.Transform = straight * new Transform3D(new Basis(Vector3.Up, side < 0 ? Mathf.Pi : 0), Vector3.Zero);
            kit.BowLoop(new(0, knot.Y, 0), 0.52f, 0.36f, 0.14f, 0.05f);
        }
        kit.Transform = straight;
        foreach (int side in new[] { 1, -1 }) BowTail(kit, knot + Vector3.Back * 0.005f, side, 0.66f, 0.17f);
        Knot(kit, knot, 0.075f, 0.085f, 0.075f);
        Loop(kit, 0.034f, -0.005f);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * 0.36f, Radius = 0.45f, Extent = 0.45f, Mapping = Mappings.Flat };
    }

    /// <summary>The wrapped knot in the middle of a bow.</summary>
    public static void Knot(MeshKit kit, Vector3 center, float width, float height, float depth) => kit.Surface((u, v) =>
    {
        float a = u * Mathf.Tau, side = v * 2 - 1, r = Mathf.Sqrt(Math.Max(1 - side * side, 0));
        r *= 1 + 0.05f * Mathf.Cos(side * 11) * (1 - side * side);
        return center + new Vector3(side * width, Mathf.Sin(a) * height * r, Mathf.Cos(a) * depth * r);
    }, 24, 18);

    /// <summary>A short tail of a bow, falling to a side, its end cut like a swallow's tail.</summary>
    public static void BowTail(MeshKit kit, Vector3 knot, int side, float length, float width) => kit.Ribbon((u, v) =>
    {
        float across = u * 2 - 1, w = width / 2 * Mathf.Lerp(0.45f, 1, Mathf.SmoothStep(0, 0.35f, v)), end = v * (length - 0.45f * width * (1 - Mathf.Abs(across)) * Mathf.SmoothStep(0.5f, 1, v));
        var way = new Vector2(side * 0.42f, -0.91f);
        var p = way * end + new Vector2(-way.Y, way.X) * across * w * (side > 0 ? 1 : -1);
        return knot + new Vector3(p.X, p.Y, 0.035f * Mathf.Sin(v * 6.5f + side * 0.6f) * v + 0.012f * across * v);
    }, 6, 18);

    private static OrnamentModel Gift(MeshKit kit)
    {
        const float w = 0.40f, h = 0.37f, top = -0.20f;
        var center = new Vector3(0, top - h, 0);
        kit.Paint(Part.Body);
        RoundedBox(kit, center, new(w, h, w), 0.028f);
        kit.Paint(Part.Second);
        const float band = 0.066f, lift = 0.011f;
        RoundedBox(kit, center, new(w + lift, h + lift, band), 0.012f);
        RoundedBox(kit, center, new(band, h + lift, w + lift), 0.012f);
        var knot = new Vector3(0, top + 0.055f, 0);
        var straight = kit.Transform;
        for (int i = 0; i < 4; i++)
        {
            kit.Transform = straight * new Transform3D(new Basis(Vector3.Up, 0.55f + i * Mathf.Pi / 2) * new Basis(Vector3.Right, -0.5f) * new Basis(Vector3.Back, 0.35f), knot);
            kit.BowLoop(Vector3.Zero, 0.27f, 0.125f, 0.075f, 0);
        }
        kit.Transform = straight;
        kit.Ellipsoid(knot + Vector3.Up * 0.01f, new(0.05f, 0.045f, 0.05f), 14, 8);
        Loop(kit, 0.045f);
        return new() { Mesh = kit.ToMesh(), Center = center, Radius = 0.52f, Extent = 0.4f, Mapping = Mappings.Box };
    }

    /// <summary>A box with rounded edges; half is half its size.</summary>
    public static void RoundedBox(MeshKit kit, Vector3 center, Vector3 half, float round)
    {
        const int steps = 3;
        foreach (var n in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            var a = Mathf.Abs(n.Y) > 0.5f ? Vector3.Right : Vector3.Up; var b = n.Cross(a);
            float ha = Mathf.Abs(half.Dot(a.Abs())), hb = Mathf.Abs(half.Dot(b.Abs())), hn = Mathf.Abs(half.Dot(n.Abs()));
            var rows = new (float At, float Tilt)[steps * 2 + 2];
            int first = kit.VertexCount, count = rows.Length;
            for (int i = 0; i < count * count; i++)
            {
                // the face, and up to 45° of each rounded edge around it
                (float x, float tx) = Row(i % count, ha); (float y, float ty) = Row(i / count, hb);
                var normal = (n + a * Mathf.Tan(tx) + b * Mathf.Tan(ty)).Normalized();
                var core = n * (hn - round) + a * Mathf.Clamp(x, round - ha, ha - round) + b * Mathf.Clamp(y, round - hb, hb - round);
                kit.Vertex(center + core + normal * round, normal, new(x, y));
            }
            for (int i = 0; i < count - 1; i++)
                for (int j = 0; j < count - 1; j++) { int k = first + i * count + j; kit.Triangle(k, k + 1, k + count); kit.Triangle(k + 1, k + count + 1, k + count); }
        }

        static (float, float) Row(int i, float size) => i <= steps ? (-size, -(1 - i / (float)steps) * Mathf.Pi / 4) : (size, (i - steps - 1) / (float)steps * Mathf.Pi / 4);
    }

    private static OrnamentModel Gingerbread(MeshKit kit)
    {
        const float depth = 0.115f, y0 = -0.10f;
        var bars = new List<(Vector2, Vector2, float, float)>
        {
            (new(0, y0 - 0.21f), new(0, y0 - 0.215f), 0.205f, 0.205f), (new(0, y0 - 0.48f), new(0, y0 - 0.70f), 0.150f, 0.185f),
            (new(-0.08f, y0 - 0.49f), new(-0.375f, y0 - 0.565f), 0.088f, 0.092f), (new(0.08f, y0 - 0.49f), new(0.375f, y0 - 0.565f), 0.088f, 0.092f),
            (new(-0.09f, y0 - 0.72f), new(-0.175f, y0 - 1.0f), 0.105f, 0.108f), (new(0.09f, y0 - 0.72f), new(0.175f, y0 - 1.0f), 0.105f, 0.108f),
        };
        kit.Paint(Part.Body);
        kit.Slab(ModelPieces.Blob(bars, 0.045f, 0.028f), depth, 0.045f);
        foreach (int face in new[] { 1, -1 })
        {
            float z = face * depth / 2;
            kit.Paint(Part.Icing);
            for (int side = -1; side <= 1; side += 2)
            {
                Dot(new(side * 0.072f, y0 - 0.165f, z), 0.024f, face);
                Squiggle(new(side * 0.325f, y0 - 0.474f), new(side * 0.297f, y0 - 0.625f), z);
                Squiggle(new(side * 0.062f, y0 - 0.955f), new(side * 0.255f, y0 - 0.905f), z);
            }
            var smile = new Vector3[9];
            for (int i = 0; i < 9; i++) { float a = Mathf.Lerp(-1.05f, 1.05f, i / 8f); smile[i] = new(Mathf.Sin(a) * 0.105f, y0 - 0.185f - Mathf.Cos(a) * 0.105f, z); }
            kit.Tube(smile, new[] { 0.0135f }, 7);
            Color[] buttons = { new("c2202b"), new("2f8a4a"), new("c2202b") };
            for (int i = 0; i < 3; i++) { kit.Paint(Part.Metal, buttons[i]); Dot(new(0, y0 - 0.485f - i * 0.115f, z), 0.033f, face); }
        }
        Loop(kit);
        kit.Tube(new[] { new Vector3(0, -0.07f, 0), new Vector3(0, -0.13f, 0) }, new[] { 0.007f }, 5);
        return new() { Mesh = kit.ToMesh(), Center = Vector3.Down * 0.62f, Radius = 0.48f, Extent = 0.55f, Mapping = Mappings.Flat };

        void Dot(Vector3 at, float r, int face) => kit.Ellipsoid(at, new(r, r, r * 0.62f), 12, 8);
        void Squiggle(Vector2 from, Vector2 to, float z)
        {
            var path = new Vector3[17];
            var across = (to - from).Orthogonal().Normalized() * 0.022f;
            for (int i = 0; i < path.Length; i++) { var p = from.Lerp(to, i / 16f) + across * Mathf.Sin(i / 16f * Mathf.Pi * 5); path[i] = new(p.X, p.Y, z); }
            kit.Tube(path, new[] { 0.0125f }, 6);
        }
    }
}
