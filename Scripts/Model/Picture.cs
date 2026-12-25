using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace ChristmasTree;

/// <summary>A texture of a model, painted by a function when the file is written. Colours are linear, in a Vector3 or with their opacity in a Vector4.</summary>
public class Picture
{
    public string Name { get; }
    public int Width { get; protected set; }
    public int Height { get; protected set; }
    public bool HasAlpha { get; init; }
    /// <summary>What the UVs of the pieces are multiplied with.</summary>
    public virtual Vector2 UvScale => Vector2.One;

    private readonly Func<float, float, Vector4> _paint;

    /// <summary>"paint" gets places in pixels.</summary>
    public Picture(string name, int width, int height, Func<float, float, Vector4> paint) { Name = name; Width = width; Height = height; _paint = paint; }

    protected virtual void Fill(byte[] data)
    {
        // four samples for each pixel keep the edges of patterns smooth
        Parallel.For(0, Height, y =>
        {
            for (int x = 0; x < Width; x++)
            {
                var sum = Vector4.Zero;
                for (int s = 0; s < 4; s++) { var c = _paint(x + 0.25f + 0.5f * (s & 1), y + 0.25f + 0.5f * (s >> 1)); sum += c; }
                Set(data, y * Width + x, new Vector3(sum.X, sum.Y, sum.Z) / 4, sum.W / 4);
            }
        });
    }

    protected static void Set(byte[] data, int pixel, Vector3 color, float alpha = 1)
    {
        for (int i = 0; i < 3; i++) data[pixel * 4 + i] = Encoded(color[i]);
        data[pixel * 4 + 3] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp(alpha, 0, 1));
    }

    private static byte Encoded(float c)
    {
        c = Mathf.Clamp(c, 0, 1);
        return (byte)Mathf.RoundToInt(255 * (c <= 0.0031308f ? 12.92f * c : 1.055f * Mathf.Pow(c, 1 / 2.4f) - 0.055f));
    }

    public virtual byte[] ToPng()
    {
        var data = new byte[Width * Height * 4];
        Fill(data);
        using var image = Image.CreateFromData(Width, Height, false, Image.Format.Rgba8, data);
        if (!HasAlpha) image.Convert(Image.Format.Rgb8);
        return image.SavePngToBuffer();
    }
}

/// <summary>
/// Short ramps of colours for everything without a pattern: from black to a colour, or whatever a function says. A vertex points
/// to a place on a ramp, so shades between vertices come out right, and one picture is enough for the whole model.
/// </summary>
public sealed class Shades() : Picture("Colors", 256, 1, null)
{
    private const int Steps = 16, Columns = 16;

    private readonly Dictionary<object, int> _ids = new();
    private readonly List<Func<float, Vector3>> _ramps = new();

    /// <summary>The ramp of a key; "tone" gives its colours for 0..1 when it is new.</summary>
    public int Ramp(object key, Func<float, Vector3> tone)
    {
        if (_ids.TryGetValue(key, out int id)) return id;
        _ramps.Add(tone);
        return _ids[key] = _ramps.Count - 1;
    }

    public static Vector2 At(int ramp, float along) => new(ramp % Columns * Steps + 0.5f + (Steps - 1) * Mathf.Clamp(along, 0, 1), ramp / Columns + 0.5f);

    /// <summary>The ramp from black to the brightest shade of a colour, and the place of the colour on it.</summary>
    public (int Ramp, float Along) Tone(Vector3 color)
    {
        float most = Math.Max(Math.Max(color.X, color.Y), Math.Max(color.Z, 1e-5f));
        Vector3 full = color / most;
        var key = (Fine(full.X), Fine(full.Y), Fine(full.Z));
        return (Ramp(key, t => full * t), Math.Min(most, 1));

        static int Fine(float c) => Mathf.RoundToInt(Mathf.Sqrt(Math.Max(c, 0)) * 100);
    }

    public override Vector2 UvScale => new(1f / Width, 1f / Rows);
    private int Rows => (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max((_ramps.Count + Columns - 1) / Columns, 1));

    protected override void Fill(byte[] data)
    {
        for (int i = 0; i < _ramps.Count; i++)
            for (int s = 0; s < Steps; s++) Set(data, i / Columns * Width + i % Columns * Steps + s, _ramps[i](s / (Steps - 1f)));
    }

    public override byte[] ToPng() { Height = Rows; return base.ToPng(); }
}
