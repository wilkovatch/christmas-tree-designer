using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>
/// How much of the surroundings a place inside the tree still sees: a coarse grid holds how much foliage there is, and
/// a few rays add up what lies in their way.
/// </summary>
public sealed class Openness
{
    private readonly float[] _grid;
    private readonly float _cell;
    private readonly int _wide, _high;
    private readonly float _half;

    private const int Steps = 6;

    public Openness(TreeShape shape, List<Twig> twigs)
    {
        _cell = 0.055f * shape.DetailScale;
        _half = shape.MaxRadius + 3 * _cell;
        _wide = (int)(2 * _half / _cell) + 2; _high = (int)((shape.Height + 0.2f) / _cell) + 2;
        _grid = new float[_wide * _wide * _high];
        float piece = TwigMesh.Piece * shape.DetailScale;
        foreach (var twig in twigs)
        {
            int i = Index((twig.From + twig.To) / 2);
            if (i >= 0) _grid[i] += (twig.To - twig.From).Length() / piece;
        }
    }

    /// <summary>1 on the outside of the tree, near 0 deep inside.</summary>
    public float At(Vector3 point)
    {
        var outward = new Vector3(point.X, 0, point.Z);
        outward = outward.LengthSquared() > 1e-6f ? outward.Normalized() : Vector3.Right;
        var side = outward.Cross(Vector3.Up);
        return 0.30f * Ray(point, outward) + 0.26f * Ray(point, (outward + Vector3.Up).Normalized()) + 0.12f * Ray(point, (outward + side).Normalized())
            + 0.12f * Ray(point, (outward - side).Normalized()) + 0.10f * Ray(point, Vector3.Up) + 0.10f * Ray(point, (outward + 0.7f * Vector3.Down).Normalized());
    }

    /// <summary>How freely snow falls onto a place.</summary>
    public float ToSky(Vector3 point) => 0.5f * Ray(point, Vector3.Up) + 0.5f * Ray(point, (Vector3.Up + 0.4f * new Vector3(point.X, 0, point.Z).Normalized()).Normalized());

    private float Ray(Vector3 from, Vector3 way)
    {
        float sum = 0;
        for (int k = 1; k <= Steps; k++)
        {
            int i = Index(from + way * ((k + 0.35f) * _cell));
            if (i >= 0) sum += _grid[i];
        }
        return Mathf.Exp(-0.42f * sum);
    }

    private int Index(Vector3 p)
    {
        int x = (int)((p.X + _half) / _cell), y = (int)(p.Y / _cell), z = (int)((p.Z + _half) / _cell);
        return x < 0 || y < 0 || z < 0 || x >= _wide || y >= _high || z >= _wide ? -1 : x + _wide * (z + _wide * y);
    }
}
