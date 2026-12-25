using System;
using Godot;

namespace ChristmasTree;

/// <summary>The functions of the shaders that decide about colours and shapes, for the 3D model: other programs do not have the shaders.</summary>
public static class ShaderMath
{
    public static float Smooth(float from, float to, float x) { float t = Mathf.Clamp((x - from) / (to - from), 0, 1); return t * t * (3 - 2 * t); }
    public static float Fract(float x) => x - Mathf.Floor(x);
    /// <summary>The distance from the middle of a repeated band, 0 to 0.5.</summary>
    public static float Wave(float x) => Math.Abs(Fract(x) - 0.5f);
    public static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
    public static Vector4 Solid(Vector3 color) => new(color.X, color.Y, color.Z, 1);
    public static Vector3 Linear(Color color) { var c = color.SrgbToLinear(); return new(c.R, c.G, c.B); }

    // --- foliage_common ---

    public static Vector3 Hash3(Vector3 p)
    {
        unchecked
        {
            uint x = (uint)Mathf.FloorToInt(p.X) * 1597334673u, y = (uint)Mathf.FloorToInt(p.Y) * 3812015801u, z = (uint)Mathf.FloorToInt(p.Z) * 2798796415u, n = x ^ y ^ z;
            return new(Part(n * 1597334673u), Part(n * 3812015801u), Part(n * 2798796415u));
        }

        static float Part(uint h) { unchecked { h ^= h >> 16; h *= 2654435769u; h ^= h >> 15; return h / 4294967295f; } }
    }

    public static float Noise(Vector3 p)
    {
        var i = p.Floor(); var f = p - i;
        f = f * f * (Vector3.One * 3 - 2 * f);
        float Row(float y, float z) => Mathf.Lerp(Hash3(i + new Vector3(0, y, z)).X, Hash3(i + new Vector3(1, y, z)).X, f.X);
        return Mathf.Lerp(Mathf.Lerp(Row(0, 0), Row(1, 0), f.Y), Mathf.Lerp(Row(0, 1), Row(1, 1), f.Y), f.Z);
    }

    /// <summary>The lumps of snow (foliage_snow).</summary>
    public static float Lump(Vector3 p) => Noise(p * 75) + 0.45f * Noise(p * 75 * 2.3f + Vector3.One * 5) - 0.72f;

    // --- ornament_common ---

    /// <summary>The share of the second colour in the pattern of an ornament. "q" is the place on the body, -1..1 from its middle; "up" how much
    /// it looks up (for snow); "gap" the distance around it at this height.</summary>
    public static float PatternMask(Pattern pattern, OrnamentModel.Mappings mapping, Vector3 q, Vector2 flat, float up, float radius, Vector3 place, float seed)
    {
        bool isBall = mapping == OrnamentModel.Mappings.Ball, turned = isBall || mapping == OrnamentModel.Mappings.Turned;
        float around = Mathf.Atan2(q.Z, q.X) / Mathf.Tau, height = isBall ? Mathf.Asin(Mathf.Clamp(q.Y / Math.Max(q.Length(), 1e-4f), -1, 1)) / (Mathf.Pi / 2) : q.Y;
        switch (pattern)
        {
            case Pattern.Stripes:
            {
                float d = Wave(turned ? around * 10 : flat.X * 3 + 0.5f);
                return d < 0.16f || Math.Abs(d - 0.27f) < 0.022f ? 1 : 0;
            }
            case Pattern.Bands:
            {
                float d = Wave(height * 2 + 0.5f);
                return d < 0.15f || Math.Abs(d - 0.235f) < 0.022f ? 1 : 0;
            }
            case Pattern.Dots when isBall:
            {
                // rings of dots, as many in each as fit
                const float rows = 7, step = Mathf.Pi / rows;
                float row = Mathf.Floor(height * Mathf.Pi / 2 / step + rows / 2), middle = (row + 0.5f - rows / 2) * step, count = Math.Max(Mathf.Floor(Mathf.Tau * Mathf.Cos(middle) / step + 0.3f), 1);
                float shift = 0.5f * Mathf.PosMod(row, 2), angle = (Mathf.Floor(around * count + shift) + 0.5f - shift) / count * Mathf.Tau;
                return q.Normalized().DistanceTo(new(Mathf.Cos(angle) * Mathf.Cos(middle), Mathf.Sin(middle), Mathf.Sin(angle) * Mathf.Cos(middle))) < 0.135f ? 1 : 0;
            }
            case Pattern.Dots when turned:
            {
                const float rows = 3.2f, count = 7;
                float row = Mathf.Floor(q.Y * rows), y = (Fract(q.Y * rows) - 0.5f) / rows, gap = Mathf.Tau * radius / count;
                return new Vector2((Fract(around * count + 0.5f * Mathf.PosMod(row, 2)) - 0.5f) * gap, y).Length() < Math.Min(0.105f, gap * 0.33f) ? 1 : 0;
            }
            case Pattern.Dots:
            {
                float x = flat.X * 2.9f, y = flat.Y * 3.35f;
                x += 0.5f * Mathf.PosMod(Mathf.Floor(y), 2);
                return new Vector2((Fract(x) - 0.5f) / 2.9f, (Fract(y) - 0.5f) / 3.35f).Length() < 0.092f ? 1 : 0;
            }
            case Pattern.Swirl:
            {
                float d = Wave(turned ? around * 6 + height * 1.6f : Mathf.Atan2(flat.Y, flat.X) / Mathf.Tau * 6 + Mathf.Sqrt(flat.Length() + 0.02f) * 2.6f);
                return d < 0.17f || Math.Abs(d - 0.28f) < 0.024f ? 1 : 0;
            }
            case Pattern.Diamonds:
            {
                // on a ball the lozenges get smaller towards the poles instead of longer
                var uv = turned ? new Vector2(around * 10, (isBall ? Mathf.Log(Mathf.Tan(Mathf.Pi / 4 + Mathf.Clamp(height, -0.97f, 0.97f) * Mathf.Pi / 4)) : q.Y * 1.7f) * 10 / Mathf.Tau * 0.72f) : flat * new Vector2(2.4f, 1.7f);
                return Wave((uv.X + uv.Y) * 0.5f) > 0.25f == Wave((uv.X - uv.Y) * 0.5f) > 0.25f ? 1 : 0;
            }
            case Pattern.Snow:
            {
                // a cap on top and flakes in the air
                float n = Noise(place * 9 + Vector3.One * seed * 31) * 0.6f + Noise(place * 21 + Vector3.One * seed * 17) * 0.3f, drip = 0.34f + (n - 0.45f) * 0.75f;
                var cell = place * 8 + Vector3.One * seed * 7; var id = cell.Floor(); var h = Hash3(id + Vector3.One * 3);
                var off = cell - id - (Vector3.One * 0.32f + 0.36f * Hash3(id));
                return Math.Max(Smooth(drip - 0.03f, drip + 0.03f, up), off.Length() < 0.10f + 0.13f * h.X && h.Y > 0.35f ? 1 : 0);
            }
            default: return 0;
        }
    }

    /// <summary>The stripes of a candy cane along its length: the share of the second colour.</summary>
    public static float Candy(float x) => Wave(x) < 0.17f || Math.Abs(Wave(x) - 0.33f) < 0.03f ? 0 : 1;

    // --- base_gift ---

    /// <summary>How much print there is at a place (in metres) of wrapping paper.</summary>
    public static float Print(int pattern, Vector2 p)
    {
        Vector2 Grid(float x, float y) { var q = new Vector2(p.X / x, p.Y / y); q.X += 0.5f * Mathf.PosMod(Mathf.Floor(q.Y), 2); return new((Fract(q.X) - 0.5f) * x, (Fract(q.Y) - 0.5f) * y); }
        switch (pattern)
        {
            case 1: return Wave((p.X + p.Y) * 0.7071f / 0.034f) < 0.2f ? 1 : 0;
            case 2: return Grid(0.036f, 0.036f).Length() < 0.0072f ? 1 : 0;
            case 3:
            {
                var q = Grid(0.062f, 0.062f);
                float r = q.Length(), k = Mathf.Tau / 6, a = Math.Abs(Mathf.PosMod(Mathf.Atan2(q.Y, q.X), k) - k * 0.5f), x = Mathf.Cos(a) * r, y = Mathf.Sin(a) * r;
                return y < 0.0012f && r < 0.021f || Math.Abs(x * 0.5f + y * 0.866f - 0.010f) < 0.001f && r < 0.017f ? 1 : 0;
            }
            case 4:
            {
                var q = Grid(0.052f, 0.052f);
                float k = Mathf.Pi / 5, a = Math.Abs(Mathf.PosMod(Mathf.Atan2(q.X, q.Y), 2 * k) - k) / k;
                return q.Length() < Mathf.Lerp(0.0058f, 0.0135f, a) ? 1 : 0;
            }
            case 5:
            {
                float gx = Wave(p.X / 0.07f) * 0.07f, gy = Wave(p.Y / 0.07f) * 0.07f;
                return Math.Min((gx < 0.010f ? 0.45f : 0) + (gy < 0.010f ? 0.45f : 0) + (Math.Abs(gx - 0.023f) < 0.0011f || Math.Abs(gy - 0.023f) < 0.0011f ? 0.5f : 0), 1) * 0.8f;
            }
            case 6:
            {
                var q = Grid(0.044f, 0.058f);
                float y = (q.Y + 0.014f) / 0.032f, half = (0.0125f - 0.0085f * Mathf.Clamp(y, 0, 1)) * (1.15f - 0.55f * Fract(y * 3));
                return Math.Abs(q.X) < half && y is >= 0 and <= 1 || Math.Abs(q.X) < 0.0016f && Math.Abs(q.Y + 0.017f) < 0.0035f ? 1 : 0;
            }
            case 7: return Wave((p.Y + Wave(p.X / 0.036f) * 0.036f) / 0.030f) * 0.030f < 0.0042f ? 1 : 0;
            default: return 0;
        }
    }

    // --- base_skirt ---

    /// <summary>An embroidered snowflake around the origin.</summary>
    public static bool IsFlake(Vector2 p, float size)
    {
        float r = p.Length(), k = Mathf.Tau / 6, a = Math.Abs(Mathf.PosMod(Mathf.Atan2(p.Y, p.X) + k * 0.5f, k) - k * 0.5f), x = Mathf.Cos(a) * r, y = Mathf.Sin(a) * r;
        if (y < 0.0022f && x < size) return true;
        for (int i = 1; i <= 2; i++)
        {
            float bx = x - size * (0.28f + 0.27f * i), along = bx * 0.5f + y * 0.866f, off = Math.Abs(-bx * 0.866f + y * 0.5f);
            if (off < 0.002f && along >= 0 && along < size * (0.42f - 0.1f * i)) return true;
        }
        return false;
    }
}
