using System;
using Godot;

namespace ChristmasTree;

/// <summary>Meshes of a tree of wooden slats.</summary>
public static class PlankTree
{
    /// <summary>Depth of a slat as a share of its height.</summary>
    public const float Depth = 1.45f;

    private static ArrayMesh _block;

    /// <summary>A rounded block that foliage_planks.gdshader brings to the size of each slat without stretching its edges.</summary>
    public static ArrayMesh Block => _block ??= MakeBlock();

    private static ArrayMesh MakeBlock()
    {
        const int round = 3, count = 2 * round + 2;
        var kit = new MeshKit();
        foreach (var way in new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward })
        {
            var u = Mathf.Abs(way.Y) > 0.5f ? Vector3.Right : Vector3.Up; var v = way.Cross(u);
            int first = kit.VertexCount;
            for (int i = 0; i < count; i++)
                for (int j = 0; j < count; j++)
                {
                    float a = Side(i, out float x), b = Side(j, out float y);
                    var lean = (way + u * x + v * y).Normalized();
                    kit.Vertex((way + u * a + v * b) * 0.8f + lean * 0.2f, lean, new(i, j));
                }
            for (int i = 0; i < count - 1; i++)
                for (int j = 0; j < count - 1; j++)
                {
                    int k = first + i * count + j;
                    kit.Triangle(k, k + count, k + 1); kit.Triangle(k + count, k + count + 1, k + 1);
                }
        }
        return kit.ToMesh();

        // the corner that a row belongs to, and the slope of its normal towards it
        static float Side(int i, out float slope)
        {
            int k = i <= round ? round - i : i - round - 1;
            float side = i <= round ? -1 : 1;
            slope = side * Mathf.Tan(Mathf.Pi / 4 * k / round);
            return side;
        }
    }

    /// <summary>Heaps of snow along the top of the slats, more and higher with more snow.</summary>
    public static ArrayMesh Snow(TreeShape shape, Material material)
    {
        const int across = 9;
        var kit = new MeshKit();
        float snow = shape.Options.Snow;
        for (int i = 0; i < shape.Planks.Count; i++)
        {
            var plank = shape.Planks[i];
            var rng = new Rng(shape.Options.Seed, 700 + i);
            float room = i + 1 < shape.Planks.Count ? shape.Planks[i + 1].Y - plank.Y - plank.Thickness : 0.05f;
            float half = plank.Thickness * Depth / 2, high = Math.Min(Mathf.Lerp(0.004f, 1.1f * half + 0.01f, snow), Math.Max(0.8f * room, 0.006f));
            float a = rng.Range(0, 9), b = rng.Range(0, 9), limit = Mathf.Lerp(0.55f, -1.2f, Mathf.Sqrt(snow));
            var along = TreeShape.Direction(plank.Angle); var side = along.Cross(Vector3.Up);
            int steps = Math.Max((int)(plank.Length / 0.012f), 6);
            for (int s = 0; s <= steps; s++)
            {
                float x = (s / (float)steps - 0.5f) * plank.Length * 0.985f, end = Math.Min(s, steps - s) / 3f;
                float heap = 0.6f * Mathf.Sin(x * 21 + a) + 0.4f * Mathf.Sin(x * 47 + b);
                float full = Mathf.Sqrt(Mathf.Clamp((heap - limit) * 1.6f, 0, 1)) * Mathf.Sqrt(Mathf.Clamp(end, 0, 1));
                float height = high * full * (0.8f + 0.25f * heap), wide = half * 1.06f * full;
                for (int k = 0; k <= across; k++)
                {
                    float turn = Mathf.Pi * k / across;
                    var outward = side * Mathf.Cos(turn) + Vector3.Up * Mathf.Sin(turn);
                    kit.Tint = new Color(1, 0.007f * full, 0);
                    kit.Vertex(along * x + Vector3.Up * (plank.Y + plank.Thickness * 0.48f + height * Mathf.Sin(turn)) + side * wide * Mathf.Cos(turn), outward, new(k / (float)across, x));
                    if (s == 0 || k == 0) continue;
                    int n = kit.VertexCount - 1;
                    kit.Triangle(n, n - 1, n - across - 1); kit.Triangle(n - 1, n - across - 2, n - across - 1);
                }
            }
        }
        return kit.ToMesh(material);
    }
}
