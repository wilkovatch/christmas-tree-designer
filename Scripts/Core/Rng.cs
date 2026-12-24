using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>Seeded random numbers, the same in every run (never use HashCode or Random.Shared for a design).</summary>
public sealed class Rng
{
    private readonly Random _random;
    public Rng(int seed, int stream = 0) { _random = new Random(Mix(seed, stream)); }

    public float Value => _random.NextSingle();
    public float Range(float min, float max) => min + (max - min) * _random.NextSingle();
    /// <summary>-size..size</summary>
    public float Around(float size) => size * (2 * _random.NextSingle() - 1);
    /// <summary>0..count-1</summary>
    public int Index(int count) => _random.Next(count);
    public bool Chance(float probability) => _random.NextSingle() < probability;
    public T Pick<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];
    public Vector3 Direction()
    {
        float y = Around(1), a = Range(0, Mathf.Tau), r = Mathf.Sqrt(1 - y * y);
        return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
    }

    public static int Mix(int a, int b)
    {
        unchecked
        {
            uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u;
            h ^= h >> 15; h *= 0xC2B2AE3Du; h ^= h >> 13;
            return (int)(h & 0x7FFFFFFF);
        }
    }
}
