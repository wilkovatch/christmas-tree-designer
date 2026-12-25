using System;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The models that garlands are strung out of, for a size of 1, centred on the string with it running along Y and the outside
/// of the tree towards +Z. Their vertex colours multiply the colour of each piece.
/// </summary>
public static class GarlandPieces
{
    /// <summary>A short length (0.5) of tinsel: thin strips of foil that stand out all around, up to 0.5 far.</summary>
    public static MeshKit Tinsel(int strips, float wide = 1)
    {
        var kit = new MeshKit();
        var rng = new Rng(17);
        for (int i = 0; i < strips; i++)
        {
            // evenly along the piece and around it
            float y = (i + rng.Value) / strips * 0.5f - 0.25f, angle = i * 2.39996f + rng.Around(0.3f);
            var out1 = TreeShape.Direction(angle); var side = out1.Cross(Vector3.Up);
            var way = (out1 + Vector3.Up * rng.Around(0.55f) + side * rng.Around(0.3f)).Normalized();
            var bend = Vector3.Up * rng.Around(0.10f) + side * rng.Around(0.10f);
            float length = rng.Range(0.33f, 0.52f), width = 0.0085f * wide, turn = rng.Range(0, Mathf.Pi);
            Vector3 root = Vector3.Up * y, middle = root + way * length * 0.55f, tip = root + way * length + bend;
            var across = way.Cross(Mathf.Abs(way.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized().Rotated(way, turn);
            var across2 = across.Rotated(way, rng.Around(1.2f));
            Vector3 n1 = way.Cross(across).Normalized(), n2 = (tip - middle).Cross(across2).Normalized();
            if (n2.Dot(n1) < 0) n2 = -n2;
            // darker near the core, as light doesn't get in there
            kit.Tint = new(0.35f, 0.35f, 0.35f); int k = kit.Vertex(root - across * width, n1, new(0, 0)); kit.Vertex(root + across * width, n1, new(1, 0));
            kit.Tint = new(0.9f, 0.9f, 0.9f); kit.Vertex(middle - across * width, (n1 + n2).Normalized(), new(0, 0.55f)); kit.Vertex(middle + across * width, (n1 + n2).Normalized(), new(1, 0.55f));
            kit.Tint = Colors.White; kit.Vertex(tip, n2, new(0.5f, 1));
            kit.Triangle(k, k + 1, k + 2); kit.Triangle(k + 1, k + 3, k + 2); kit.Triangle(k + 2, k + 3, k + 4);
        }
        kit.Tint = new(0.3f, 0.3f, 0.3f);
        kit.Tube(new[] { Vector3.Down * 0.26f, Vector3.Up * 0.26f }, new[] { 0.05f }, 5, caps: false);
        return kit;
    }

    public static MeshKit Bead(float radius, int sides, float length = 1)
    {
        var kit = new MeshKit();
        kit.Ellipsoid(Vector3.Zero, new Vector3(1, length, 1) * radius, sides, sides / 2 + 1);
        return kit;
    }

    /// <summary>A burst kernel: lobes around a darker middle.</summary>
    public static MeshKit Popcorn(int seed, int sides = 8, int rings = 5)
    {
        var kit = new MeshKit();
        var rng = new Rng(seed, 23);
        kit.Tint = new(0.86f, 0.62f, 0.30f);
        kit.Ellipsoid(new(0, -0.05f, 0.02f), new(0.27f, 0.24f, 0.27f), sides - 1, rings);
        for (int i = 0; i < 7; i++)
        {
            float y = 1 - 2 * (i + 0.5f) / 7, r = Mathf.Sqrt(1 - y * y);
            var way = (TreeShape.Direction(i * 2.39996f + rng.Around(0.4f)) * r + Vector3.Up * (y + rng.Around(0.2f))).Normalized();
            float shade = rng.Range(0.9f, 1f), size = rng.Range(0.17f, 0.25f);
            kit.Tint = new(shade, shade * rng.Range(0.96f, 1), shade * rng.Range(0.86f, 0.98f));
            kit.Ellipsoid(way * rng.Range(0.22f, 0.32f), new(size * rng.Range(0.8f, 1.2f), size * rng.Range(0.8f, 1.2f), size), sides, rings);
        }
        return kit;
    }

    /// <summary>A strip of paper glued into a ring, seen from inside and outside.</summary>
    public static MeshKit PaperLoop()
    {
        const int sides = 22;
        const float along = 0.5f, across = 0.40f, half = 0.15f;
        var kit = new MeshKit();
        foreach (int side in new[] { 1, -1 })
        {
            int first = kit.VertexCount;
            for (int i = 0; i <= sides; i++)
            {
                // the end of the strip lies over its beginning
                (float sin, float cos) = MathF.SinCos(Mathf.Tau * i / sides);
                float over = 1 - 0.02f * i / sides - (side < 0 ? 0.012f : 0);
                var point = new Vector3(across * cos, along * sin, 0) * over; var normal = new Vector3(cos / across, sin / along, 0).Normalized() * side;
                kit.Tint = side > 0 ? Colors.White : new(0.8f, 0.8f, 0.8f);
                kit.Vertex(point - Vector3.Back * half, normal, new(0, i / (float)sides)); kit.Vertex(point + Vector3.Back * half, normal, new(1, i / (float)sides));
            }
            for (int i = 0; i < sides; i++) { int k = first + 2 * i; kit.Triangle(k, k + 1, k + 2); kit.Triangle(k + 1, k + 3, k + 2); }
        }
        return kit;
    }

    /// <summary>A flat star with five points and folded faces.</summary>
    public static MeshKit Star()
    {
        var kit = new MeshKit();
        var points = new Vector3[10];
        for (int i = 0; i < 10; i++) points[i] = new Vector3(Mathf.Cos(Mathf.Pi / 2 + i * Mathf.Pi / 5), Mathf.Sin(Mathf.Pi / 2 + i * Mathf.Pi / 5), 0) * (i % 2 == 0 ? 0.5f : 0.215f);
        foreach (int side in new[] { 1, -1 })
            for (int i = 0; i < 10; i++) kit.FlatTriangle(points[i], points[(i + 1) % 10], Vector3.Back * (0.075f * side), Vector3.Back * side);
        return kit;
    }
}
