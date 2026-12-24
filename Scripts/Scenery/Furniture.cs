using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>The meshes of what stands in the room. Origin on the floor, against the wall for things that lean on it, front towards +Z.</summary>
public static class Furniture
{
    private const string Walnut = "6b4529", Oak = "8f6238", Trim = "d9cfbd", Brass = "c9a15a", Cream = "e6dcc6";

    /// <summary>The chimney breast's opening for the fire: half its width, and its height.</summary>
    public const float HearthHalf = 0.44f, HearthTop = 0.74f, BreastHalf = 0.86f, BreastDepth = 0.34f, MantelTop = 1.24f;

    /// <summary>Everything of the fireplace except the wall of the chimney breast.</summary>
    public static void Fireplace(MeshKit kit)
    {
        float front = BreastDepth;
        // the firebox, seen from inside
        kit.At(0, 0, 0).Use(Stuff.Brick, "6e4f40");
        const float back = 0.02f;
        kit.Quad(new(-HearthHalf * 0.8f, 0, back), new(HearthHalf * 0.8f, 0, back), new(HearthHalf * 0.8f, HearthTop + 0.1f, back),
            new(-HearthHalf * 0.8f, HearthTop + 0.1f, back), Vector3.Back);
        foreach (int s in new[] { -1, 1 })
            kit.Quad(new(s * HearthHalf * 0.8f, 0, back), new(s * HearthHalf, 0, front), new(s * HearthHalf, HearthTop + 0.1f, front),
                new(s * HearthHalf * 0.8f, HearthTop + 0.1f, back), new(-s, 0, 0.3f));
        kit.Use(Stuff.Brick, "4a342c");
        kit.Quad(new(-HearthHalf, 0.002f, back), new(HearthHalf, 0.002f, back), new(HearthHalf, 0.002f, front), new(-HearthHalf, 0.002f, front), Vector3.Up);
        // surround: marble slips, wooden pilasters, a frieze and the mantel shelf
        kit.Use(Stuff.Marble, "3b4640");
        foreach (int s in new[] { -1, 1 }) kit.Block(s * (HearthHalf + 0.06f), 0, front + 0.01f, 0.12f, HearthTop + 0.12f, 0.03f);
        kit.Block(0, HearthTop, front + 0.01f, HearthHalf * 2 + 0.01f, 0.12f, 0.03f);
        kit.Block(0, 0, front + 0.2f, 1.72f, 0.03f, 0.46f, 0.006f);
        kit.Use(Stuff.Paint, Cream);
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * (HearthHalf + 0.21f);
            kit.Block(x, 0.03f, front + 0.04f, 0.22f, 0.14f, 0.13f);
            kit.Block(x, 0.17f, front + 0.035f, 0.19f, 0.80f, 0.1f);
            kit.Frame(x - 0.055f, 0.25f, x + 0.055f, 0.89f, front + 0.085f, Panel);
            kit.Block(x, 0.95f, front + 0.04f, 0.22f, 0.05f, 0.13f);
        }
        kit.Block(0, HearthTop + 0.12f, front + 0.03f, HearthHalf * 2 + 0.24f, 0.14f, 0.07f);
        kit.Block(0, 1.0f, front + 0.04f, 1.54f, 0.15f, 0.11f);
        kit.Frame(-0.4f, 1.04f, 0.4f, 1.11f, front + 0.095f, Panel);
        kit.Block(0, 1.15f, front + 0.05f, 1.62f, 0.04f, 0.18f, 0.012f);
        kit.Block(0, 1.19f, front + 0.055f, 1.72f, 0.05f, 0.25f, 0.012f);
        // grate and logs
        kit.Use(Stuff.Metal, "2a2724");
        for (int i = 0; i < 7; i++) kit.Tube(new Vector3[] { new(-0.21f + i * 0.07f, 0.10f, 0.08f), new(-0.21f + i * 0.07f, 0.09f, 0.28f),
            new(-0.21f + i * 0.07f, 0.15f, 0.31f) }, new[] { 0.007f }, 5);
        kit.Tube(new Vector3[] { new(-0.26f, 0, 0.27f), new(-0.26f, 0.09f, 0.27f), new(0.26f, 0.09f, 0.27f), new(0.26f, 0, 0.27f) }, new[] { 0.009f }, 5);
        kit.Use(Stuff.Embers, "4a3527");
        Log(new(-0.27f, 0.145f, 0.12f), new(0.25f, 0.15f, 0.15f), 0.045f);
        Log(new(-0.24f, 0.15f, 0.25f), new(0.28f, 0.145f, 0.22f), 0.048f);
        Log(new(-0.20f, 0.225f, 0.21f), new(0.19f, 0.24f, 0.15f), 0.040f);
        kit.Use(Stuff.Embers, "2a1c14");
        kit.Ellipsoid(new(0, 0.01f, 0.17f), new(0.27f, 0.05f, 0.1f), 14, 6);

        void Log(Vector3 a, Vector3 b, float r) => kit.Tube(new[] { a, a.Lerp(b, 0.3f) + Vector3.Up * 0.006f, a.Lerp(b, 0.7f), b }, new[] { r * 0.95f, r, r * 1.04f, r * 0.93f }, 9);
    }

    /// <summary>Greenery, candles and stockings of the mantelpiece, and a wreath above it.</summary>
    public static void MantelDecorations(MeshKit kit)
    {
        var rng = new Rng(11);
        float front = BreastDepth, edge = front + 0.13f;
        kit.At(0, 0, 0);
        // a swag of fir along the shelf that hangs down at both ends, with small lights in it
        Vector3 Swag(float t)
        {
            float x = Mathf.Lerp(-0.95f, 0.95f, Mathf.Clamp(t, -0.01f, 1.01f)), over = Math.Max(Math.Abs(x) - 0.80f, 0);
            return new Vector3(Mathf.Clamp(x, -0.86f, 0.86f), MantelTop + 0.035f - over * 2.1f + 0.012f * Mathf.Sin(x * 17), edge + 0.01f);
        }
        kit.Needles(Swag, 2600, 0.035f, 0.055f, new Color("1c3a22"), new Color("5d8248"), rng);
        for (int i = 0; i < 26; i++)
        {
            var p = Swag((i + 0.5f) / 26) + new Vector3(rng.Around(0.01f), rng.Around(0.03f), 0.045f + rng.Around(0.01f));
            if (i % 4 == 2) { kit.Use(Stuff.Paint, "a81c22"); kit.Sphere(p, 0.019f, 10, 7); }
            else { kit.Use(Stuff.Flame, "ffb866"); kit.Sphere(p, 0.006f, 6, 4); }
        }
        // candlesticks of different heights
        foreach (var (x, tall) in new[] { (-0.66f, 0.17f), (-0.55f, 0.10f), (0.56f, 0.12f), (0.67f, 0.2f) })
        {
            kit.At(x, MantelTop, front - 0.0f).Use(Stuff.Metal, Brass);
            kit.Lathe(new Vector2[] { new(0.036f, 0), new(0.036f, 0.008f), new(0.01f, 0.02f), new(0.008f, tall * 0.5f), new(0.014f, tall * 0.55f),
                new(0.008f, tall * 0.62f), new(0.02f, tall), new(0.017f, tall) }, 14);
            Candle(kit, tall, 0.011f, 0.13f);
        }
        kit.At(0, 0, 0);
        // stockings
        string[] colors = { "9c1f26", "2f5a41", "9c1f26", "c9b48a" };
        for (int i = 0; i < 4; i++)
        {
            float x = new[] { -0.62f, -0.30f, 0.30f, 0.62f }[i], tilt = rng.Around(0.05f);
            kit.Transform = new Transform3D(new Basis(Vector3.Back, tilt).Scaled(new Vector3(1, 1, 0.42f)), new Vector3(x, MantelTop - 0.09f, edge + 0.055f));
            kit.Use(Stuff.Fabric, colors[i]);
            kit.Tube(new Vector3[] { new(0, 0, 0), new(0, -0.16f, 0), new(0.005f, -0.25f, 0), new(0.04f, -0.31f, 0), new(0.10f, -0.335f, 0), new(0.135f, -0.335f, 0),
                new(0.15f, -0.333f, 0) }, new[] { 0.056f, 0.052f, 0.054f, 0.062f, 0.052f, 0.036f, 0.004f }, 14);
            kit.Use(Stuff.Fabric, "f0e9db");
            kit.Tube(new Vector3[] { new(0, 0.025f, 0), new(0, 0.02f, 0), new(0, -0.05f, 0), new(0, -0.056f, 0) }, new[] { 0.055f, 0.066f, 0.066f, 0.055f }, 14);
        }
        // the wreath
        Wreath(kit, new Transform3D(Basis.Identity, new Vector3(0, 1.86f, front + 0.03f)), 0.24f, rng);
    }

    public static void Wreath(MeshKit kit, Transform3D at, float radius, Rng rng)
    {
        kit.Transform = at;
        Vector3 Ring(float t) => new(Mathf.Cos(t * Mathf.Tau) * radius, Mathf.Sin(t * Mathf.Tau) * radius, 0.01f);
        kit.Needles(Ring, 3600, 0.06f, 0.07f, new Color("1c3a22"), new Color("5d8248"), rng);
        for (int i = 0; i < 18; i++)
        {
            var p = Ring((i + rng.Value * 0.6f) / 18) * rng.Range(0.9f, 1.1f) + Vector3.Back * 0.055f;
            if (i % 3 == 0) { kit.Use(Stuff.Flame, "ffb866"); kit.Sphere(p, 0.006f, 6, 4); }
            else { kit.Use(Stuff.Paint, i % 3 == 1 ? "b3202a" : "c99a45"); kit.Sphere(p, 0.016f, 10, 7); }
        }
        kit.Transform = at * new Transform3D(Basis.Identity, new Vector3(0, -radius * 0.95f, 0.075f));
        kit.Use(Stuff.Fabric, "a81c22"); kit.Bow(radius * 0.95f);
    }

    /// <summary>A candle with its flame, on top of what is at "height" of the current place.</summary>
    public static void Candle(MeshKit kit, float height, float radius, float tall)
    {
        kit.Use(Stuff.Paint, "efe6d2");
        kit.Lathe(new Vector2[] { new(radius, height), new(radius, height + tall), new(radius * 0.6f, height + tall - 0.002f), new(0, height + tall - 0.003f) }, 12);
        kit.Use(Stuff.Flame, "ffb14d");
        kit.Lathe(new Vector2[] { new(0, height + tall + 0.002f), new(0.0042f, height + tall + 0.010f), new(0.0035f, height + tall + 0.018f), new(0, height + tall + 0.034f) }, 8);
    }

    /// <summary>A wing chair with a blanket and a cushion.</summary>
    public static void Armchair(MeshKit kit)
    {
        const string cloth = "8a5b36", light = "9b6a42";
        kit.At(0, 0, 0).Use(Stuff.WoodY, Walnut);
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
            kit.Tube(new Vector3[] { new(x * 0.31f, 0, z * 0.30f + (z < 0 ? -0.04f : 0.01f)), new(x * 0.29f, 0.20f, z * 0.28f) }, new[] { 0.014f, 0.024f }, 8);
        kit.Use(Stuff.Fabric, cloth);
        kit.Cushion(new(0, 0.27f, 0), new(0.74f, 0.20f, 0.72f), 0.25f);
        foreach (int s in new[] { -1, 1 })
        {
            kit.Cushion(new(s * 0.35f, 0.40f, 0.02f), new(0.13f, 0.44f, 0.70f), 0.35f);
            kit.Cushion(new(s * 0.36f, 0.60f, 0.05f), new(0.17f, 0.13f, 0.68f), 0.6f);
            Tilted(new(s * 0.325f, 0.86f, -0.20f), new(0.10f, 0.50f, 0.28f), 0.5f, -10, s * 10);
        }
        Tilted(new(0, 0.74f, -0.31f), new(0.70f, 0.86f, 0.17f), 0.38f, -11, 0);
        kit.Use(Stuff.Fabric, light);
        kit.Cushion(new(0, 0.43f, 0.06f), new(0.56f, 0.16f, 0.62f), 0.35f);
        kit.Use(Stuff.Fabric, "8e2028");
        Tilted(new(0.06f, 0.66f, -0.10f), new(0.38f, 0.36f, 0.13f), 0.55f, -20, 8);
        // a throw over the right arm
        kit.At(0, 0, 0).Use(Stuff.Fabric, "e2d8c2");
        var path = new Vector2[] { new(0.245f, 0.50f), new(0.262f, 0.62f), new(0.30f, 0.677f), new(0.36f, 0.688f), new(0.42f, 0.675f), new(0.462f, 0.61f),
            new(0.468f, 0.48f), new(0.476f, 0.30f) };
        const int across = 14;
        int first = kit.VertexCount;
        for (int i = 0; i < path.Length; i++)
        {
            var way = path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)];
            for (int j = 0; j <= across; j++)
            {
                float fold = 0.006f * Mathf.Sin(j * 1.9f) * (i / 7f);
                kit.Vertex(new(path[i].X + fold, path[i].Y - (i == 7 ? 0.012f * (j % 2) : 0), 0.02f + 0.26f * j / across), new(-way.Y, way.X, 0), new(j / (float)across, i / 7f));
            }
        }
        for (int i = 0; i < path.Length - 1; i++) for (int j = 0; j < across; j++)
        {
            int k = first + i * (across + 1) + j;
            kit.Triangle(k, k + 1, k + across + 1); kit.Triangle(k + 1, k + across + 2, k + across + 1);
        }

        void Tilted(Vector3 center, Vector3 size, float square, float pitch, float yaw)
        {
            var before = kit.Transform;
            kit.Transform = before * new Transform3D(Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), Mathf.DegToRad(yaw), 0)), center);
            kit.Cushion(Vector3.Zero, size, square);
            kit.Transform = before;
        }
    }

    /// <summary>A small round table with a mug, a book and a candle.</summary>
    public static void SideTable(MeshKit kit)
    {
        kit.At(0, 0, 0).Use(Stuff.WoodY, Walnut);
        kit.Lathe(new Vector2[] { new(0.15f, 0), new(0.15f, 0.015f), new(0.04f, 0.04f), new(0.018f, 0.09f), new(0.028f, 0.22f), new(0.016f, 0.38f), new(0.05f, 0.50f) }, 20);
        kit.Use(Stuff.WoodX, Walnut);
        kit.Lathe(new Vector2[] { new(0, 0.50f), new(0.21f, 0.50f), new(0.225f, 0.51f), new(0.225f, 0.52f), new(0.215f, 0.527f), new(0, 0.527f) }, 32);
        kit.At(0.08f, 0.527f, 0.03f).Use(Stuff.Paint, "b3302e");
        kit.Lathe(new Vector2[] { new(0.028f, 0), new(0.036f, 0.01f), new(0.037f, 0.085f), new(0.033f, 0.085f), new(0.032f, 0.07f) }, 18);
        kit.Tube(new Vector3[] { new(0.035f, 0.07f, 0), new(0.06f, 0.066f, 0), new(0.062f, 0.035f, 0), new(0.035f, 0.022f, 0) }, new[] { 0.006f }, 6);
        kit.Use(Stuff.Paint, "3a2015"); kit.Lathe(new Vector2[] { new(0.033f, 0.07f), new(0, 0.071f) }, 14);
        kit.At(-0.07f, 0.527f, 0.02f, 24); Book(kit, 0, 0, 0, 0.13f, 0.028f, 0.19f, "28506b");
        kit.At(-0.066f, 0.556f, 0.015f, 10); Book(kit, 0, 0, 0, 0.12f, 0.022f, 0.17f, "8c6a2c");
        kit.At(0.0f, 0.527f, -0.12f).Use(Stuff.Metal, Brass);
        kit.Lathe(new Vector2[] { new(0.05f, 0), new(0.055f, 0.008f), new(0.02f, 0.008f), new(0.017f, 0.02f) }, 16);
        Candle(kit, 0.01f, 0.014f, 0.11f);
    }

    // lying flat, spine to the left
    private static void Book(MeshKit kit, float x, float y, float z, float width, float height, float depth, string color)
    {
        kit.Use(Stuff.Paint, "e8dfc8"); kit.Block(x + 0.003f, y + 0.003f, z, width - 0.006f, height - 0.006f, depth - 0.008f, 0.001f);
        kit.Use(Stuff.Fabric, color);
        kit.Block(x, y, z, width, 0.003f, depth, 0.001f); kit.Block(x, y + height - 0.003f, z, width, 0.003f, depth, 0.001f); kit.Block(x - width / 2, y, z, 0.004f, height, depth, 0.001f);
    }

    /// <summary>Where the light of the floor lamp and of the sideboard's lamp is.</summary>
    public const float FloorLampHeight = 1.50f, TableLampHeight = 0.40f;

    public static void FloorLamp(MeshKit kit)
    {
        kit.At(0, 0, 0).Use(Stuff.Metal, Brass);
        kit.Lathe(new Vector2[] { new(0, 0), new(0.15f, 0), new(0.15f, 0.012f), new(0.03f, 0.035f), new(0.011f, 0.06f), new(0.011f, 0.7f), new(0.018f, 0.71f),
            new(0.011f, 0.73f), new(0.010f, 1.42f) }, 20);
        Shade(kit, 1.36f, 0.22f, 0.15f, 0.28f);
    }

    private static void Shade(MeshKit kit, float bottom, float low, float high, float height)
    {
        kit.Use(Stuff.Lamp, "f6dcae");
        kit.Lathe(new Vector2[] { new(low, bottom), new(high, bottom + height), new(high - 0.004f, bottom + height), new(low - 0.004f, bottom) }, 32);
        // the bulb's glow seen through the openings
        kit.Use(Stuff.Lamp, "ffffff");
        kit.Lathe(new Vector2[] { new(0, bottom + 0.05f), new(low * 0.8f, bottom + 0.05f) }, 16);
        kit.Lathe(new Vector2[] { new(high * 0.9f, bottom + height * 0.8f), new(0, bottom + height * 0.8f) }, 16);
        kit.Use(Stuff.Metal, Brass);
        kit.Lathe(new Vector2[] { new(low + 0.001f, bottom - 0.004f), new(low + 0.003f, bottom + 0.004f), new(low - 0.001f, bottom + 0.008f) }, 32);
        kit.Lathe(new Vector2[] { new(high + 0.001f, bottom + height - 0.006f), new(high + 0.002f, bottom + height + 0.002f) }, 32);
    }

    /// <summary>A low cabinet, 1.5 m wide. With a lamp, or with candles, a plant and a mirror above it (where the fireplace would be).</summary>
    public static void Sideboard(MeshKit kit, bool lamp)
    {
        const float width = 1.5f, depth = 0.42f, top = 0.80f;
        float middle = depth / 2 + 0.03f;
        kit.At(0, 0, 0).Use(Stuff.WoodX, Walnut);
        kit.Block(0, top - 0.035f, middle, width + 0.05f, 0.035f, depth + 0.03f, 0.008f);
        kit.Block(0, 0.14f, middle, width, top - 0.175f, depth, 0.006f);
        kit.Use(Stuff.WoodY, Walnut);
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
            kit.Tube(new Vector3[] { new(x * (width / 2 - 0.05f), 0, middle + z * (depth / 2 - 0.04f)),
                new(x * (width / 2 - 0.08f), 0.15f, middle + z * (depth / 2 - 0.07f)) }, new[] { 0.013f, 0.021f }, 8);
        float face = middle + depth / 2;
        for (int i = 0; i < 4; i++)
        {
            float x = -width / 2 + width * (i + 0.5f) / 4, half = width / 8 - 0.012f;
            kit.Use(Stuff.WoodX, Oak); kit.Block(x, 0.60f, face, half * 2, 0.135f, 0.024f, 0.004f);
            kit.Use(Stuff.WoodY, Oak); kit.Block(x, 0.165f, face, half * 2, 0.42f, 0.024f, 0.004f);
            kit.Frame(x - half + 0.05f, 0.215f, x + half - 0.05f, 0.535f, face + 0.012f, Panel);
            kit.Use(Stuff.Metal, Brass); kit.Sphere(new(x, 0.668f, face + 0.026f), 0.013f, 10, 8);
            kit.Sphere(new(x + (i % 2 == 0 ? 1 : -1) * (half - 0.025f), 0.40f, face + 0.026f), 0.011f, 10, 8);
        }
        if (lamp)
        {
            kit.At(0.52f, top, middle).Use(Stuff.Paint, "3f5a55");
            kit.Lathe(new Vector2[] { new(0.05f, 0), new(0.055f, 0.01f), new(0.09f, 0.09f), new(0.075f, 0.17f), new(0.025f, 0.22f), new(0.02f, 0.27f) }, 24);
            Shade(kit, TableLampHeight - 0.13f, 0.17f, 0.11f, 0.22f);
            kit.At(-0.25f, top, middle, 8); Book(kit, 0, 0, 0, 0.24f, 0.035f, 0.17f, "7a2f2c");
            kit.At(-0.24f, top + 0.036f, middle, -4); Book(kit, 0, 0, 0, 0.21f, 0.03f, 0.15f, "2f4a5a");
            kit.At(-0.56f, top, middle); LittleFir(kit, 0.34f);
            kit.At(0.12f, top, middle + 0.03f); LittleFir(kit, 0.22f);
        }
        else
        {
            foreach (var (x, tall) in new[] { (-0.60f, 0.24f), (-0.48f, 0.16f), (-0.37f, 0.09f) })
            {
                kit.At(x, top, middle + 0.02f).Use(Stuff.Metal, Brass);
                kit.Lathe(new Vector2[] { new(0.042f, 0), new(0.042f, 0.008f), new(0.011f, 0.022f), new(0.009f, tall * 0.5f), new(0.016f, tall * 0.55f),
                    new(0.009f, tall * 0.62f), new(0.024f, tall), new(0.02f, tall) }, 16);
                Candle(kit, tall, 0.012f, 0.14f);
            }
            kit.At(0.46f, top, middle); LittleFir(kit, 0.42f);
            kit.At(0.10f, top, middle).Use(Stuff.Paint, "d8cdb8");
            kit.Lathe(new Vector2[] { new(0.05f, 0), new(0.06f, 0.006f), new(0.14f, 0.06f), new(0.145f, 0.068f), new(0.135f, 0.066f), new(0, 0.03f) }, 28);
            var rng = new Rng(4);
            for (int i = 0; i < 7; i++) { kit.Use(Stuff.Paint, i % 3 == 0 ? "c9a15a" : "b3202a"); float a = i * 2.4f, r = i == 0 ? 0 : 0.07f;
                kit.Sphere(new(Mathf.Cos(a) * r, 0.085f + (i == 0 ? 0.05f : rng.Value * 0.01f), Mathf.Sin(a) * r), 0.036f, 14, 10); }
            // a round mirror
            kit.Transform = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), new Vector3(0, 1.62f, 0.01f));
            kit.Use(Stuff.Metal, Brass);
            kit.Lathe(new Vector2[] { new(0.43f, 0), new(0.43f, 0.02f), new(0.415f, 0.032f), new(0.40f, 0.02f), new(0.395f, 0.012f) }, 48);
            kit.Use(Stuff.Mirror, "d5dbe0"); kit.Lathe(new Vector2[] { new(0.396f, 0.012f), new(0, 0.012f) }, 48);
        }
    }

    // a decorative fir in a pot
    private static void LittleFir(MeshKit kit, float tall)
    {
        kit.Use(Stuff.Fabric, "b59a6c");
        kit.Lathe(new Vector2[] { new(tall * 0.12f, 0), new(tall * 0.16f, tall * 0.2f), new(0, tall * 0.2f) }, 14);
        var rng = new Rng((int)(tall * 1000));
        kit.Needles(t => Vector3.Up * tall * Mathf.Lerp(0.25f, 1, t), 60, 0.003f, tall * 0.05f, new Color("24452c"), new Color("5f8650"), rng);
        for (int layer = 0; layer < 14; layer++)
        {
            float t = layer / 14f, y = tall * Mathf.Lerp(0.26f, 0.96f, t), r = tall * 0.25f * (1 - t);
            kit.Needles(u => new Vector3(Mathf.Cos(u * Mathf.Tau) * r, y, Mathf.Sin(u * Mathf.Tau) * r), 20 + (int)(110 * (1 - t)), r * 0.4f, tall * 0.09f,
                new Color("24452c"), new Color("5f8650"), rng);
        }
    }

    /// <summary>A bookcase, 1.5 m wide and "height" tall, full of books and a few other things.</summary>
    public static void Bookcase(MeshKit kit, float height)
    {
        const float width = 1.5f, depth = 0.32f, plank = 0.028f;
        kit.At(0, 0, 0).Use(Stuff.WoodY, Walnut);
        foreach (float x in new[] { -width / 2, 0, width / 2 }) kit.Block(x, 0, depth / 2, plank, height, depth);
        kit.Use(Stuff.WoodY, "4a2f1c"); kit.Quad(new(-width / 2, 0, 0.012f), new(width / 2, 0, 0.012f), new(width / 2, height, 0.012f), new(-width / 2, height, 0.012f), Vector3.Back);
        kit.Use(Stuff.WoodX, Walnut);
        kit.Block(0, height, depth / 2 + 0.01f, width + 0.08f, 0.04f, depth + 0.05f, 0.008f);
        kit.Block(0, 0, depth / 2 + 0.002f, width, 0.09f, depth, 0.004f);
        int shelves = Math.Max(Mathf.RoundToInt((height - 0.1f) / 0.36f), 3);
        float pitch = (height - 0.09f) / shelves;
        string[] covers = { "6d2a26", "2f4a3a", "2c3f57", "8a6a34", "4d3a2c", "7d5a4a", "9a8a68", "3b3b44", "5a2f3f", "b5a27c" };
        var rng = new Rng(21);
        for (int s = 0; s < shelves; s++)
        {
            float y = 0.09f + s * pitch;
            kit.Use(Stuff.WoodX, Walnut); if (s > 0) kit.Block(0, y - plank, depth / 2, width - plank, plank, depth - 0.01f, 0.003f);
            foreach (int half in new[] { -1, 1 })
            {
                float x = half < 0 ? -width / 2 + plank : plank * 0.8f, end = x + width / 2 - plank * 1.6f;
                int gap = rng.Index(4);
                if (gap == 0) end -= 0.26f;
                while (true)
                {
                    float thick = rng.Range(0.016f, 0.045f), tall = Math.Min(rng.Range(0.19f, 0.28f), pitch - 0.05f), deep = rng.Range(0.14f, 0.2f);
                    if (x + thick > end) break;
                    var cover = new Color(rng.Pick(covers));
                    kit.Use(Stuff.Fabric, cover); kit.Block(x + thick / 2, y, depth - 0.03f - deep / 2, thick - 0.002f, tall, deep, 0.003f);
                    kit.Use(Stuff.Metal, Brass);
                    if (rng.Chance(0.5f)) foreach (float at in new[] { 0.15f, 0.8f }) kit.Block(x + thick / 2, y + tall * at, depth - 0.029f, thick - 0.004f, 0.006f, 0.002f, 0.0005f);
                    x += thick;
                }
                if (gap != 0) continue;
                kit.At(end + 0.13f, y, depth / 2 + 0.04f);
                if (rng.Chance(0.5f)) LittleFir(kit, 0.24f);
                else
                {
                    kit.Use(Stuff.Paint, rng.Chance(0.5f) ? "c7b89a" : "53706a");
                    kit.Lathe(new Vector2[] { new(0.035f, 0), new(0.075f, 0.07f), new(0.06f, 0.14f), new(0.022f, 0.17f), new(0.03f, 0.19f) }, 20);
                }
                kit.At(0, 0, 0);
            }
        }
    }

    /// <summary>A panelled door in its casing, with a wreath.</summary>
    public static void Door(MeshKit kit)
    {
        const float half = 0.44f, top = 2.06f;
        kit.At(0, 0, 0).Use(Stuff.Paint, Trim);
        kit.Block(0, 0, 0.02f, half * 2, top, 0.05f);
        foreach (int s in new[] { -1, 1 })
            foreach (var (low, high) in new[] { (0.18f, 0.88f), (1.04f, 1.88f) })
                kit.Frame(Math.Min(s * 0.05f, s * 0.36f), low, Math.Max(s * 0.05f, s * 0.36f), high, 0.045f, Panel);
        kit.Moulding(new Vector3[] { new(-half, 0, 0.02f), new(-half, top, 0.02f), new(half, top, 0.02f), new(half, 0, 0.02f) }, false, Vector3.Back, Casing);
        kit.Block(0, top + 0.1f, 0.045f, half * 2 + 0.26f, 0.045f, 0.09f, 0.01f);
        kit.Use(Stuff.Metal, Brass);
        kit.Sphere(new(half - 0.07f, 0.98f, 0.095f), 0.027f, 14, 10); kit.Tube(new Vector3[] { new(half - 0.07f, 0.98f, 0.04f), new(half - 0.07f, 0.98f, 0.09f) }, new[] { 0.012f }, 8);
        Wreath(kit, new Transform3D(Basis.Identity, new Vector3(0, 1.52f, 0.065f)), 0.18f, new Rng(8));
    }

    /// <summary>A painting in a gilt frame; the origin is its centre, on the wall.</summary>
    public static void Painting(MeshKit kit, float x, float y, float width, float height, string mood)
    {
        kit.At(x, y, 0).Use(Stuff.WoodX, "a8803f");
        kit.Frame(-width / 2, -height / 2, width / 2, height / 2, 0.008f, new Vector2[] { new(0, 0), new(0.004f, 0.012f), new(0.018f, 0.014f), new(0.032f, 0.028f),
            new(0.045f, 0.026f), new(0.052f, 0.01f), new(0.052f, -0.008f) });
        kit.Use(Stuff.Picture, mood);
        kit.Quad(new(-width / 2, height / 2, 0.01f), new(width / 2, height / 2, 0.01f), new(width / 2, -height / 2, 0.01f), new(-width / 2, -height / 2, 0.01f), Vector3.Back);
    }

    /// <summary>What belongs to a window in a wall: casing, bars, sill and curtains. The pane's middle is at x = 0.</summary>
    public static void Window(MeshKit kit, float width, float bottom, float top, float recess)
    {
        float half = width / 2;
        kit.At(0, 0, 0).Use(Stuff.Paint, Trim);
        // the reveal
        kit.Quad(new(-half, bottom, -recess), new(-half, top, -recess), new(-half, top, 0), new(-half, bottom, 0), Vector3.Right);
        kit.Quad(new(half, bottom, -recess), new(half, top, -recess), new(half, top, 0), new(half, bottom, 0), Vector3.Left);
        kit.Quad(new(-half, top, -recess), new(half, top, -recess), new(half, top, 0), new(-half, top, 0), Vector3.Down);
        kit.Quad(new(-half, bottom, -recess), new(half, bottom, -recess), new(half, bottom, 0), new(-half, bottom, 0), Vector3.Up);
        kit.Frame(-half, bottom, half, top, 0, Casing);
        kit.Block(0, bottom - 0.03f, 0.04f, width + 0.3f, 0.035f, 0.17f, 0.01f);
        // sashes and glazing bars
        float bar = 0.045f, z = -recess + 0.02f, middle = (bottom + top) / 2;
        foreach (int s in new[] { -1, 1 }) kit.Block(s * (half - bar / 2), bottom, z, bar, top - bottom, 0.04f);
        kit.Block(0, bottom, z, width, bar, 0.04f); kit.Block(0, top - bar, z, width, bar, 0.04f);
        kit.Block(0, bottom, z, 0.055f, top - bottom, 0.045f);
        foreach (int s in new[] { -1, 1 }) for (int i = 1; i < 4; i++) kit.Block(s * width / 4, Mathf.Lerp(bottom, top, i / 4f) - 0.009f, z, half, 0.018f, 0.025f, 0.003f);
        // snow that settled on the bars outside shows as a soft white edge
        kit.Use(Stuff.Snow, "c9d6ea");
        foreach (int s in new[] { -1, 1 }) for (int i = 0; i < 4; i++)
            kit.Ellipsoid(new(s * width / 4, Mathf.Lerp(bottom, top, i / 4f) + (i == 0 ? bar : 0.01f), z - 0.012f), new(half * 0.42f, 0.018f, 0.012f), 12, 6);
        // the curtains hang from a rod to just above the floor
        kit.Use(Stuff.Metal, Brass);
        float rod = top + 0.17f, reach = half + 0.42f;
        kit.Tube(new Vector3[] { new(-reach, rod, 0.10f), new(reach, rod, 0.10f) }, new[] { 0.012f }, 8);
        foreach (int s in new[] { -1, 1 })
        {
            kit.Sphere(new(s * reach, rod, 0.10f), 0.026f, 12, 8);
            kit.Tube(new Vector3[] { new(s * (reach - 0.05f), rod, 0), new(s * (reach - 0.05f), rod, 0.10f) }, new[] { 0.008f }, 6);
        }
        kit.Use(Stuff.Fabric, "9c8d70");
        foreach (int s in new[] { -1, 1 }) Curtain(kit, s * (half - 0.06f), s * (half + 0.40f), 0.03f, rod - 0.015f, 0.10f, s);
    }

    private static void Curtain(MeshKit kit, float inner, float outer, float bottom, float top, float z, int seed)
    {
        const int columns = 72, rows = 14;
        // gathered by a tie at 40% of the height
        Vector3 Point(int i, int j)
        {
            float u = i / (float)columns, v = j / (float)rows, tie = Mathf.Exp(-Mathf.Pow((v - 0.40f) / 0.16f, 2));
            float x = Mathf.Lerp(Mathf.Lerp(inner, outer, tie * 0.42f), outer, u), folds = Mathf.Sin(u * 44 + seed + 0.6f * Mathf.Sin(u * 9 + v * 2));
            return new Vector3(x, Mathf.Lerp(bottom, top, v), z + folds * 0.026f * (1 - 0.45f * tie) + 0.02f * tie);
        }
        int first = kit.VertexCount;
        for (int j = 0; j <= rows; j++) for (int i = 0; i <= columns; i++)
        {
            Vector3 dx = Point(Math.Min(i + 1, columns), j) - Point(Math.Max(i - 1, 0), j), dy = Point(i, Math.Min(j + 1, rows)) - Point(i, Math.Max(j - 1, 0)), n = dx.Cross(dy);
            kit.Vertex(Point(i, j), n.Z < 0 ? -n : n, new(i / (float)columns, j / (float)rows));
        }
        for (int j = 0; j < rows; j++) for (int i = 0; i < columns; i++)
        {
            int k = first + j * (columns + 1) + i;
            kit.Triangle(k, k + 1, k + columns + 1); kit.Triangle(k + 1, k + columns + 2, k + columns + 1);
        }
    }

    /// <summary>Split logs in a basket, beside the hearth.</summary>
    public static void LogBasket(MeshKit kit)
    {
        kit.At(0, 0, 0).Use(Stuff.Fabric, "8a6a42");
        kit.Lathe(new Vector2[] { new(0, 0.01f), new(0.17f, 0.01f), new(0.2f, 0.12f), new(0.215f, 0.26f), new(0.225f, 0.27f), new(0.215f, 0.28f), new(0.2f, 0.27f), new(0.18f, 0.12f) }, 24);
        kit.Tube(new Vector3[] { new(-0.215f, 0.26f, 0), new(-0.19f, 0.42f, 0), new(-0.1f, 0.51f, 0), new(0.1f, 0.51f, 0), new(0.19f, 0.42f, 0),
            new(0.215f, 0.26f, 0) }, new[] { 0.012f }, 7);
        var rng = new Rng(6);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, r = i == 0 ? 0 : 0.11f;
            Vector3 at = new(Mathf.Cos(a) * r, 0.08f, Mathf.Sin(a) * r), to = at + new Vector3(rng.Around(0.06f), rng.Range(0.24f, 0.34f), rng.Around(0.06f));
            kit.Use(Stuff.WoodY, i % 2 == 0 ? "6a4a30" : "8a6444"); kit.Tube(new[] { at, to }, new[] { 0.04f }, 8);
            kit.Use(Stuff.WoodY, "d0a878"); var way = (to - at).Normalized(); kit.Tube(new[] { to, to + way * 0.002f }, new[] { 0.034f }, 8);
        }
    }

    public static readonly Vector2[] Panel = { new(0, 0), new(0.003f, 0.007f), new(0.012f, 0.012f), new(0.022f, 0.005f), new(0.027f, 0) };
    public static readonly Vector2[] Casing = { new(0, -0.005f), new(0, 0.018f), new(0.02f, 0.024f), new(0.06f, 0.028f), new(0.075f, 0.04f), new(0.095f, 0.04f),
        new(0.10f, 0.03f), new(0.10f, 0) };
    public static readonly Vector2[] Crown = { new(-0.15f, 0), new(-0.145f, 0.018f), new(-0.115f, 0.026f), new(-0.07f, 0.05f), new(-0.035f, 0.095f), new(-0.01f, 0.11f), new(0, 0.11f) };
    public static readonly Vector2[] Skirting = { new(0, 0.018f), new(0.10f, 0.018f), new(0.115f, 0.012f), new(0.13f, 0.01f), new(0.135f, 0) };
    public static readonly Vector2[] ChairRail = { new(-0.035f, 0), new(-0.028f, 0.012f), new(0, 0.026f), new(0.018f, 0.028f), new(0.024f, 0.02f), new(0.024f, 0) };
}
