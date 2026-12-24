using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>An ornament in its place.</summary>
public struct Hung
{
    /// <summary>Where the wire is tied to the tree, the top of the ornament, and the middle of its body.</summary>
    public Vector3 Hook, Top, Center;
    /// <summary>Metres: the scale of the model, and the radius of the room it takes.</summary>
    public float Size, Radius;
    /// <summary>Share of the tree's height, and the angle around the trunk.</summary>
    public float Height, Angle;
    public int Layer, Index;
    /// <summary>Tied straight to a common point with others.</summary>
    public bool InCluster;
}

/// <summary>
/// Finds places for the ornaments on a tree. The layers are laid out one after the other, each avoiding those before it. The
/// ornaments hung by hand come last and push the few aside that are in their way, so that adding one does not rearrange the tree.
/// </summary>
public sealed class OrnamentPlacer
{
    private struct Candidate { public Vector3 Hook; public float Height, Angle; }

    private readonly TreeShape _shape;
    private readonly bool _needles;
    private readonly List<Hung> _hung = new();
    private readonly Dictionary<Vector3I, List<int>> _cells = new();
    private readonly List<(Candidate[] Candidates, OrnamentLayer Layer, OrnamentModel Model)> _layers = new();
    private readonly List<int> _near = new();
    private const float Cell = 0.3f, Reach = 0.3f;

    public IReadOnlyList<Hung> Result => _hung;

    public OrnamentPlacer(TreeShape shape) { _shape = shape; _needles = TreeShape.HasNeedles(shape.Options.Style); }

    // --- where an ornament ends up when it hangs from a point ---

    /// <summary>
    /// Hangs an ornament from a point: down by its hanger and out as far as the branches below push it. "sink" is how far it may
    /// be inside the foliage (0 to 1).
    /// </summary>
    private Hung Settle(Vector3 hook, float size, OrnamentModel model, float hanger, float sink)
    {
        float radius = model.Radius * size, bottom = -model.Lowest * size;
        var top = hook + Vector3.Down * hanger;
        top.Y = Math.Max(top.Y, bottom + 0.01f);
        float angle = TreeShape.AngleOf(hook), r = new Vector2(hook.X, hook.Z).Length();
        if (_shape.Options.Style != TreeStyle.Planks)
        {
            float y = top.Y + model.Center.Y * size, below = Math.Max(_shape.Bottom - y, 0);
            float surface = _shape.Radius(_shape.HeightOf(y), angle) * Mathf.Clamp(1 - below / (radius + 0.05f), 0, 1);
            // needles give way and may cover the edge of an ornament, paper does not
            float wanted = _needles ? surface * (1 - sink) + (0.22f * radius + 0.012f * _shape.DetailScale) * Mathf.Clamp(1 - 2.5f * sink, -1, 1) : surface + radius * Mathf.Lerp(0.9f, -0.2f, sink);
            r += Mathf.Clamp(wanted - r, 0, _needles ? 0.55f * radius + 0.02f : 2 * radius + 0.1f);
        }
        else r += 0.35f * radius * (1 - sink) * Mathf.SmoothStep(0.05f, 0.2f, r);
        var way = TreeShape.Direction(angle);
        top = new Vector3(way.X * r, top.Y, way.Z * r);
        var center = top + Vector3.Up * model.Center.Y * size;
        return new Hung { Hook = hook, Top = top, Center = center, Size = size, Radius = radius, Height = _shape.HeightOf(center.Y), Angle = angle };
    }

    // --- layers ---

    public void AddLayer(OrnamentLayer layer, OrnamentModel model, int number)
    {
        var rng = new Rng(layer.Seed, 50 + number);
        float size = layer.Size / 100;
        var candidates = layer.Enabled && layer.Count > 0 ? Candidates(layer, rng) : Array.Empty<Candidate>();
        _layers.Add((candidates, layer, model));
        if (candidates.Length == 0) return;

        var spots = new Spots(this, candidates, layer, model, size, rng);
        int first = _hung.Count;
        switch (layer.Placement)
        {
            case Placement.Clusters: Clusters(spots, layer, model, number, rng); break;
            case Placement.Even: for (int i = 0; i < layer.Count && spots.Best() is >= 0 and var best; i++) Put(best); break;
            case Placement.Random: for (int i = 0; i < layer.Count && spots.Any(rng) is >= 0 and var any; i++) Put(any); break;
            default:
                foreach (var (height, angle) in layer.Placement == Placement.Spiral ? Helix(layer) : Rows(layer))
                {
                    int near = spots.Near(height, angle);
                    if (near >= 0) Put(near, height, angle);
                }
                // whatever found no room in the pattern goes where there is some
                while (_hung.Count - first < layer.Count && spots.Best() is >= 0 and var spare) Put(spare);
                break;
        }

        void Put(int candidate, float height = -1, float angle = 0)
        {
            var c = candidates[candidate];
            var hook = c.Hook;
            if (height >= 0 && _needles)
            {
                // the needles hide where it is tied: keep the pattern regular by moving along the surface towards the wanted place
                float turn = Mathf.Wrap(angle - c.Angle, -Mathf.Pi, Mathf.Pi);
                hook = (hook + Vector3.Up * Mathf.Clamp(_shape.Y(height) - hook.Y, -0.06f, 0.06f) * 0.85f).Rotated(Vector3.Up, -turn * 0.6f);
                hook = c.Hook + (hook - c.Hook).LimitLength(0.02f); // not so far that it would hang from nothing
            }
            int index = _hung.Count - first;
            float wanted = Vary(layer, size, c.Height, rng);
            var hung = Settle(hook, wanted, model, layer.Hanger / 100, layer.Depth);
            if (hook != c.Hook && Around(hung.Center).Exists(o => Hits(_hung[o], hung.Center, hung.Radius, 0.95f))) hung = Settle(hook = c.Hook, wanted, model, layer.Hanger / 100, layer.Depth);
            // a smaller one where it is tight, as far as the variation allows
            float room = spots.RoomAt(candidate);
            if (room < hung.Radius) hung = Settle(hook, Math.Clamp(room / model.Radius, Math.Min(size * (1 - 0.6f * layer.SizeVariation), wanted), wanted), model, layer.Hanger / 100, layer.Depth);
            hung.Layer = number; hung.Index = index;
            Insert(hung);
            spots.Take(candidate, hung);
        }
    }

    /// <summary>A size within the variation, with a tendency to larger ones lower down.</summary>
    private static float Vary(OrnamentLayer layer, float size, float height, Rng rng) =>
        size * Mathf.Clamp(1 + layer.SizeVariation * (rng.Around(0.6f) + 0.35f * (0.45f - height)), 0.35f, 1.7f);

    /// <summary>The twig ends in the layer's range of heights and at its depth.</summary>
    private Candidate[] Candidates(OrnamentLayer layer, Rng rng)
    {
        float half = Math.Max(0, 0.025f - (layer.To - layer.From) / 2), from = layer.From - half, to = layer.To + half;
        var points = new List<(Candidate C, float Miss)>();
        int need = Math.Max(layer.Count * 3, 80);
        float step = Mathf.Clamp(_shape.Branches.Sum(b => b.Length) * 0.3f / need, 0.006f, 0.035f);
        for (int widening = 0; widening < 6; widening++)
        {
            points.Clear();
            foreach (var h in _shape.HangPoints) Consider(h.Position, h.Height, h.Angle);
            // sparse trees: also along the branches and between the points of a rim
            if (points.Count < need) foreach (var branch in _shape.Branches) for (float d = 0.03f; d < branch.Length; d += step) { var p = branch.At(d / branch.Length); Consider(p, _shape.HeightOf(p.Y), TreeShape.AngleOf(p)); }
            if (points.Count < need)
                foreach (var tier in _shape.Tiers)
                    for (float a = 0; a < Mathf.Tau; a += 0.015f / Math.Max(tier.BottomRadius, 0.01f)) Consider(TreeShape.Direction(a) * tier.BottomRadius * 0.985f + Vector3.Up * tier.Bottom, _shape.HeightOf(tier.Bottom), a);
            if (points.Count >= Math.Min(need, 40)) break;
            from -= 0.05f; to += 0.05f;
        }
        // the best at the wanted depth, band by band, so that every height keeps its share
        const int bands = 24;
        var chosen = new List<Candidate>();
        foreach (var band in points.GroupBy(p => (int)(Mathf.InverseLerp(from, to + 0.001f, p.C.Height) * bands)))
        {
            var sorted = band.OrderBy(p => p.Miss).ToList();
            float r = Math.Max(_shape.Envelope(Mathf.Clamp(sorted[0].C.Height, 0, 1)), 0.03f), allowed = Math.Max(0.12f, 0.035f / r);
            int least = Math.Min(sorted.Count, Math.Max(need / bands, 4));
            for (int i = 0; i < sorted.Count && (i < least || sorted[i].Miss < allowed); i++) chosen.Add(sorted[i].C);
        }
        // a random order, and not more than are needed for a good choice
        for (int i = chosen.Count - 1; i > 0; i--) { int j = rng.Index(i + 1); (chosen[i], chosen[j]) = (chosen[j], chosen[i]); }
        int most = Math.Max(800, layer.Count * 5);
        if (chosen.Count > most) chosen.RemoveRange(most, chosen.Count - most);
        return chosen.ToArray();

        void Consider(Vector3 position, float height, float angle)
        {
            if (height < from || height > to) return;
            float r = new Vector2(position.X, position.Z).Length(), depth = 1 - r / Math.Max(_shape.Radius(height, angle), 0.02f);
            points.Add((new Candidate { Hook = position, Height = height, Angle = angle }, Mathf.Abs(Math.Max(depth, 0) - layer.Depth * 0.88f)));
        }
    }

    /// <summary>The free places of a layer, and how much room there is at each.</summary>
    private sealed class Spots
    {
        private readonly OrnamentPlacer _placer;
        private readonly Candidate[] _candidates;
        private readonly Vector3[] _centers;
        private readonly float[] _spread, _room, _taste, _weights, _reach;
        private readonly bool[] _taken;
        private readonly float _radius;

        public Spots(OrnamentPlacer placer, Candidate[] candidates, OrnamentLayer layer, OrnamentModel model, float size, Rng rng)
        {
            _placer = placer; _candidates = candidates; _radius = size * model.Radius;
            int count = candidates.Length;
            _centers = new Vector3[count]; _spread = new float[count]; _room = new float[count]; _taste = new float[count]; _weights = new float[count]; _reach = new float[count]; _taken = new bool[count];
            float slant = placer._shape.Top - placer._shape.Bottom, low = Math.Max(layer.From, 0) * slant, high = Math.Min(layer.To, 1) * slant;
            var bands = new int[25];
            foreach (var c in candidates) bands[Band(c)]++;
            for (int i = 0; i < count; i++)
            {
                var c = candidates[i];
                _centers[i] = placer.Settle(c.Hook, size, model, layer.Hanger / 100, layer.Depth).Center;
                // the ends of the range count as neighbours half as near, or most ornaments would gather there
                float edge = Math.Min(c.Height * slant - low, high - c.Height * slant);
                _spread[i] = placer._needles ? Math.Max(edge, 0) * 2 + 0.5f * _radius + 0.03f : 2;
                _room[i] = 1;
                foreach (int other in placer.Around(_centers[i]))
                {
                    var hung = placer._hung[other];
                    float gap = _centers[i].DistanceTo(hung.Center) - hung.Radius;
                    _room[i] = Math.Min(_room[i], gap); _spread[i] = Math.Min(_spread[i], (gap - _radius) * 2);
                }
                _reach[i] = new Vector2(c.Hook.X, c.Hook.Z).Length();
                _taste[i] = rng.Range(0.88f, 1);
                // so that a random choice is even over the area, however dense the twigs are there
                _weights[i] = placer._shape.Envelope(c.Height) / bands[Band(c)];
            }
            for (int i = 1; i < count; i++) _weights[i] += _weights[i - 1];
        }

        private static int Band(Candidate c) => Math.Clamp((int)(c.Height * 24), 0, 24);

        // not even half beside its neighbour: the tree is full there
        private bool IsFull(int i) => _taken[i] || _room[i] < -0.1f * _radius;

        /// <summary>The largest radius that fits there.</summary>
        public float RoomAt(int candidate) => _room[candidate];

        /// <summary>The free place farthest from all others.</summary>
        public int Best()
        {
            int best = -1; float most = float.MinValue;
            for (int i = 0; i < _candidates.Length; i++)
            {
                if (IsFull(i)) continue;
                float value = _spread[i] > 0 ? _spread[i] * _taste[i] : _spread[i];
                if (value > most) { most = value; best = i; }
            }
            return best;
        }

        /// <summary>A random place with room, or else the best of those tried.</summary>
        public int Any(Rng rng)
        {
            int best = -1;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int i = Array.BinarySearch(_weights, rng.Value * _weights[^1]);
                i = Math.Min(i < 0 ? ~i : i, _weights.Length - 1);
                if (IsFull(i)) continue;
                if (_room[i] >= _radius) return i;
                if (best < 0 || _room[i] > _room[best]) best = i;
            }
            return best >= 0 ? best : Best();
        }

        /// <summary>The free place nearest to one on the surface, avoiding overlaps when possible; -1 when all near are taken.</summary>
        public int Near(float height, float angle)
        {
            int best = -1; float least = float.MaxValue;
            var way = TreeShape.Direction(angle);
            float y = _placer._shape.Y(height);
            for (int i = 0; i < _candidates.Length; i++)
            {
                if (IsFull(i)) continue;
                // the distance around the tree at the depth of the candidate, and the height, which matters more to a pattern
                var hook = _candidates[i].Hook;
                float reach = Math.Max(_reach[i], 0.03f), x = hook.X - way.X * reach, z = hook.Z - way.Z * reach, up = (hook.Y - y) * 1.6f;
                float miss = Mathf.Sqrt(x * x + z * z + up * up) + 1.2f * Math.Max(_radius * 0.95f - _room[i], 0);
                if (miss < least) { least = miss; best = i; }
            }
            return best;
        }

        public void Take(int candidate, in Hung hung)
        {
            _taken[candidate] = true;
            var center = hung.Center;
            for (int i = 0; i < _centers.Length; i++)
            {
                float up = Math.Abs(_centers[i].Y - center.Y);
                if (up > _spread[i] && up - hung.Radius > _room[i]) continue;
                float distance = _centers[i].DistanceTo(center);
                _spread[i] = Math.Min(_spread[i], distance); _room[i] = Math.Min(_room[i], distance - hung.Radius);
            }
        }
    }

    // --- patterns: heights and angles ---

    /// <summary>Area of the surface between two heights and its length along the slope.</summary>
    private (float Area, float Slant) Measure(float from, float to)
    {
        float area = 0, slant = 0; const int steps = 32;
        for (int i = 0; i < steps; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)steps), b = Mathf.Lerp(from, to, (i + 1f) / steps), ra = _shape.Envelope(a), rb = _shape.Envelope(b);
            float length = new Vector2(rb - ra, (b - a) * (_shape.Top - _shape.Bottom)).Length();
            slant += length; area += length * Mathf.Pi * (ra + rb);
        }
        return (area, slant);
    }

    /// <summary>Evenly spaced along a rising helix whose turns are well apart.</summary>
    private IEnumerable<(float, float)> Helix(OrnamentLayer layer)
    {
        (float area, float slant) = Measure(layer.From, layer.To);
        float pitch = 1.7f * Mathf.Sqrt(area / layer.Count), turns = Math.Clamp(slant / Math.Max(pitch, 0.01f), 1, 14);
        const int steps = 600;
        var lengths = new float[steps + 1];
        for (int i = 1; i <= steps; i++) lengths[i] = lengths[i - 1] + new Vector2(turns * Mathf.Tau * _shape.Envelope(Height(i - 0.5f)), slant).Length() / steps;
        float start = new Rng(layer.Seed, 7).Range(0, Mathf.Tau);
        for (int n = 0, i = 0; n < layer.Count; n++)
        {
            float wanted = lengths[steps] * (n + 0.5f) / layer.Count;
            while (i < steps && lengths[i + 1] < wanted) i++;
            yield return (Height(i), start + turns * Mathf.Tau * i / steps);
        }

        float Height(float i) => Mathf.Lerp(layer.From, layer.To, i / steps);
    }

    /// <summary>Rings at equal heights, each with a share of the ornaments by its length, every other one shifted by half a gap.</summary>
    private IEnumerable<(float, float)> Rows(OrnamentLayer layer)
    {
        (float area, float slant) = Measure(layer.From, layer.To);
        int rows = Math.Clamp(Mathf.RoundToInt(slant / (1.35f * Mathf.Sqrt(area / layer.Count))), 1, 16);
        var heights = new List<float>();
        if (_shape.Tiers.Count > 0)
        {
            var rims = _shape.Tiers.Select(t => _shape.HeightOf(t.Bottom)).Where(h => h >= layer.From - 0.03f && h <= layer.To + 0.03f).ToList();
            rows = Math.Min(rows, rims.Count);
            for (int i = 0; i < rows; i++) heights.Add(rims[i * rims.Count / rows]);
        }
        else for (int i = 0; i < rows; i++) heights.Add(Mathf.Lerp(layer.From, layer.To, (i + 0.5f) / rows));
        if (heights.Count == 0) yield break;
        float total = heights.Sum(_shape.Envelope), start = new Rng(layer.Seed, 8).Range(0, Mathf.Tau), sum = 0;
        int done = 0;
        for (int i = 0; i < heights.Count; i++)
        {
            sum += _shape.Envelope(heights[i]);
            int count = Mathf.RoundToInt(layer.Count * sum / total) - done;
            for (int k = 0; k < count; k++) yield return (heights[i], start + Mathf.Tau * (k + 0.5f * (i % 2)) / count);
            done += count;
        }
    }

    /// <summary>Bunches of 3 to 5 that touch each other, hanging from one point at different lengths.</summary>
    private void Clusters(Spots spots, OrnamentLayer layer, OrnamentModel model, int number, Rng rng)
    {
        float size = layer.Size / 100;
        var candidates = _layers[^1].Candidates;
        int first = _hung.Count;
        while (_hung.Count - first < layer.Count && spots.Best() is >= 0 and var site)
        {
            int left = layer.Count - (_hung.Count - first), members = Math.Min(left is > 5 and < 8 ? left - left / 2 : 3 + rng.Index(3), left), start = _hung.Count;
            for (int m = 0; m < members; m++)
            {
                var hung = Settle(candidates[site].Hook, Vary(layer, size, 0.5f, rng), model, layer.Hanger / 100, layer.Depth);
                if (m > 0)
                {
                    // beside or under one of the others, touching it, and as close to the middle of the bunch as possible
                    var middle = _hung[start].Center;
                    var outward = TreeShape.Direction(hung.Angle);
                    var side = outward.Cross(Vector3.Up);
                    float best = float.MaxValue; var place = hung.Center;
                    for (int attempt = 0; attempt < 24; attempt++)
                    {
                        var other = _hung[start + rng.Index(m)];
                        float a = rng.Range(-0.35f, Mathf.Pi + 0.35f);
                        var way = (side * Mathf.Cos(a) + Vector3.Down * Mathf.Sin(a) + outward * rng.Range(-0.05f, 0.35f)).Normalized();
                        var at = other.Center + way * (other.Radius + hung.Radius) * 0.97f;
                        at.Y = Math.Max(at.Y, (model.Center.Y - model.Lowest) * hung.Size + 0.01f);
                        float cost = at.DistanceTo(middle);
                        for (int k = start; k < _hung.Count; k++) cost += 6 * Math.Max(0, (_hung[k].Radius + hung.Radius) * 0.96f - at.DistanceTo(_hung[k].Center));
                        if (cost < best) { best = cost; place = at; }
                    }
                    hung.Top += place - hung.Center; hung.Center = place;
                    hung.Height = _shape.HeightOf(place.Y);
                }
                hung.Layer = number; hung.Index = _hung.Count - first; hung.InCluster = m > 0;
                Insert(hung);
                // each keeps the next bunch away by the room of a whole bunch
                spots.Take(site, hung with { Radius = hung.Radius * 1.6f });
            }
        }
    }

    // --- hung by hand ---

    /// <summary>
    /// The place of an ornament hung by hand: at the twig from which it would hang nearest to the wanted point of the surface,
    /// however far that is, or on the surface itself when all are taken and on paper trees.
    /// </summary>
    public Hung Place(PlacedOrnament ornament, OrnamentModel model, IReadOnlyList<Hung> others)
    {
        const float hanger = 0.012f;
        float size = ornament.Size / 100, radius = size * model.Radius;
        var target = _shape.SurfacePoint(ornament.Height, ornament.Angle) + TreeShape.Direction(ornament.Angle) * 0.42f * radius;
        var best = Nearest(0.075f, false);
        if (best.Size == 0 && _shape.Tiers.Count == 0) best = Nearest(float.MaxValue, true);
        if (best.Size > 0) return best;
        var top = target - Vector3.Up * model.Center.Y * size;
        top.Y = Math.Max(top.Y, -model.Lowest * size + 0.01f);
        return new Hung { Hook = top + Vector3.Up * hanger, Top = top, Center = top + Vector3.Up * model.Center.Y * size, Size = size, Radius = radius, Height = ornament.Height, Angle = ornament.Angle };

        Hung Nearest(float least, bool anywhere)
        {
            Hung best = default;
            foreach (var h in _shape.HangPoints)
            {
                float above = h.Position.Y - target.Y;
                if (!anywhere && (above < -0.05f || above > size * 1.8f + 0.1f || h.Position.DistanceSquaredTo(target) > Mathf.Pow(size * 1.8f + 0.15f, 2))) continue;
                var hung = Settle(h.Position, size, model, hanger, 0);
                float miss = hung.Center.DistanceTo(target);
                if (miss < least && !others.Any(o => o.Hook.DistanceSquaredTo(h.Position) < 1e-6f || o.Center.DistanceTo(hung.Center) < (o.Radius + radius) * 0.9f)) { least = miss; best = hung; }
            }
            return best;
        }
    }

    /// <summary>Moves the ornaments of the layers out of the way of those hung by hand, to the nearest free places.</summary>
    public void MakeRoom(IReadOnlyList<Hung> placed)
    {
        for (int i = 0; i < _hung.Count; i++)
        {
            var hung = _hung[i];
            if (!placed.Any(p => Hits(p, hung.Center, hung.Radius, 0.92f))) continue;
            var (candidates, layer, model) = _layers[hung.Layer];
            float least = float.MaxValue; var moved = hung;
            foreach (var c in candidates)
            {
                if (c.Hook.DistanceSquaredTo(hung.Hook) > least + 0.04f) continue;
                var other = Settle(c.Hook, hung.Size, model, layer.Hanger / 100, layer.Depth);
                float distance = other.Center.DistanceSquaredTo(hung.Center);
                if (distance >= least || placed.Any(p => Hits(p, other.Center, other.Radius, 0.95f))) continue;
                bool free = true;
                foreach (int o in Around(other.Center)) if (o != i && Hits(_hung[o], other.Center, other.Radius, 0.95f)) { free = false; break; }
                if (!free) continue;
                least = distance; moved = other;
            }
            // nowhere else on the whole tree: leave it out
            if (least == float.MaxValue) moved.Size = 0;
            _cells[CellOf(hung.Center)].Remove(i);
            moved.Layer = hung.Layer; moved.Index = hung.Index;
            _hung[i] = moved;
            if (moved.Size > 0) Index(i);
        }
    }

    private static bool Hits(in Hung hung, Vector3 center, float radius, float share) => hung.Size > 0 && hung.Center.DistanceTo(center) < (hung.Radius + radius) * share;

    // --- the spatial hash ---

    private static Vector3I CellOf(Vector3 p) => new(Mathf.FloorToInt(p.X / Cell), Mathf.FloorToInt(p.Y / Cell), Mathf.FloorToInt(p.Z / Cell));

    private void Insert(in Hung hung) { _hung.Add(hung); Index(_hung.Count - 1); }

    private void Index(int i)
    {
        var cell = CellOf(_hung[i].Center);
        if (!_cells.TryGetValue(cell, out var list)) _cells[cell] = list = new();
        list.Add(i);
    }

    /// <summary>The ornaments less than about Reach away (the list is reused by the next call).</summary>
    private List<int> Around(Vector3 center)
    {
        _near.Clear();
        if (_hung.Count == 0) return _near;
        Vector3I from = CellOf(center - Vector3.One * Reach), to = CellOf(center + Vector3.One * Reach);
        for (int x = from.X; x <= to.X; x++)
            for (int y = from.Y; y <= to.Y; y++)
                for (int z = from.Z; z <= to.Z; z++)
                    if (_cells.TryGetValue(new(x, y, z), out var list)) _near.AddRange(list);
        return _near;
    }
}
