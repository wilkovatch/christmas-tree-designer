using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The model of a type of bulb, for a size of 1: it stands on the wire at the origin, along +Y, its front towards +Z. The
/// luminous part, the socket and the wax of a candle each have their own material.
/// </summary>
public sealed class BulbShape
{
    public MeshKit Glass { get; } = new();
    public MeshKit Socket { get; } = new();
    public MeshKit Wax { get; } = new();
    /// <summary>Height of the middle of the luminous part, and half its width.</summary>
    public float Center { get; private init; }
    public float Extent { get; private init; }
    /// <summary>How soft the glass is: 0 clear, 1 frosted.</summary>
    public float Frost { get; private init; }
    /// <summary>Flat bulbs show their front, the others point their tip away from the tree.</summary>
    public bool IsFlat { get; private init; }

    public static BulbShape Of(BulbType type)
    {
        BulbShape shape;
        switch (type)
        {
            case BulbType.Globe:
                shape = new() { Center = 0.78f, Extent = 0.5f, Frost = 1 };
                shape.Glass.Sphere(new(0, 0.78f, 0), 0.5f, 20, 12);
                shape.MakeSocket(0.19f, 0.36f);
                break;
            case BulbType.Cone:
                shape = new() { Center = 0.72f, Extent = 0.36f, Frost = 0.35f };
                shape.Glass.Lathe(Curve(0.28f, 1.42f, t => 0.37f * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Pow(t * 0.985f + 0.015f, 0.52f)), 0.8f) + 0.012f * (1 - t), 14), 18);
                shape.MakeSocket(0.2f, 0.36f);
                break;
            case BulbType.Candle:
                shape = new() { Center = 1.36f, Extent = 0.1f };
                shape.Glass.Lathe(Curve(1.17f, 1.62f, t => 0.088f * Mathf.Pow(Mathf.Sin(Mathf.Pi * Mathf.Pow(t, 0.62f)), 0.85f), 12), 12);
                shape.Wax.Lathe(new Vector2[] { new(0.105f, 0.1f), new(0.1f, 1.08f), new(0.088f, 1.12f), new(0.06f, 1.105f), new(0, 1.095f) }, 14);
                // drops of wax that ran down the side
                foreach ((float angle, float length) in new[] { (0.4f, 0.24f), (2.3f, 0.13f), (4.1f, 0.33f), (5.2f, 0.1f) })
                    shape.Wax.Tube(Drop(angle, 1.11f, 1.11f - length), new[] { 0.014f, 0.017f, 0.024f }, 6);
                shape.Socket.Tube(new Vector3[] { new(0, 1.09f, 0), new(0.004f, 1.2f, 0) }, new[] { 0.008f }, 5);
                shape.Socket.Lathe(new Vector2[] { new(0, 0.05f), new(0.2f, 0.06f), new(0.25f, 0.12f), new(0.24f, 0.13f), new(0.19f, 0.085f), new(0.125f, 0.09f), new(0.125f, 0.22f), new(0.105f, 0.22f) }, 18);
                shape.Socket.Box(new(0, -0.02f, 0.05f), new(0.07f, 0.16f, 0.02f));
                shape.Socket.Box(new(0, -0.02f, -0.05f), new(0.07f, 0.16f, 0.02f));
                break;
            case BulbType.Star:
                shape = new() { Center = 0.6f, Extent = 0.4f, Frost = 0.6f, IsFlat = true };
                shape.MakeStar(0.6f);
                shape.MakeSocket(0.09f, 0.22f);
                break;
            case BulbType.Snowflake:
                shape = new() { Center = 0.62f, Extent = 0.4f, Frost = 0.6f, IsFlat = true };
                shape.MakeSnowflake(0.62f);
                shape.MakeSocket(0.07f, 0.16f);
                break;
            default:
                shape = new() { Center = 0.95f, Extent = 0.24f };
                shape.Glass.Lathe(new Vector2[] { new(0.17f, 0.42f), new(0.2f, 0.5f), new(0.2f, 0.95f), new(0.185f, 1.1f), new(0.14f, 1.22f), new(0.07f, 1.36f), new(0.02f, 1.46f), new(0, 1.47f) }, 10);
                shape.MakeSocket(0.23f, 0.55f);
                break;
        }
        return shape;
    }

    // a ribbed holder with a collar, from just under the wire up to a height
    private void MakeSocket(float radius, float height)
    {
        Socket.Lathe(new Vector2[] { new(0, -0.3f * radius), new(0.75f * radius, -0.25f * radius), new(0.82f * radius, 0.3f * height), new(radius, 0.36f * height), new(radius, 0.9f * height), new(0.9f * radius, height), new(0, height) }, 10);
    }

    // the glass surfaces of flat shapes carry in their colour how near the glowing middle they are (red), with green = 1
    private void MakeStar(float center)
    {
        const float outer = 0.52f, inner = 0.23f, depth = 0.13f;
        var points = new Vector3[10];
        for (int i = 0; i < 10; i++)
        {
            float a = Mathf.Pi / 2 + i * Mathf.Pi / 5, r = i % 2 == 0 ? outer : inner;
            points[i] = new(r * Mathf.Cos(a), center + r * Mathf.Sin(a), 0);
        }
        foreach (int side in new[] { 1, -1 })
            for (int i = 0; i < 10; i++)
            {
                Vector3 a = points[i], b = points[(i + 1) % 10], middle = new(0, center, side * depth);
                var normal = (b - a).Cross(middle - a).Normalized();
                if (normal.Z * side < 0) normal = -normal;
                Glass.Tint = new(0.12f, 1, 0); int p = Glass.Vertex(a, normal, Vector2.Zero); Glass.Vertex(b, normal, Vector2.Zero);
                Glass.Tint = new(1, 1, 0); Glass.Vertex(middle, normal, Vector2.Zero);
                Glass.Triangle(p, p + 1, p + 2);
            }
    }

    private void MakeSnowflake(float center)
    {
        const float outer = 0.54f;
        for (int arm = 0; arm < 6; arm++)
        {
            Glass.Transform = new Transform3D(new Basis(Vector3.Back, arm * Mathf.Pi / 3), Vector3.Up * center);
            Bar(new(0, 0.04f), new(0, outer), 0.042f, 1, 0.35f);
            foreach (int side in new[] { 1, -1 })
            {
                Bar(new(0, 0.2f), new(side * 0.105f, 0.30f), 0.032f, 0.75f, 0.25f);
                Bar(new(0, 0.35f), new(side * 0.12f, 0.465f), 0.032f, 0.55f, 0.2f);
                Bar(new(0, 0.085f), new(side * 0.0736f, 0.1275f), 0.026f, 1, 0.8f);
            }
        }
        Glass.Transform = Transform3D.Identity;

        // a stick with a diamond section
        void Bar(Vector2 from, Vector2 to, float half, float heatFrom, float heatTo)
        {
            var along = (to - from).Normalized(); var across = new Vector2(-along.Y, along.X) * half;
            Vector2 tip = to + along * half * 1.4f;
            foreach (int side in new[] { 1, -1 })
                foreach (int edge in new[] { 1, -1 })
                {
                    Vector3 ridge0 = new(from.X, from.Y, side * half), ridge1 = new(to.X, to.Y, side * half);
                    Vector3 rim0 = new(from.X + across.X * edge, from.Y + across.Y * edge, 0), rim1 = new(to.X + across.X * edge, to.Y + across.Y * edge, 0), end = new(tip.X, tip.Y, 0);
                    var normal = new Vector3(across.X * edge, across.Y * edge, side * half).Normalized();
                    Glass.Tint = new(heatFrom, 1, 0); int p = Glass.Vertex(ridge0, normal, Vector2.Zero);
                    Glass.Tint = new(heatFrom * 0.5f, 1, 0); Glass.Vertex(rim0, normal, Vector2.Zero);
                    Glass.Tint = new(heatTo * 0.5f, 1, 0); Glass.Vertex(rim1, normal, Vector2.Zero);
                    Glass.Tint = new(heatTo, 1, 0); Glass.Vertex(ridge1, normal, Vector2.Zero);
                    Glass.Tint = new(0, 1, 0); Glass.Vertex(end, normal, Vector2.Zero);
                    Glass.Triangle(p, p + 1, p + 2); Glass.Triangle(p, p + 2, p + 3); Glass.Triangle(p + 3, p + 2, p + 4);
                }
        }
    }

    private static Vector2[] Curve(float low, float high, Func<float, float> radius, int steps)
    {
        var profile = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float t = 0.5f - 0.5f * Mathf.Cos(Mathf.Pi * i / steps);
            profile[i] = new(i == steps ? 0 : Math.Max(radius(t), 0), Mathf.Lerp(low, high, t));
        }
        return profile;
    }

    private static List<Vector3> Drop(float angle, float from, float to) => new()
    {
        TreeShape.Direction(angle) * 0.092f + Vector3.Up * from, TreeShape.Direction(angle) * 0.103f + Vector3.Up * (from * 0.4f + to * 0.6f), TreeShape.Direction(angle) * 0.105f + Vector3.Up * to,
    };
}
