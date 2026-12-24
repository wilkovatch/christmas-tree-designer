using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>The meshes of the tree stands and of the skirt.</summary>
public static class Stand
{
    /// <summary>Height of the stand, the radius it takes on the floor, and the radius of its body.</summary>
    public record struct Size(float Height, float Foot, float Body);

    public static Size SizeFor(StandType type, TreeShape shape)
    {
        float r = shape.TrunkRadius, room = Math.Max(shape.Bottom * 0.85f, 0.07f);
        return type switch
        {
            StandType.Metal => new(Math.Min(0.05f + 2.9f * r, room), 0.05f + 4.6f * r, r * 1.5f + 0.012f),
            StandType.Pot => new(Math.Min(0.04f + 4.6f * r, room), 0.03f + 2.4f * r, 0.045f + 3.1f * r),
            StandType.Basket => new(Math.Min(0.04f + 4.2f * r, room), 0.045f + 3.1f * r, 0.055f + 3.5f * r),
            StandType.Crate => new(Math.Min(0.04f + 4.2f * r, room), (0.045f + 3.2f * r) * 1.3f, 0.045f + 3.2f * r),
            _ => new(0, r, r),
        };
    }

    public static ArrayMesh Build(StandType type, Color color, Size size, float trunk)
    {
        var kit = new MeshKit();
        switch (type)
        {
            case StandType.Metal: Metal(kit, color, size, trunk); break;
            case StandType.Pot: Pot(kit, color, size); break;
            case StandType.Basket: Basket(kit, color, size); break;
            case StandType.Crate: Crate(kit, color, size); break;
            // the trunk ends a little above the floor: this is its foot
            default: kit.Use(Stuff.WoodY, color); kit.Lathe(new Vector2[] { new(trunk * 1.12f, 0), new(trunk * 1.02f, 0.02f), new(trunk * 0.99f, 0.06f) }, 24); break;
        }
        return kit.ToMesh();
    }

    // thickness of the metal stand's legs
    private static float Bar(float trunk) => 0.006f + trunk * 0.12f;

    // a cast bowl on four curved legs; screws hold the trunk
    private static void Metal(MeshKit kit, Color color, Size size, float trunk)
    {
        float h = size.Height, body = size.Body, foot = size.Foot, bar = Bar(trunk);
        kit.Use(Stuff.Glaze, color);
        kit.Lathe(new Vector2[] { new(0, 0.18f * h), new(body * 0.8f, 0.18f * h), new(body * 1.05f, 0.32f * h), new(body * 1.08f, 0.6f * h), new(body, 0.88f * h),
            new(body * 1.14f, 0.93f * h), new(body * 1.16f, 0.97f * h), new(body * 1.1f, h), new(body * 0.96f, h), new(body * 0.94f, 0.7f * h), new(0, 0.7f * h) }, 32);
        for (int i = 0; i < 4; i++)
        {
            var way = TreeShape.Direction(Mathf.Pi / 4 + i * Mathf.Pi / 2);
            Vector3 P(float r, float y) => way * r + Vector3.Up * y;
            var leg = new List<Vector3>();
            for (int k = 0; k <= 10; k++)
            {
                float t = k / 10f;
                leg.Add(P(Mathf.Lerp(body, foot * 0.92f, t), Mathf.Lerp(0.78f * h, bar, Mathf.SmoothStep(0, 1, Mathf.Pow(t, 0.8f)))));
            }
            // the foot curls up at its end
            leg.Add(P(foot * 0.98f, bar * 1.3f)); leg.Add(P(foot, bar * 2.6f)); leg.Add(P(foot * 0.965f, bar * 3.4f));
            kit.Tube(leg, new[] { bar * 1.25f, bar * 1.2f, bar * 1.15f, bar * 1.1f, bar * 1.05f, bar, bar, bar, bar, bar, bar, bar * 0.95f, bar * 0.8f, bar * 0.7f }, 10);
            // a scroll between leg and bowl
            var scroll = new List<Vector3>();
            for (int k = 0; k <= 12; k++)
            {
                float a = Mathf.Pi * 1.6f * k / 12;
                scroll.Add(P(Mathf.Lerp(body, foot, 0.3f) + 0.12f * h * Mathf.Cos(a), 0.30f * h + 0.13f * h * Mathf.Sin(a)));
            }
            kit.Tube(scroll, new[] { bar * 0.55f }, 6);
        }
        kit.Use(Stuff.Metal, "c9a15a");
        for (int i = 0; i < 4; i++)
        {
            var way = TreeShape.Direction(i * Mathf.Pi / 2); float y = 0.86f * h, end = body + 0.03f + trunk * 0.5f;
            var across = way.Cross(Vector3.Up);
            kit.Tube(new[] { way * trunk * 0.9f + Vector3.Up * y, way * end + Vector3.Up * y }, new[] { bar * 0.5f }, 8);
            kit.Tube(new[] { way * end + across * bar * 1.9f + Vector3.Up * y, way * end - across * bar * 1.9f + Vector3.Up * y }, new[] { bar * 0.6f }, 8);
        }
    }

    // a tapered glazed pot with earth and moss
    private static void Pot(MeshKit kit, Color color, Size size)
    {
        float h = size.Height, low = size.Foot, top = size.Body;
        kit.Use(Stuff.Glaze, color);
        kit.Lathe(new Vector2[] { new(0, 0.002f), new(low * 0.97f, 0.002f), new(low, 0.012f), new(Mathf.Lerp(low, top, 0.45f), 0.40f * h),
            new(Mathf.Lerp(low, top, 0.80f), 0.78f * h), new(top * 0.93f, 0.80f * h), new(top, 0.82f * h), new(top * 1.02f, 0.9f * h), new(top, 0.985f * h),
            new(top * 0.97f, h), new(top * 0.92f, 0.99f * h), new(top * 0.9f, 0.8f * h) }, 48);
        kit.Use(Stuff.Glaze, color.Lightened(0.25f));
        for (int i = 0; i < 2; i++)
        {
            float t = 0.5f + 0.08f * i, r = Mathf.Lerp(low, top, 0.1f + 0.78f * t) + 0.002f;
            kit.Lathe(new Vector2[] { new(r - 0.004f, (t - 0.012f) * h), new(r + 0.002f, t * h), new(r - 0.003f, (t + 0.012f) * h) }, 48);
        }
        Earth(kit, top * 0.92f, 0.88f * h);
    }

    private static void Earth(MeshKit kit, float radius, float y)
    {
        kit.Use(Stuff.Earth, "4a3524");
        kit.Lathe(new Vector2[] { new(radius, y), new(radius * 0.6f, y + radius * 0.05f), new(0, y + radius * 0.10f) }, 24);
        var rng = new Rng(3);
        for (int i = 0; i < 16; i++)
        {
            float a = rng.Value * Mathf.Tau, r = radius * rng.Range(0.45f, 0.9f), s = radius * rng.Range(0.1f, 0.2f);
            kit.Use(Stuff.Earth, rng.Chance(0.5f) ? "5d7a35" : "48642c");
            kit.Ellipsoid(TreeShape.Direction(a) * r + Vector3.Up * (y + radius * 0.02f), new Vector3(s, s * 0.45f, s), 9, 5);
        }
    }

    // willow rods woven around uprights, two twisted rims and handles
    private static void Basket(MeshKit kit, Color color, Size size)
    {
        float h = size.Height, low = size.Foot, top = size.Body, rod = Math.Max(h / 30, 0.0035f);
        int stakes = Math.Max(Mathf.RoundToInt(Mathf.Pi * top / (rod * 7)), 7) * 2, rows = Mathf.RoundToInt((h - 4 * rod) / (rod * 1.75f));
        var rng = new Rng(5);
        float RadiusAt(float y) => Mathf.Lerp(low, top, Mathf.Pow(y / h, 0.8f));
        kit.Use(Stuff.Fabric, color.Darkened(0.55f));
        kit.Lathe(new Vector2[] { new(low - rod, 0.002f), new(RadiusAt(h * 0.5f) - rod * 0.8f, h * 0.5f), new(top - rod * 0.8f, h - rod) }, 32);
        // each round passes the uprights on the other side than the one below it
        int around = stakes * 4;
        for (int row = 0; row < rows; row++)
        {
            float y = 2.2f * rod + row * rod * 1.75f, r = RadiusAt(y);
            var path = new Vector3[around];
            for (int i = 0; i < around; i++) path[i] = TreeShape.Direction(Mathf.Tau * i / around) * (r + rod * 0.75f * Mathf.Cos(Mathf.Pi * i / 4 + row * Mathf.Pi)) + Vector3.Up * y;
            kit.Use(Stuff.Fabric, color.Lerp(row % 6 == 5 ? Colors.Black : Colors.White, row % 6 == 5 ? 0.35f : rng.Value * 0.16f));
            kit.Tube(path, new[] { rod }, 5, closed: true);
        }
        kit.Use(Stuff.Fabric, color.Darkened(0.15f));
        foreach (float y in new[] { rod, h - rod })
            for (int strand = 0; strand < 2; strand++)
            {
                var path = new Vector3[72];
                for (int i = 0; i < 72; i++)
                {
                    float a = Mathf.Tau * i / 72, twist = a * 18 + strand * Mathf.Pi;
                    path[i] = TreeShape.Direction(a) * (RadiusAt(y) + rod * 0.8f * Mathf.Cos(twist)) + Vector3.Up * (y + rod * 0.8f * Mathf.Sin(twist));
                }
                kit.Tube(path, new[] { rod * 1.05f }, 6, closed: true);
            }
        foreach (int s in new[] { -1, 1 })
        {
            var handle = new Vector3[13];
            for (int i = 0; i < 13; i++)
            {
                float t = i / 12f * Mathf.Pi;
                handle[i] = new Vector3(s * (top + rod + h * 0.05f * Mathf.Sin(t)), h - rod + h * 0.24f * Mathf.Sin(t), Mathf.Cos(t) * top * 0.38f);
            }
            kit.Tube(handle, new[] { rod * 1.3f }, 7);
        }
        Earth(kit, top * 0.95f, 0.86f * h);
    }

    // boards nailed to corner posts
    private static void Crate(MeshKit kit, Color color, Size size)
    {
        float h = size.Height, half = size.Body, thick = Math.Max(half * 0.07f, 0.006f);
        int boards = 3; float gap = h * 0.03f, board = (h - (boards - 1) * gap) / boards;
        var rng = new Rng(9);
        for (int i = 0; i < boards; i++)
            foreach (int s in new[] { -1, 1 })
            {
                float y = i * (board + gap);
                kit.Use(Stuff.WoodX, color.Lightened(rng.Value * 0.12f)); kit.Block(rng.Around(thick * 0.2f), y, s * half, half * 2 + thick, board, thick, thick * 0.2f);
                kit.Use(Stuff.WoodZ, color.Lightened(rng.Value * 0.12f)); kit.Block(s * half, y, rng.Around(thick * 0.2f), thick, board, half * 2 - thick, thick * 0.2f);
            }
        foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
        {
            kit.Use(Stuff.WoodY, color.Darkened(0.12f));
            kit.Block(x * (half - thick * 0.6f), 0, z * (half + thick), thick * 2.4f, h, thick, thick * 0.2f);
            kit.Use(Stuff.Metal, "4a4642");
            for (int i = 0; i < boards; i++) kit.Ellipsoid(new(x * (half - thick * 0.6f), i * (board + gap) + board / 2, z * (half + thick * 1.5f)),
                new Vector3(1, 1, 0.5f) * thick * 0.32f, 8, 5);
        }
        kit.Use(Stuff.Earth, "3a2a1c"); kit.Quad(new(-half, 0.8f * h, -half), new(half, 0.8f * h, -half), new(half, 0.8f * h, half), new(-half, 0.8f * h, half), Vector3.Up);
        Earth(kit, half * 0.97f, 0.82f * h);
        // straw sticks out at the top
        for (int i = 0; i < 70; i++)
        {
            float a = rng.Value * Mathf.Tau, r = half * rng.Range(0.55f, 0.95f); var p = TreeShape.Direction(a) * r + Vector3.Up * 0.83f * h;
            var way = (rng.Direction() + Vector3.Up * 0.5f).Normalized() * half * 0.3f;
            kit.Use(Stuff.Fabric, i % 3 == 0 ? "a88a4a" : "d2b670"); kit.Tube(new[] { p - way * 0.5f, p + way * 0.5f }, new[] { 0.0012f + half * 0.004f }, 3, caps: false);
        }
    }

    /// <summary>Snow heaped around a trunk that grows out of the ground.</summary>
    public static ArrayMesh SnowMound(float trunk)
    {
        var kit = new MeshKit();
        float r = trunk * 3 + 0.16f, h = trunk * 0.8f + 0.03f;
        var profile = new Vector2[13];
        for (int i = 0; i <= 12; i++)
        {
            float t = i / 12f;
            profile[i] = new(r * (1 - t) + trunk * 0.7f * t, h * Mathf.SmoothStep(0, 1, t) * (1 - 0.25f * Mathf.SmoothStep(0.8f, 1, t)) + 0.001f);
        }
        kit.Lathe(profile, 32);
        return kit.ToMesh();
    }

    /// <summary>A round cloth: draped over the foot of the stand, then lying on the floor in radial folds.</summary>
    public static ArrayMesh Skirt(StandType stand, Size size, float trunk, float radius, int seed)
    {
        const int around = 200, rings = 30;
        var rng = new Rng(seed, 7);
        float hole = stand switch { StandType.Metal => size.Body * 1.05f, StandType.None => size.Body * 0.9f, StandType.Crate => size.Body * 0.9f, _ => size.Foot * 0.93f };
        float rise = stand == StandType.None ? 0.03f : 0.022f, bar = Bar(trunk);
        float p1 = rng.Value * 6, p2 = rng.Value * 6, p3 = rng.Value * 6;
        int folds = Mathf.Clamp(Mathf.RoundToInt(9 + radius * 9), 10, 21);
        float Height(float a, float r)
        {
            float t = Mathf.Clamp((r - hole) / (radius - hole), 0, 1), drape = rise * (1 - Mathf.SmoothStep(hole, hole + 0.1f, r));
            if (stand == StandType.Metal)
            {
                // over the legs and their curled feet, sinking a little between them
                float leg = Mathf.SmoothStep(0, 1, Mathf.Pow(Mathf.Clamp((r - size.Body) / (size.Foot * 0.92f - size.Body), 0, 1), 0.8f)), along = 0.5f - 0.5f * Mathf.Cos(4 * a);
                drape = Mathf.Lerp(0.78f * size.Height + 2.2f * bar, 5f * bar, leg) * (1 - Mathf.SmoothStep(size.Foot * 1.02f, size.Foot * 1.02f + 0.13f, r))
                    * Mathf.Lerp(1 - 0.5f * Mathf.SmoothStep(size.Body, size.Foot, r), 1, along);
            }
            float wave = 0.5f + 0.5f * Mathf.Sin(folds * a + p1 + 0.9f * Mathf.Sin(2 * a + p2) + 0.7f * Mathf.Sin(3 * a + p3)), slow = 0.6f + 0.4f * Mathf.Sin(5 * a + p2);
            return 0.003f + drape + wave * wave * slow * Mathf.SmoothStep(0.05f, 0.75f, t) * (0.012f + 0.014f * radius) * (1 - 0.35f * Mathf.SmoothStep(0.85f, 1, t));
        }
        var kit = new MeshKit();
        for (int i = 0; i <= rings + 1; i++)
        {
            // the last ring folds down to the floor
            float t = Math.Min(i, rings) / (float)rings, r = Mathf.Lerp(hole, radius, Mathf.Pow(t, 0.85f));
            for (int j = 0; j <= around; j++)
            {
                float a = Mathf.Tau * j / around, h = Height(a, r); var way = TreeShape.Direction(a);
                if (i > rings) { kit.Vertex(way * (radius + 0.004f) + Vector3.Up * 0.0005f, way + Vector3.Up * 0.4f, new(j / (float)around, 1)); continue; }
                float dr = (Height(a, r + 0.004f) - Height(a, r - 0.004f)) / 0.008f, da = (Height(a + 0.01f, r) - Height(a - 0.01f, r)) / (0.02f * r);
                kit.Vertex(way * r + Vector3.Up * h, Vector3.Up - way * dr - TreeShape.Direction(a + Mathf.Pi / 2) * da, new(j / (float)around, r / radius));
            }
        }
        for (int i = 0; i <= rings; i++) for (int j = 0; j < around; j++)
        {
            int k = i * (around + 1) + j;
            kit.Triangle(k, k + 1, k + around + 1); kit.Triangle(k + 1, k + around + 2, k + around + 1);
        }
        return kit.ToMesh();
    }
}
