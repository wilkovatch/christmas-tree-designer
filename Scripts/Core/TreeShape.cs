using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>A main branch: a curve from the trunk to its tip.</summary>
public sealed class Branch
{
    /// <summary>Points from the trunk to the tip, evenly spaced, in metres.</summary>
    public Vector3[] Points;
    public float Length, Angle;
    /// <summary>Thickness of the wood at the trunk; it thins to about a fifth at the tip.</summary>
    public float BaseRadius;
    /// <summary>Height of the tip as a share of the foliage: 0 at the bottom, 1 at the top.</summary>
    public float Height;

    public Vector3 At(float t)
    {
        float x = Mathf.Clamp(t, 0, 1) * (Points.Length - 1);
        int i = Math.Min((int)x, Points.Length - 2);
        return Points[i].Lerp(Points[i + 1], x - i);
    }

    public Vector3 Tangent(float t)
    {
        int i = Math.Min((int)(Mathf.Clamp(t, 0, 1) * (Points.Length - 1)), Points.Length - 2);
        return (Points[i + 1] - Points[i]).Normalized();
    }
}

/// <summary>A straight piece of a needled shoot (needles grow all along it).</summary>
public struct Twig
{
    public Vector3 From, To;
    /// <summary>The upper side of the shoot, perpendicular to it.</summary>
    public Vector3 Up;
    /// <summary>0 at the trunk, 1 at the outside of the tree: young, lighter needles are at 1.</summary>
    public float Reach;
    /// <summary>The last piece of its shoot: its needles close over the end.</summary>
    public bool IsEnd;
    /// <summary>Index in <see cref="TreeShape.Branches"/>.</summary>
    public int Branch;
}

/// <summary>A place on the wood where something can hang.</summary>
public struct HangPoint
{
    public Vector3 Position;
    /// <summary>Horizontal, away from the trunk.</summary>
    public Vector3 Outward;
    /// <summary>Share of the foliage's height: 0 at the bottom, 1 at the top.</summary>
    public float Height;
    public float Angle;
    /// <summary>0 at the outside of the tree, 1 at the trunk.</summary>
    public float Depth;
}

/// <summary>One cone of a paper tree.</summary>
public struct PaperTier { public float Bottom, Top, BottomRadius, TopRadius, Turn; }

/// <summary>One slat of a wooden tree: horizontal, through the trunk, Length long in the direction Angle.</summary>
public struct Plank { public float Y, Length, Angle, Thickness; }

/// <summary>
/// The skeleton of a tree: where its branches and twigs are, where its surface is and where things can hang. The
/// foliage, ornaments, lights and garlands are all placed from it. The trunk stands on the floor at the origin, along
/// +Y; lengths are metres. Angles go around the trunk as in <see cref="Direction"/>.
/// </summary>
public sealed class TreeShape
{
    public TreeOptions Options { get; internal set; }
    /// <summary>Total height, without the topper.</summary>
    public float Height { get; private set; }
    /// <summary>Where the foliage begins and ends.</summary>
    public float Bottom { get; private set; }
    public float Top { get; private set; }
    public float TrunkRadius { get; private set; }
    /// <summary>Where the topper sits.</summary>
    public Vector3 Tip => new(0, Height, 0);
    /// <summary>Size of the twigs and needles relative to those of a 2.2 m tree (large trees have larger ones to keep the count down).</summary>
    public float DetailScale { get; private set; }
    /// <summary>The largest radius of the foliage.</summary>
    public float MaxRadius { get; private set; }

    public List<Branch> Branches { get; } = new();
    /// <summary>Only the needled types (Fir, Spruce, Pine, Tinsel) have twigs.</summary>
    public List<Twig> Twigs { get; } = new();
    public List<HangPoint> HangPoints { get; } = new();
    public List<PaperTier> Tiers { get; } = new();
    public List<Plank> Planks { get; } = new();

    private const int MapAngles = 72, MapHeights = 80, MaxTwigs = 9000;
    private readonly float[,] _radius = new float[MapHeights + 1, MapAngles];

    public static bool HasNeedles(TreeStyle style) => style is TreeStyle.Fir or TreeStyle.Spruce or TreeStyle.Pine or TreeStyle.Tinsel;

    /// <summary>The horizontal direction of an angle around the trunk.</summary>
    public static Vector3 Direction(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
    public static float AngleOf(Vector3 position) => Mathf.Atan2(position.Z, position.X);

    public static TreeShape Build(TreeOptions options)
    {
        var shape = new TreeShape { Options = options, Height = options.Height };
        shape.Bottom = Math.Min(options.Trunk, options.Height * 0.6f);
        shape.Top = options.Height;
        shape.TrunkRadius = 0.012f + 0.016f * options.Height;
        shape.DetailScale = Mathf.Clamp(Mathf.Pow(options.Height / 2.2f, 0.6f), 0.55f, 1.4f);
        if (options.Style == TreeStyle.Paper) shape.BuildPaper();
        else if (options.Style == TreeStyle.Planks) shape.BuildPlanks();
        else shape.BuildNeedled();
        for (int i = 0; i <= MapHeights; i++) for (int j = 0; j < MapAngles; j++) shape.MaxRadius = Math.Max(shape.MaxRadius, shape._radius[i, j]);
        return shape;
    }

    /// <summary>The height in metres of a share of the foliage (0 bottom, 1 top).</summary>
    public float Y(float height) => Mathf.Lerp(Bottom, Top, height);
    public float HeightOf(float y) => Mathf.Clamp((y - Bottom) / Math.Max(Top - Bottom, 0.001f), 0, 1);

    /// <summary>The radius the options ask for at a height share, before any irregularity.</summary>
    public float Envelope(float height)
    {
        float t = Mathf.Clamp(height, 0, 1), f = Options.Fullness;
        float r = Mathf.Pow(1 - t, f >= 0 ? 1 / (1 + 1.1f * f) : 1 - 0.8f * f);
        r *= Mathf.Lerp(0.82f, 1, Mathf.SmoothStep(0, 0.12f, t));
        return Math.Max(r * Options.Width / 2, 0.015f);
    }

    /// <summary>The radius of the foliage's outside at a height share and an angle.</summary>
    public float Radius(float height, float angle)
    {
        float y = Mathf.Clamp(height, 0, 1) * MapHeights, x = Mathf.PosMod(angle / Mathf.Tau, 1f) * MapAngles;
        int i = Math.Min((int)y, MapHeights - 1), j = (int)x % MapAngles, k = (j + 1) % MapAngles;
        float u = x - (int)x, v = y - i;
        return Mathf.Lerp(Mathf.Lerp(_radius[i, j], _radius[i, k], u), Mathf.Lerp(_radius[i + 1, j], _radius[i + 1, k], u), v);
    }

    /// <summary>A point of the surface, moved towards the trunk by the share depth of the radius.</summary>
    public Vector3 SurfacePoint(float height, float angle, float depth = 0) => Direction(angle) * Radius(height, angle) * (1 - depth) + Vector3.Up * Y(height);

    /// <summary>The outward direction of the (smoothed) surface.</summary>
    public Vector3 SurfaceNormal(float height, float angle)
    {
        const float e = 0.04f;
        float slope = (Radius(height + e, angle) - Radius(height - e, angle)) / ((Mathf.Min(height + e, 1) - Mathf.Max(height - e, 0)) * (Top - Bottom));
        return (Direction(angle) - Vector3.Up * slope).Normalized();
    }

    /// <summary>Where a ray first meets the tree's surface. The direction is normalized.</summary>
    public bool Raycast(Vector3 origin, Vector3 direction, out float height, out float angle, out Vector3 point)
    {
        const float step = 0.01f;
        for (float d = 0; d < 30; )
        {
            point = origin + direction * d;
            float r = new Vector2(point.X, point.Z).Length();
            if (r > MaxRadius + 0.1f) { d += Math.Max(r - MaxRadius - 0.1f, step); continue; }
            if (point.Y >= Bottom && point.Y <= Top)
            {
                height = HeightOf(point.Y); angle = AngleOf(point);
                if (r <= Radius(height, angle)) return true;
            }
            d += step;
        }
        height = angle = 0; point = default;
        return false;
    }

    // --- needled trees ---

    private void BuildNeedled()
    {
        var rng = new Rng(Options.Seed, 1);
        float wild = Options.Irregularity, foliage = Top - Bottom;
        // the style's habit: how steep the branches are at the bottom and at the top, how their tips turn, how long the side shoots are
        (float low, float high, float curl, float side) = Options.Style switch
        {
            TreeStyle.Spruce => (2f, 48f, 0.10f, 0.40f),
            TreeStyle.Pine => (22f, 62f, 0.16f, 0.34f),
            TreeStyle.Tinsel => (12f, 45f, 0.02f, 0.34f),
            _ => (6f, 50f, 0.06f, 0.46f),
        };
        float turn = rng.Range(0, Mathf.Tau);
        for (int layer = 0; layer < Options.Layers; layer++)
        {
            // layers get closer to each other towards the top
            float t = Mathf.Pow((layer + 0.35f) / Options.Layers, 0.92f) * 0.97f;
            float around = Mathf.Tau * Envelope(t);
            int count = Math.Clamp(Mathf.RoundToInt(Options.Density * (4.5f + around / (0.30f * DetailScale))), 3, 40);
            turn += Mathf.Pi / count + rng.Around(0.35f * wild);
            for (int i = 0; i < count; i++)
            {
                float height = Mathf.Clamp(t + rng.Around(0.45f * wild / Options.Layers) + rng.Around(0.004f), 0, 0.985f);
                float angle = turn + Mathf.Tau * i / count + rng.Around(0.5f * wild * Mathf.Tau / count);
                float reach = Envelope(height) * (1 + rng.Around(0.05f) - wild * 0.32f * rng.Value * rng.Value + wild * 0.12f * rng.Around(1));
                float slope = Mathf.Lerp(low, high, Mathf.Pow(height, 1.4f)) - Options.Droop + rng.Around(10 * wild);
                AddBranch(height, angle, Math.Max(reach, 0.02f), Mathf.Clamp(slope, -55, 75), curl, rng);
            }
        }
        // the leader: the shoot that ends the trunk
        float leader = Math.Min(0.16f * DetailScale, foliage * 0.2f);
        Branches.Add(new Branch { Points = new[] { Tip - Vector3.Up * leader, Tip }, Length = leader, BaseRadius = 0.004f, Height = 1 });

        float spacing = 0.05f * DetailScale / Mathf.Sqrt(Options.Density);
        // the number of twigs is about the total length of the branches over the spacing, times the length of a side shoot
        float estimate = 0;
        foreach (var branch in Branches) estimate += branch.Length / spacing * (1 + branch.Length * side / (0.09f * DetailScale));
        if (estimate > MaxTwigs) spacing *= Mathf.Sqrt(estimate / MaxTwigs);
        for (int i = 0; i < Branches.Count; i++) AddTwigs(i, spacing, side, rng);
        MapSurface();
    }

    private void AddBranch(float height, float angle, float reach, float slope, float curl, Rng rng)
    {
        var outward = Direction(angle);
        var tip = outward * reach + Vector3.Up * Y(height);
        float rise = reach * Mathf.Tan(Mathf.DegToRad(slope));
        // it starts where its slope leads back to, but on the trunk and not under the lowest branches by much
        float start = Mathf.Clamp(tip.Y - rise, Math.Max(0.08f, Bottom - 0.10f * Height), Height - 0.03f);
        var root = Vector3.Up * start;
        float length = root.DistanceTo(tip);
        // the middle hangs under the straight line, so that the tip turns up; a drooping branch arches over instead
        float bend = curl - 0.18f * Mathf.Clamp(Options.Droop / 45f, -0.3f, 1);
        var side = outward.Cross(Vector3.Up);
        var middle = root.Lerp(tip, 0.55f) + Vector3.Down * bend * length + side * rng.Around(0.10f * Options.Irregularity) * length;
        int segments = Math.Clamp(Mathf.CeilToInt(length / 0.08f), 3, 24);
        var points = new Vector3[segments + 1];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            points[i] = root * (1 - t) * (1 - t) + middle * 2 * t * (1 - t) + tip * t * t;
        }
        Branches.Add(new Branch { Points = points, Length = length, Angle = angle, Height = height, BaseRadius = 0.0035f + 0.009f * length });
    }

    private void AddTwigs(int index, float spacing, float side, Rng rng)
    {
        var branch = Branches[index];
        float piece = 0.085f * DetailScale, wild = Options.Irregularity;
        bool pine = Options.Style == TreeStyle.Pine;
        // needles along the branch itself, except near the trunk
        float bare = branch.Length < 0.25f ? 0.05f : pine ? 0.45f : 0.18f;
        AddShoot(index, t => branch.At(Mathf.Lerp(bare, 1, t)), branch.Length * (1 - bare), piece, bare, 1);
        int left = rng.Chance(0.5f) ? 1 : -1;
        float first = Math.Max(0.14f * branch.Length, TrunkRadius * 1.5f);
        for (float d = first + rng.Value * spacing; d < branch.Length - 0.02f; d += spacing * rng.Range(1 - 0.3f * wild, 1 + 0.3f * wild))
        {
            float t = d / branch.Length;
            float length = Math.Min(side * (branch.Length - d) + 0.05f * DetailScale, 0.30f * DetailScale) * rng.Range(1 - 0.45f * wild, 1.05f);
            if (length < 0.02f) continue;
            left = -left;
            var forward = branch.Tangent(t);
            var across = forward.Cross(Vector3.Up).Normalized();
            if (across.LengthSquared() < 0.5f) across = Direction(branch.Angle + Mathf.Pi / 2);
            var up = across.Cross(forward).Normalized();
            float open = Mathf.DegToRad((pine ? 38 : 50) + rng.Around(12 * wild + 3));
            var direction = (forward * Mathf.Cos(open) + across * left * Mathf.Sin(open) + up * (rng.Around(0.25f + 0.2f * wild) + (pine ? 0.25f : 0.02f))).Normalized();
            Shoot(index, branch.At(t), direction, up, length, Mathf.Lerp(t, 1, 0.25f), piece, rng, length > 0.13f * DetailScale);
        }
    }

    // a side shoot, with its own smaller shoots when it is long enough
    private void Shoot(int branch, Vector3 from, Vector3 direction, Vector3 up, float length, float reach, float piece, Rng rng, bool fork)
    {
        float sag = 0.06f * length;
        AddShoot(branch, t => from + direction * (t * length) + Vector3.Down * sag * t * (1 - t) * 4, length, piece, reach, Math.Min(reach + 0.2f, 1));
        if (!fork) return;
        var across = direction.Cross(up).Normalized();
        for (int side = -1; side <= 1; side += 2)
        {
            float t = rng.Range(0.35f, 0.6f);
            var way = (direction * 0.72f + across * side * 0.69f + up * rng.Around(0.2f)).Normalized();
            float size = length * (1 - t) * rng.Range(0.7f, 1f);
            if (size > 0.03f) AddShoot(branch, s => from + direction * (t * length) + way * (s * size), size, piece, reach, Math.Min(reach + 0.2f, 1));
        }
    }

    private void AddShoot(int branch, Func<float, Vector3> curve, float length, float piece, float reachFrom, float reachTo)
    {
        int count = Math.Max(Mathf.RoundToInt(length / piece), 1);
        var from = curve(0);
        for (int i = 0; i < count; i++)
        {
            var to = curve((i + 1f) / count);
            var along = (to - from).Normalized();
            var across = along.Cross(Vector3.Up);
            if (across.LengthSquared() < 0.01f) across = along.Cross(Vector3.Right);
            Twigs.Add(new Twig { From = from, To = to, Up = across.Normalized().Cross(along).Normalized(), Reach = Mathf.Lerp(reachFrom, reachTo, (i + 0.5f) / count), IsEnd = i == count - 1, Branch = branch });
            from = to;
        }
        // something can hang from the outer end of every shoot
        if (branch < Branches.Count - 1) AddHangPoint(from);
    }

    private void AddHangPoint(Vector3 position)
    {
        float angle = AngleOf(position), height = HeightOf(position.Y), r = new Vector2(position.X, position.Z).Length();
        HangPoints.Add(new HangPoint { Position = position, Outward = Direction(angle), Height = height, Angle = angle, Depth = Mathf.Clamp(1 - r / Math.Max(Envelope(height), 0.02f), 0, 1) });
    }

    // the outside of the twigs, as the radius for each height and angle, with the gaps closed
    private void MapSurface()
    {
        for (int i = 0; i <= MapHeights; i++) for (int j = 0; j < MapAngles; j++) _radius[i, j] = 0.86f * Envelope(i / (float)MapHeights);
        foreach (var twig in Twigs)
        {
            float r = new Vector2(twig.To.X, twig.To.Z).Length();
            int i = Mathf.RoundToInt(HeightOf(twig.To.Y) * MapHeights), j = Mathf.PosMod(Mathf.RoundToInt(AngleOf(twig.To) / Mathf.Tau * MapAngles), MapAngles);
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
            {
                int y = i + a, x = Mathf.PosMod(j + b, MapAngles);
                if (y >= 0 && y <= MapHeights) _radius[y, x] = Math.Max(_radius[y, x], Math.Min(r, 1.15f * Envelope(y / (float)MapHeights)));
            }
        }
        for (int pass = 0; pass < 2; pass++) Smooth();
    }

    private void Smooth()
    {
        var copy = (float[,])_radius.Clone();
        for (int i = 0; i <= MapHeights; i++)
            for (int j = 0; j < MapAngles; j++)
            {
                int down = Math.Max(i - 1, 0), up = Math.Min(i + 1, MapHeights), left = (j + MapAngles - 1) % MapAngles, right = (j + 1) % MapAngles;
                _radius[i, j] = (copy[i, j] * 2 + copy[down, j] + copy[up, j] + copy[i, left] + copy[i, right]) / 6;
            }
    }

    // --- paper trees: cones on top of each other ---

    private void BuildPaper()
    {
        var rng = new Rng(Options.Seed, 2);
        int count = Math.Clamp(Mathf.RoundToInt(Options.Layers / 2.5f), 3, 12);
        for (int i = 0; i < count; i++)
        {
            float low = i / (float)count, high = Math.Min((i + 1.75f) / count, 1);
            float wild = 1 + rng.Around(0.12f * Options.Irregularity);
            float bottom = Envelope(low) * wild, top = i == count - 1 ? 0.004f : Envelope(high) * 0.35f;
            float drop = Mathf.Tan(Mathf.DegToRad(Options.Droop)) * bottom * 0.15f;
            drop = Math.Max(drop, -0.5f * (Y(high) - Y(low))); // the rim stays under the top of its cone
            Tiers.Add(new PaperTier { Bottom = Math.Max(Y(low) - drop, 0.05f), Top = Y(high), BottomRadius = bottom, TopRadius = top, Turn = rng.Range(0, Mathf.Tau) });
        }
        Bottom = Math.Max(Bottom, Tiers[0].Bottom);
        for (int i = 0; i <= MapHeights; i++)
        {
            float y = Y(i / (float)MapHeights), r = 0.01f;
            foreach (var tier in Tiers) if (y >= tier.Bottom - 0.001f && y <= tier.Top + 0.001f) r = Math.Max(r, Mathf.Lerp(tier.BottomRadius, tier.TopRadius, (y - tier.Bottom) / (tier.Top - tier.Bottom)));
            for (int j = 0; j < MapAngles; j++) _radius[i, j] = r;
        }
        foreach (var tier in Tiers)
        {
            int around = Math.Max(Mathf.RoundToInt(Mathf.Tau * tier.BottomRadius / 0.04f), 5);
            for (int k = 0; k < around; k++) AddHangPoint(Direction(tier.Turn + Mathf.Tau * k / around) * tier.BottomRadius * 0.985f + Vector3.Up * tier.Bottom);
        }
    }

    // --- wooden trees: slats fanned around a pole ---

    private void BuildPlanks()
    {
        var rng = new Rng(Options.Seed, 3);
        int count = Math.Clamp(Mathf.RoundToInt(Options.Layers * 1.6f), 6, 48);
        float pitch = (Top - Bottom) / count, twist = Mathf.Lerp(0.16f, 0.55f, Options.Irregularity), start = rng.Range(0, Mathf.Pi);
        for (int i = 0; i < count; i++)
        {
            float height = (i + 0.3f) / count, reach = Envelope(height), y = Y(height), angle = start + i * twist + rng.Around(0.25f * Options.Irregularity);
            Planks.Add(new Plank { Y = y, Length = 2 * reach, Angle = angle, Thickness = Math.Min(pitch * 0.45f, 0.05f) * Mathf.Lerp(0.7f, 1.2f, Options.Density / 1.6f) });
            for (int side = 0; side < 2; side++)
            {
                var direction = Direction(angle + side * Mathf.Pi);
                Branches.Add(new Branch { Points = new[] { Vector3.Up * y, Vector3.Up * y + direction * reach }, Length = reach, Angle = angle + side * Mathf.Pi, Height = height, BaseRadius = Planks[i].Thickness / 2 });
                int hooks = Math.Max(Mathf.RoundToInt(reach / 0.05f), 1);
                for (int k = 0; k < hooks; k++) AddHangPoint(Vector3.Up * (y - Planks[i].Thickness / 2) + direction * (reach * (1 - 0.03f) * (k + 1) / hooks));
            }
        }
        for (int i = 0; i <= MapHeights; i++) for (int j = 0; j < MapAngles; j++) _radius[i, j] = Envelope(i / (float)MapHeights);
    }
}
