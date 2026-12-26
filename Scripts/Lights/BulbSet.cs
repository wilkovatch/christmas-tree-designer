using System;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The bulbs of one string and how bright each is right now. The state lives in <see cref="Buffer"/>, the MultiMesh's own
/// layout: 12 numbers of transform, 4 of white (see <see cref="Instances.Many"/>), then the colour (linear) and the level of the light.
/// </summary>
public sealed class BulbSet
{
    public const int Stride = 20;
    private const int White = 12, Red = 16, Green = 17, Blue = 18, Level = 19;

    public readonly int Count;
    public readonly float[] Buffer;
    /// <summary>Middle of the luminous part, in metres.</summary>
    public readonly Vector3[] Position;
    /// <summary>Share of the tree's height, for the effects that travel up.</summary>
    public readonly float[] Height;
    /// <summary>Place along the string, in bulbs, for the effects that run along it.</summary>
    public readonly float[] Order;
    public readonly int[] ColorIndex;
    private readonly float[] _phase, _rate;
    private readonly Vector3[] _palette;
    private readonly LightEffect _effect;
    private readonly float _brightness;
    /// <summary>The level of a bulb that is fully on.</summary>
    public float Brightness => _brightness;

    public BulbSet(LightString options, int count, Rng rng)
    {
        Count = count; Buffer = new float[count * Stride];
        Position = new Vector3[count]; Height = new float[count]; Order = new float[count]; ColorIndex = new int[count];
        for (int i = 0; i < count; i++) Array.Fill(Buffer, 1, i * Stride + White, 4);
        _phase = new float[count]; _rate = new float[count];
        for (int i = 0; i < count; i++) { _phase[i] = rng.Value; _rate[i] = rng.Value; }
        _palette = Array.ConvertAll(options.Colors.ToArray(), c => { var l = c.SrgbToLinear(); return new Vector3(l.R, l.G, l.B); });
        _effect = options.Effect;
        // the picture's brightness grows slower than the light, as eyes do
        _brightness = Mathf.Pow(options.Brightness, 0.8f);
    }

    public bool IsAnimated => _effect != LightEffect.Steady && _brightness > 0 && Count > 0;

    /// <summary>The colour of a bulb times its level.</summary>
    public Vector3 Light(int bulb)
    {
        int k = bulb * Stride; float level = Buffer[k + Level];
        return new(Buffer[k + Red] * level, Buffer[k + Green] * level, Buffer[k + Blue] * level);
    }

    /// <summary>The colour of a bulb in the palette (linear), whatever the effect does.</summary>
    public Vector3 Tint(int bulb) => _palette[ColorIndex[bulb]];

    /// <summary>Which of the groups that switch together a bulb is in.</summary>
    public int Group(int bulb) => _effect != LightEffect.Blink ? 0 : _palette.Length == 1 ? (int)Order[bulb] & 1 : ColorIndex[bulb] % Groups;
    private int Groups => _palette.Length > 2 ? 3 : 2;

    private void Set(int bulb, Vector3 color, float level)
    {
        int k = bulb * Stride;
        Buffer[k + Red] = color.X; Buffer[k + Green] = color.Y; Buffer[k + Blue] = color.Z; Buffer[k + Level] = level * _brightness;
    }

    private static float Fraction(float x) => x - MathF.Floor(x);
    private static float Smooth(float x) { x = Math.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

    // a random number for a bulb and a cycle
    private static float Chance(int bulb, int cycle)
    {
        uint h = unchecked((uint)bulb * 0x9E3779B1u ^ (uint)cycle * 0x85EBCA77u);
        h ^= h >> 15; h *= 0xC2B2AE3Du; h ^= h >> 13;
        return (h & 0xFFFF) / 65536f;
    }

    /// <summary>Sets the state of every bulb at a time in seconds, at normal speed.</summary>
    public void Apply(double seconds)
    {
        float t = (float)seconds;
        for (int i = 0; i < Count; i++)
        {
            var color = _palette[ColorIndex[i]];
            float level = 1, phase = _phase[i], rate = _rate[i];
            switch (_effect)
            {
                case LightEffect.Twinkle:
                {
                    // each bulb dims and comes back once in a while, at its own pace
                    float x = Fraction(t * (0.16f + 0.2f * rate) + phase) / 0.45f;
                    if (x < 1) { float dip = MathF.Sin(MathF.PI * x); level = 1 - 0.93f * dip * dip; }
                    break;
                }
                case LightEffect.Blink:
                {
                    // one group after the other, each fading in and out for a moment like real filaments
                    float x = Fraction(t * 0.45f - Group(i) / (float)Groups) * Groups;
                    level = 1.25f * Math.Min(Smooth(x / 0.10f), 1 - Smooth((x - 1) / 0.16f));
                    break;
                }
                case LightEffect.Chase:
                {
                    // the head runs along the string and leaves a tail
                    float behind = Fraction(t * 0.55f - Order[i] / 10f);
                    level = 0.05f + 1.25f * (behind < 0.06f ? behind / 0.06f : MathF.Pow(1 - (behind - 0.06f) / 0.94f, 3.2f));
                    break;
                }
                case LightEffect.Fade:
                {
                    if (_palette.Length == 1) { level = 0.04f + 0.96f * (0.5f + 0.5f * MathF.Cos(t * 1.1f)); break; }
                    float x = ColorIndex[i] + t * 0.25f; int k = (int)x;
                    float mix = Smooth((x - k - 0.3f) / 0.7f);
                    color = _palette[k % _palette.Length].Lerp(_palette[(k + 1) % _palette.Length], mix);
                    level = 1 - 0.55f * 4 * mix * (1 - mix);
                    break;
                }
                case LightEffect.Wave:
                {
                    float x = (Fraction(Height[i] * 0.85f - t * 0.28f) - 0.5f) / 0.17f;
                    level = 0.05f + 1.2f * MathF.Exp(-x * x);
                    break;
                }
                case LightEffect.Sparkle:
                {
                    float x = t * (0.5f + 0.25f * rate) + phase; int cycle = (int)x; x -= cycle;
                    level = 0.3f;
                    if (x < 0.16f && Chance(i, cycle) < 0.45f)
                    {
                        float flash = 1 - x / 0.16f; flash *= flash;
                        level += 2.4f * flash; color = color.Lerp(Vector3.One, 0.85f * MathF.Sqrt(flash));
                    }
                    break;
                }
                case LightEffect.Candlelight:
                {
                    // a slow sway, a quick tremble and now and then a draught
                    float own = phase * 40, draught = Smooth((MathF.Sin(t * (0.7f + 0.5f * rate) + own * 3) - 0.8f) / 0.2f);
                    level = 0.86f + 0.12f * MathF.Sin(t * (2.6f + rate) + own) + 0.09f * MathF.Sin(t * (8.3f + 3 * rate) + own * 2) + 0.05f * MathF.Sin(t * 19 + own * 5);
                    level *= 1 - 0.55f * draught * (0.7f + 0.3f * MathF.Sin(t * 14 + own));
                    color = new(color.X, color.Y * (0.72f + 0.28f * Math.Min(level, 1)), color.Z * (0.5f + 0.5f * Math.Min(level, 1)));
                    break;
                }
            }
            Set(i, color, level);
        }
    }
}
