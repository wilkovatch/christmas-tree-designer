using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The models of the toppers, 1 high above the origin, which is the tip of the tree; below it they reach down over the
/// leader. Their front looks along +Z, but they are finished all around.
/// </summary>
public static class TopperModel
{
    public static ArrayMesh Build(TopperType type)
    {
        var kit = new MeshKit();
        switch (type)
        {
            case TopperType.MoravianStar: MoravianStar(kit); break;
            case TopperType.Snowflake: Snowflake(kit); break;
            case TopperType.Angel: Angel(kit); break;
            case TopperType.Bow: Bow(kit); break;
            case TopperType.Spire: Spire(kit); break;
            default: Star(kit); break;
        }
        return kit.ToMesh();
    }

    /// <summary>Where the light of a glowing topper comes from.</summary>
    public static float Middle(TopperType type) => type switch { TopperType.Angel => 0.22f, TopperType.Bow or TopperType.Spire => 0.25f, _ => 0.5f };

    /// <summary>The metal tube that holds a topper on the leader.</summary>
    private static void Sleeve(MeshKit kit, float top)
    {
        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Lathe(new Vector2[] { new(0.062f, -0.26f), new(0.066f, -0.25f), new(0.05f, -0.18f), new(0.034f, -0.02f), new(0.026f, top) }, 20);
        kit.Ring(new(0, -0.255f, 0), Vector3.Up, 0.063f, 0.007f, 20, 6);
        kit.Ring(new(0, 0, 0), Vector3.Up, 0.034f, 0.008f, 18, 6);
    }

    private static void Star(MeshKit kit)
    {
        var center = new Vector3(0, 0.51f, 0);
        kit.Paint(Part.Plain);
        kit.FacetedStar(center, 0.49f, 0.20f, 0.115f, rim: 0.014f);
        // fine rays between the points, and a smaller star on each face
        kit.Paint(Part.Second);
        for (int i = 0; i < 5; i++)
        {
            float a = Mathf.Pi / 2 + Mathf.Pi / 5 + i * Mathf.Tau / 5;
            var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            for (int k = -1; k <= 1; k++)
            {
                if (i == 2 && k == 0) continue;
                kit.Crystal(center + way * 0.12f, center + way.Rotated(Vector3.Back, k * 0.17f) * (k == 0 ? 0.385f : 0.325f), 0.017f, 0.022f, 0.10f);
            }
        }
        for (int side = -1; side <= 1; side += 2) kit.FacetedStar(center + Vector3.Back * side * 0.062f, 0.235f, 0.095f, 0.078f, rim: 0.004f);
        Sleeve(kit, 0.34f);
    }

    private static void MoravianStar(MeshKit kit)
    {
        // a pyramid on each of the 26 faces of a rhombicuboctahedron, seamed with brass
        const float s = 0.063f, far = s * 2.41421f;
        var center = new Vector3(0, 0.5f, 0);
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
        {
            var way = new Vector3I(x, y, z);
            int kind = Math.Abs(x) + Math.Abs(y) + Math.Abs(z);
            if (kind == 0 || way == Vector3I.Down) continue;
            var corners = new List<Vector3>();
            for (int axis = 0; axis < 3; axis++)
            {
                if (way[axis] == 0) continue;
                // one coordinate far out, the others near, on the side of the face where it has one
                for (int i = 0; i < 4; i++)
                {
                    var corner = Vector3.Zero; bool belongs = true;
                    for (int other = 0, bit = 0; other < 3; other++)
                    {
                        if (other == axis) { corner[other] = way[axis] * far; continue; }
                        int sign = (i >> bit++ & 1) * 2 - 1;
                        corner[other] = sign * s;
                        if (way[other] != 0 && sign != way[other]) belongs = false;
                    }
                    if (belongs) corners.Add(corner);
                }
            }
            var out1 = ((Vector3)way).Normalized();
            var tip = center + out1 * (kind == 1 ? 0.5f : kind == 2 ? 0.44f : 0.37f);
            var u = out1.Cross(Mathf.Abs(out1.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(); var v = out1.Cross(u);
            corners = corners.OrderBy(c => Mathf.Atan2(c.Dot(v), c.Dot(u))).ToList();
            for (int i = 0; i < corners.Count; i++)
            {
                Vector3 a = center + corners[i], b = center + corners[(i + 1) % corners.Count];
                var normal = (b - a).Cross(tip - a).Normalized();
                if (normal.Dot((a + b) / 2 - center - out1 * out1.Dot((a + b) / 2 - center)) < 0) normal = -normal;
                var part = kind == 2 ? Part.Second : Part.Plain;
                kit.Paint(part, 0.97f, 1.25f); int first = kit.Vertex(a, normal, new(0, 0)); kit.Vertex(b, normal, new(1, 0));
                kit.Paint(part, 1, 0.45f); kit.Vertex(tip, normal, new(0.5f, 1));
                kit.Triangle(first, first + 1, first + 2);
                kit.Paint(Part.Metal, ModelPieces.Brass);
                kit.Tube(new[] { a, tip }, new[] { 0.0046f, 0.0026f }, 5);
                kit.Tube(new[] { a, b }, new[] { 0.0046f }, 5);
            }
        }
        Sleeve(kit, 0.36f);
    }

    private static void Snowflake(MeshKit kit)
    {
        var center = new Vector3(0, 0.5f, 0);
        kit.Paint(Part.Plain);
        kit.Snowflake(center, 1, 0.062f);
        kit.Paint(Part.Second);
        var straight = kit.Transform;
        for (int i = 0; i < 6; i++)
        {
            kit.Transform = straight * new Transform3D(new Basis(Vector3.Back, (i + 0.5f) * Mathf.Pi / 3), center);
            kit.Crystal(Vector3.Up * 0.05f, Vector3.Up * 0.30f, 0.05f, 0.055f, 0.13f);
            kit.Crystal(Vector3.Up * 0.315f, Vector3.Up * 0.385f, 0.03f, 0.04f, 0.035f);
        }
        kit.Transform = straight;
        kit.FacetedStar(center, 0.115f, 0.062f, 0.066f, 6, 0.012f);
        Sleeve(kit, 0.2f);
    }

    private static void Angel(MeshKit kit)
    {
        // the gown falls in folds over the tip of the tree
        kit.Paint(Part.Plain, 1, 0.8f);
        kit.Surface(Gown, 90, 26);
        kit.Paint(Part.Plain, 0.35f);
        kit.Surface((u, v) => Gown(u, v) - TreeShape.Direction(u * Mathf.Tau) * 0.008f, 60, 14, inside: true);
        kit.Paint(Part.Second);
        var hem = new Vector3[90]; var hem2 = new Vector3[90];
        for (int i = 0; i < 90; i++) { hem[i] = Gown(i / 90f, 0.004f); hem2[i] = Gown(i / 90f, 0.085f); }
        kit.Tube(hem, new[] { 0.0105f }, 8, closed: true); kit.Tube(hem2, new[] { 0.0045f }, 6, closed: true);
        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Ring(new(0, 0.475f, 0), Vector3.Up, 0.0885f, 0.0085f, 36, 8);

        // wide sleeves to the folded hands
        for (int side = -1; side <= 1; side += 2)
        {
            kit.Paint(Part.Plain);
            kit.Tube(Curve(new(side * 0.055f, 0.622f, 0), new(side * 0.155f, 0.535f, 0.045f), new(side * 0.035f, 0.515f, 0.155f), 12), Radii(0.036f, 0.052f, 12), 16);
            kit.Paint(Part.Second);
            kit.Ring(new(side * 0.037f, 0.5152f, 0.1535f), new Vector3(-side * 0.72f, -0.1f, 0.65f).Normalized(), 0.050f, 0.006f, 20, 6);
            kit.Paint(Part.Own, new Color("eab896"));
            kit.Ellipsoid(new(side * 0.011f, 0.533f, 0.183f), new(0.0135f, 0.036f, 0.019f), 12, 8);
        }

        // neck, head, hair
        kit.Tube(new[] { new Vector3(0, 0.62f, 0), new Vector3(0, 0.70f, 0) }, new[] { 0.027f }, 12);
        var head = new Vector3(0, 0.758f, 0.004f);
        kit.Ellipsoid(head, new(0.068f, 0.076f, 0.068f), 28, 18);
        kit.Ellipsoid(head + new Vector3(0, -0.012f, 0.068f), new(0.008f, 0.009f, 0.009f), 8, 6);
        kit.Paint(Part.Own, new Color("5a3b2b"));
        for (int side = -1; side <= 1; side += 2)
        {
            var eye = new Vector3[7];
            for (int i = 0; i < 7; i++) { float a = Mathf.Lerp(-1.1f, 1.1f, i / 6f); eye[i] = OnHead(side * 0.027f + Mathf.Sin(a) * 0.012f, 0.004f - Mathf.Cos(a) * 0.007f); }
            kit.Tube(eye, new[] { 0.0022f }, 5);
        }
        kit.Paint(Part.Own, new Color("c4605a"));
        var mouth = new Vector3[7];
        for (int i = 0; i < 7; i++) { float a = Mathf.Lerp(-1, 1, i / 6f); mouth[i] = OnHead(Mathf.Sin(a) * 0.014f, -0.031f - Mathf.Cos(a) * 0.007f); }
        kit.Tube(mouth, new[] { 0.0026f }, 5);
        kit.Paint(Part.Own, new Color("a8682f"));
        kit.Ellipsoid(head + new Vector3(0, 0.017f, -0.017f), new(0.077f, 0.074f, 0.071f), 28, 16);
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 4; i++)
                kit.Ellipsoid(head + new Vector3(side * (0.067f + 0.003f * i), 0.012f - i * 0.032f, -0.012f - i * 0.004f), new(0.0225f - 0.002f * i, 0.0235f, 0.0265f), 12, 8);
        kit.Ellipsoid(head + new Vector3(0, -0.05f, -0.045f), new(0.066f, 0.075f, 0.036f), 18, 12);

        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Ring(head + new Vector3(0, 0.115f, -0.012f), new Vector3(0, 1, 0.22f).Normalized(), 0.072f, 0.0075f, 40, 8);
        kit.Tube(new[] { head + new Vector3(0, 0.06f, -0.07f), head + new Vector3(0, 0.129f, -0.082f) }, new[] { 0.0035f }, 6);

        // wings: two rows of feathers fanned out behind the shoulders
        for (int side = -1; side <= 1; side += 2)
            for (int row = 0; row < 3; row++)
            {
                int count = 9 - row;
                for (int i = 0; i < count; i++)
                {
                    float t = i / (count - 1f), angle = Mathf.Lerp(1.22f, -0.82f, t), length = Mathf.Lerp(0.43f, 0.20f, Mathf.Pow(t, 0.85f)) * (1 - 0.27f * row);
                    var way = new Vector3(side * Mathf.Cos(angle), Mathf.Sin(angle), -0.20f).Normalized();
                    var root = new Vector3(side * (0.035f + 0.035f * (1 - t)), 0.60f - 0.03f * t, -0.075f + 0.011f * row);
                    kit.Paint(Part.Second, 1 - 0.05f * (2 - row), 0.55f);
                    var across = way.Cross(Vector3.Back).Normalized();
                    var straight = kit.Transform;
                    kit.Transform = straight * new Transform3D(new Basis(across, way, across.Cross(way)), root + way * length * 0.52f + Vector3.Back * 0.0025f * i);
                    kit.Ellipsoid(Vector3.Zero, new(0.030f + 0.012f * (1 - t), length / 2, 0.0095f), 12, 12);
                    kit.Transform = straight;
                }
            }

        Vector3 OnHead(float x, float y) => head + new Vector3(x, y, 0.0685f * Mathf.Sqrt(Math.Max(1 - Mathf.Pow(x / 0.068f, 2) - Mathf.Pow(y / 0.076f, 2), 0)));

        static Vector3 Gown(float u, float v)
        {
            float a = u * Mathf.Tau, low = 1 - v, r = v < 0.62f ? Mathf.Lerp(0.255f, 0.083f, Mathf.Pow(v / 0.62f, 0.72f)) : Mathf.Lerp(0.083f, 0.094f, Mathf.SmoothStep(0.62f, 0.86f, v));
            if (v > 0.86f) r = 0.094f * Mathf.Sqrt(Math.Max(1 - Mathf.Pow((v - 0.86f) / 0.14f, 2) * 0.93f, 0));
            float fold = Mathf.Cos(a * 11 + Mathf.Sin(a * 3) * 0.7f) * 0.085f * Mathf.Pow(Mathf.Clamp(low, 0, 1), 1.5f);
            return new Vector3(Mathf.Cos(a) * r * (1 + fold), -0.035f + 0.715f * v, Mathf.Sin(a) * r * (1 + fold));
        }
    }

    private static Vector3[] Curve(Vector3 a, Vector3 b, Vector3 c, int count)
    {
        var points = new Vector3[count];
        for (int i = 0; i < count; i++) { float t = i / (count - 1f); points[i] = a * (1 - t) * (1 - t) + b * 2 * t * (1 - t) + c * t * t; }
        return points;
    }

    private static float[] Radii(float from, float to, int count) => Enumerable.Range(0, count).Select(i => Mathf.Lerp(from, to, i / (count - 1f))).ToArray();

    private const float KnotHeight = 0.12f;

    private static void Bow(MeshKit kit)
    {
        var straight = kit.Transform;
        // two large loops to the sides, four smaller ones between them, and a second pair above
        foreach (var (yaw, lift, length, width) in new[] { (0f, 0.42f, 0.60f, 0.36f), (Mathf.Pi, 0.42f, 0.60f, 0.36f), (0.35f, 1.02f, 0.46f, 0.30f), (Mathf.Pi + 0.35f, 1.02f, 0.46f, 0.30f),
            (0.95f, 0.18f, 0.42f, 0.26f), (Mathf.Pi - 0.95f, 0.18f, 0.42f, 0.26f), (Mathf.Pi + 0.95f, 0.18f, 0.42f, 0.26f), (-0.95f, 0.18f, 0.42f, 0.26f) })
        {
            kit.Paint(length > 0.4f && lift > 0.9f ? Part.Second : Part.Plain);
            kit.Transform = straight * new Transform3D(new Basis(Vector3.Up, yaw) * new Basis(Vector3.Back, lift), Vector3.Up * KnotHeight);
            kit.BowLoop(Vector3.Zero, length, width, 0.13f, 0, 2);
        }
        kit.Transform = straight;
        kit.Paint(Part.Plain);
        OrnamentModel.Knot(kit, Vector3.Up * KnotHeight, 0.092f, 0.098f, 0.12f);
        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Lathe(new Vector2[] { new(0.055f, -0.2f), new(0.03f, 0.08f) }, 16);
    }

    /// <summary>The long tails of the bow, falling over this tree. In metres, not to be scaled.</summary>
    public static ArrayMesh BowTails(TreeShape shape, float size)
    {
        var kit = new MeshKit();
        float tallest = shape.Top - shape.Bottom, start = size * KnotHeight;
        float[] angles = { Mathf.Pi / 2 - 0.42f, Mathf.Pi / 2 + 0.36f, -Mathf.Pi / 2 - 0.4f, -Mathf.Pi / 2 + 0.45f, 0.1f, Mathf.Pi - 0.15f }, lengths = { 2.5f, 2.0f, 2.3f, 1.9f, 1.4f, 1.6f };
        for (int tail = 0; tail < angles.Length; tail++)
        {
            float length = Math.Min(lengths[tail] * size, tallest * (0.72f - 0.05f * tail)), width = 0.17f * size, angle = angles[tail], phase = tail * 1.7f;
            // down along the surface: a point for every step of the same length
            const int steps = 60;
            var path = new Vector3[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps, y = shape.Height - 0.94f * length * t, wander = angle + 0.10f * Mathf.Sin(t * 4 + phase);
                float r = shape.Radius(shape.HeightOf(y), wander) + 0.10f * size * Mathf.SmoothStep(0, 0.12f, t) + 0.035f * size * Mathf.Sin(t * length / size * 6.5f + phase) * Mathf.SmoothStep(0.05f, 0.3f, t);
                path[i] = TreeShape.Direction(wander) * r + Vector3.Up * y;
                path[i] = (Vector3.Up * (shape.Height + start) + TreeShape.Direction(angle) * 0.04f * size).Lerp(path[i], Mathf.SmoothStep(0, 0.13f, t));
            }
            for (int pass = 0; pass < 6; pass++) for (int i = 1; i < steps; i++) path[i] = (path[i - 1] + path[i] * 2 + path[i + 1]) / 4;
            var side = TreeShape.Direction(angle + Mathf.Pi / 2);
            kit.Paint(tail % 2 == 0 ? Part.Plain : Part.Second);
            kit.Ribbon((u, v) =>
            {
                float across = u * 2 - 1, notch = 0.55f * width / length * (1 - Mathf.Abs(across)) * Mathf.SmoothStep(0.7f, 1, v), at = Mathf.Clamp(v - notch, 0, 1) * steps;
                int i = Math.Min((int)at, steps - 1);
                float w = width / 2 * Mathf.Lerp(0.4f, 1, Mathf.SmoothStep(0, 0.15f, v));
                return path[i].Lerp(path[i + 1], at - i) + (side + TreeShape.Direction(angle) * 0.25f * Mathf.Sin(v * 9 + phase)) * across * w;
            }, 6, 70, 0.0015f);
        }
        return kit.ToMesh();
    }

    private static void Spire(MeshKit kit)
    {
        kit.Paint(Part.Metal, ModelPieces.Gold);
        kit.Lathe(new Vector2[] { new(0.068f, -0.17f), new(0.073f, -0.16f), new(0.058f, -0.10f), new(0.046f, -0.02f), new(0.05f, 0.03f), new(0.062f, 0.045f), new(0.05f, 0.06f), new(0, 0.06f) }, 28);
        Bulge(Part.Plain, 0.18f, 0.145f, 0.135f);
        Collar(0.318f, 0.05f);
        Bulge(Part.Second, 0.392f, 0.095f, 0.072f);
        Collar(0.466f, 0.036f);
        Bulge(Part.Plain, 0.52f, 0.062f, 0.05f);
        // the long point, swelling a little above its foot
        kit.Paint(Part.Plain);
        var point = ModelPieces.Smooth(new Vector2[] { new(0.018f, 0.555f), new(0.030f, 0.60f), new(0.036f, 0.645f), new(0.028f, 0.71f), new(0.017f, 0.80f), new(0.008f, 0.91f), new(0.0015f, 0.997f), new(0, 1) }, 6);
        kit.Lathe(point, 28);
        kit.Paint(Part.Second);
        kit.Ring(new(0, 0.585f, 0), Vector3.Up, 0.030f, 0.010f, 28, 8);

        void Bulge(Part part, float y, float radius, float half)
        {
            kit.Paint(part);
            var profile = new List<Vector2>();
            for (int i = 0; i <= 24; i++) { float a = Mathf.Lerp(-Mathf.Pi / 2, Mathf.Pi / 2, i / 24f); profile.Add(new(radius * Mathf.Cos(a), y + half * Mathf.Sin(a))); }
            kit.Lathe(profile, 44);
        }
        void Collar(float y, float radius)
        {
            kit.Paint(Part.Metal, ModelPieces.Gold);
            kit.Ring(new(0, y, 0), Vector3.Up, radius * 0.8f, 0.011f, 28, 8);
        }
    }
}
