using System;
using Godot;

namespace ChristmasTree;

/// <summary>Meshes of a tree of folded paper: pleated cones, and the snow lying on them.</summary>
public static class PaperTree
{
    private const int Rows = 5;
    private const float Thickness = 0.0018f;

    /// <summary>One tier's folds: for each fold line its angle, and how far it is out (0..1).</summary>
    private readonly struct Folds
    {
        public readonly float[] Angles, Out;
        /// <summary>Metres between the ridges and the valleys, at the rim.</summary>
        public readonly float Depth;

        public Folds(TreeShape shape, int tier)
        {
            var options = shape.Options;
            var rng = new Rng(options.Seed, 400 + tier);
            float radius = shape.Tiers[tier].BottomRadius, wild = options.Irregularity;
            int pleats = Math.Clamp(Mathf.RoundToInt(Mathf.Tau * radius * options.Density / (0.075f * shape.DetailScale)), 7, 90);
            Angles = new float[2 * pleats + 1]; Out = new float[2 * pleats + 1];
            for (int i = 0; i < 2 * pleats; i++)
            {
                Angles[i] = shape.Tiers[tier].Turn + Mathf.Pi * (i + rng.Around(0.35f * wild)) / pleats;
                Out[i] = i % 2 == 0 ? 1 - 0.35f * wild * rng.Value : 0.25f * wild * rng.Value;
            }
            Angles[^1] = Angles[0] + Mathf.Tau; Out[^1] = Out[0];
            Depth = Math.Min(0.45f * Mathf.Tau * radius / pleats, 0.03f);
        }
    }

    public static ArrayMesh Cones(TreeShape shape, Material material)
    {
        var kit = new MeshKit();
        for (int i = 0; i < shape.Tiers.Count; i++)
        {
            var folds = new Folds(shape, i);
            float random = Rng.Mix(shape.Options.Seed, i) % 1000 / 1000f;
            int count = folds.Angles.Length - 1;
            for (int k = 0; k < count; k++)
                for (int row = 0; row < Rows; row++)
                {
                    float low = row / (float)Rows, high = (row + 1f) / Rows;
                    Vector3 a = Point(shape, i, folds, k, low), b = Point(shape, i, folds, k + 1, low), c = Point(shape, i, folds, k + 1, high), d = Point(shape, i, folds, k, high);
                    var outward = TreeShape.Direction((folds.Angles[k] + folds.Angles[k + 1]) / 2);
                    var normal = (b - a).Cross(d - a) + (c - b).Cross(c - d);
                    normal = (normal.Dot(outward) < 0 ? -normal : normal).Normalized();
                    var inner = -normal * Thickness;
                    Face(a, b, c, d, normal, 0, low, high); Face(a + inner, b + inner, c + inner, d + inner, -normal, 1, low, high);
                    if (row == 0) Face(a, b, b + inner, a + inner, Vector3.Down, 0, 0, 0);

                    void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 way, float inside, float from, float to)
                    {
                        int first = kit.VertexCount;
                        float near = Shade(shape, i, from, inside > 0), far = Shade(shape, i, to, inside > 0);
                        Corner(p, k, near, from); Corner(q, k + 1, near, from); Corner(r, k + 1, far, to); Corner(s, k, far, to);
                        kit.Triangle(first, first + 1, first + 2); kit.Triangle(first, first + 2, first + 3);

                        void Corner(Vector3 at, int fold, float open, float up)
                        {
                            kit.Tint = new Color(open, inside, inside > 0 ? 1 - folds.Out[fold] : folds.Out[fold], random);
                            kit.Vertex(at, way, new(fold / (float)count, up));
                        }
                    }
                }
        }
        return kit.ToMesh(material);
    }

    // a place on a tier: a fold line, and 0 at the rim to 1 at the top. The cone flares a little at the rim.
    private static Vector3 Point(TreeShape shape, int index, in Folds folds, int fold, float up)
    {
        var tier = shape.Tiers[index];
        float radius = Mathf.Lerp(tier.BottomRadius, tier.TopRadius, up), bell = 0.06f * tier.BottomRadius * Mathf.Sin(Mathf.Pi * up);
        float share = radius / tier.BottomRadius, inset = folds.Depth * share * (1 - folds.Out[fold]);
        float drop = (0.35f * folds.Depth) * (0.5f - folds.Out[fold]) * (1 - up);
        return TreeShape.Direction(folds.Angles[fold]) * Math.Max(radius - bell - inset, 0.002f) + Vector3.Up * (Mathf.Lerp(tier.Bottom, tier.Top, up) + drop);
    }

    // the part under the tier above is dark, and so is the inside
    private static float Shade(TreeShape shape, int index, float up, bool inside)
    {
        if (inside) return Mathf.Lerp(0.55f, 0.05f, up);
        float hidden = up - Visible(shape, index);
        return Mathf.Clamp(1 - Math.Max(hidden + 0.18f, 0) * 3.2f, 0.1f, 1);
    }

    /// <summary>How much of a tier, from its rim up, isn't covered by the next one when seen from a little above.</summary>
    private static float Visible(TreeShape shape, int index)
    {
        if (index == shape.Tiers.Count - 1) return 1.2f;
        var tier = shape.Tiers[index];
        var next = shape.Tiers[index + 1];
        float height = tier.Top - tier.Bottom, up = (next.Bottom - tier.Bottom) / height;
        float eaves = next.BottomRadius - Mathf.Lerp(tier.BottomRadius, tier.TopRadius, up);
        return Mathf.Clamp(up - 0.3f * Math.Max(eaves, 0) / height, 0.1f, 1);
    }

    /// <summary>Snow that slid down from the top of each tier, with a rounded wavy edge.</summary>
    public static ArrayMesh Snow(TreeShape shape, Material material)
    {
        const int down = 14;
        var kit = new MeshKit();
        float snow = shape.Options.Snow, scale = shape.DetailScale;
        for (int i = 0; i < shape.Tiers.Count; i++)
        {
            var tier = shape.Tiers[i];
            var folds = new Folds(shape, i);
            var rng = new Rng(shape.Options.Seed, 500 + i);
            float visible = Math.Min(Visible(shape, i), 1), start = Math.Min(visible + 0.12f, 1), phase = rng.Range(0, 6), other = rng.Range(0, 6);
            float reach = Mathf.Lerp(0.22f, 1.0f, snow), thick = scale * Mathf.Lerp(0.006f, 0.020f, snow) * Mathf.Clamp(tier.BottomRadius / 0.25f, 0.45f, 1);
            int lobes = Math.Max(Mathf.RoundToInt(Mathf.Tau * tier.BottomRadius / (0.16f * scale)), 4), sides = Math.Clamp(lobes * 12, 48, 420);
            for (int s = 0; s <= sides; s++)
            {
                float angle = s * Mathf.Tau / sides, wave = 0.5f + 0.27f * Mathf.Sin(angle * lobes + phase) + 0.23f * Mathf.Sin(angle * (lobes / 2 + 1) + other);
                float edge = Math.Max(Mathf.Lerp(visible, 0, reach * Mathf.Lerp(1, 0.72f, wave)), 0.01f);
                for (int k = 0; k <= down; k++)
                {
                    float t = k / (float)down, up = Mathf.Lerp(start, edge, t);
                    // full until close to the edge, where it curls under
                    float left = (up - edge) * (tier.Top - tier.Bottom) / (1.6f * thick), over = thick * Mathf.Sqrt(Mathf.Clamp(left * (2 - Math.Min(left, 1)), 0, 1));
                    var at = OnCone(tier, folds, angle, up);
                    var normal = (TreeShape.Direction(angle) * (tier.Top - tier.Bottom) + Vector3.Up * (tier.BottomRadius - tier.TopRadius)).Normalized();
                    kit.Tint = new Color(Shade(shape, i, up, false), 0.012f * scale * Math.Min(over / thick, 1), 0);
                    float turn = Mathf.Clamp(1 - left, 0, 1);
                    kit.Vertex(at + normal * (over - 0.004f), (normal * (1.05f - turn) + Vector3.Down * turn * 0.8f).Normalized(), new(s / (float)sides, up));
                    if (s == 0 || k == 0) continue;
                    int n = kit.VertexCount - 1;
                    kit.Triangle(n, n - 1, n - down - 1); kit.Triangle(n - 1, n - down - 2, n - down - 1);
                }
            }
        }
        return kit.ToMesh(material);
    }

    // the surface at any angle; snow fills half of the folds
    private static Vector3 OnCone(PaperTier tier, in Folds folds, float angle, float up)
    {
        float turn = Mathf.PosMod(angle - folds.Angles[0], Mathf.Tau) + folds.Angles[0];
        int k = Array.BinarySearch(folds.Angles, turn);
        k = Math.Clamp(k < 0 ? ~k - 1 : k, 0, folds.Angles.Length - 2);
        float u = Mathf.Clamp((turn - folds.Angles[k]) / Math.Max(folds.Angles[k + 1] - folds.Angles[k], 1e-5f), 0, 1);
        float fold = Mathf.Lerp(folds.Out[k], folds.Out[k + 1], u), radius = Mathf.Lerp(tier.BottomRadius, tier.TopRadius, up);
        radius -= 0.06f * tier.BottomRadius * Mathf.Sin(Mathf.Pi * up) + folds.Depth * radius / tier.BottomRadius * 0.55f * (1 - fold);
        return TreeShape.Direction(angle) * Math.Max(radius, 0.002f) + Vector3.Up * Mathf.Lerp(tier.Bottom, tier.Top, up);
    }
}
