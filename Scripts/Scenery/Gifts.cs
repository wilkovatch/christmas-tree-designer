using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>Wrapped presents under the tree. Everything is drawn with four multimeshes of unit shapes: boxes, round boxes, ribbons and bows.</summary>
public partial class Gifts : Node3D
{
    private struct Gift
    {
        public Vector3 Size, Position; // the position is the middle of its underside
        public float Turn, Reach;
        public bool Round, Covered;
        public int Pattern;
        public Color Paper, Ribbon;
        public float Chance;
    }

    /// <summary>How far from the trunk the gifts reach.</summary>
    public float Extent { get; private set; }

    private MultiMesh _boxes, _drums, _bands, _bows;
    private readonly List<Gift> _placed = new();

    public override void _Ready()
    {
        var paper = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/base_gift.gdshader") };
        var satin = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.34f, MetallicSpecular = 0.7f, RimEnabled = true,
            Rim = 0.4f, RimTint = 0.7f };
        var box = new MeshKit(); box.Bevelled(new Vector3(0, 0.5f, 0), Vector3.One, 0.018f);
        var drum = new MeshKit(); drum.Lathe(new Vector2[] { new(0, 0), new(0.485f, 0), new(0.485f, 0.74f), new(0.5f, 0.74f), new(0.5f, 0.985f), new(0.488f, 1), new(0, 1) }, 40);
        var band = new MeshKit(); band.Box(new Vector3(0, 0.5f, 0), Vector3.One);
        _boxes = Add("Boxes", box.ToMesh(paper), true); _drums = Add("Drums", drum.ToMesh(paper), true); _bands = Add("Ribbons", band.ToMesh(satin), false);
        _bows = Add("Bows", BowMesh(satin), false);
    }

    private MultiMesh Add(string name, Mesh mesh, bool custom)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = custom, Mesh = mesh };
        AddChild(new MultiMeshInstance3D { Name = name, Multimesh = multi });
        return multi;
    }

    public void Arrange(BaseOptions options, TreeShape shape, float stand)
    {
        _placed.Clear();
        Extent = 0;
        var rng = new Rng(options.Seed, 31);
        // in proportion to the tree, but less so: a small tree has small presents, not tiny ones
        float scale = options.GiftSize * Mathf.Clamp(Mathf.Pow(shape.Height / 2.2f, 0.55f), 0.5f, 1.25f);
        var gifts = new List<Gift>();
        for (int i = 0; i < options.Gifts; i++) gifts.Add(Wrap(options, i, scale, rng));
        // the large ones first; some of the small ones are put on top of others
        int floor = Math.Max(Mathf.CeilToInt(gifts.Count * 0.72f), Math.Min(gifts.Count, 3));
        gifts.Sort((a, b) => (b.Size.X * b.Size.Z).CompareTo(a.Size.X * a.Size.Z));
        var ceiling = Clearance(shape);
        for (int i = 0; i < gifts.Count; i++)
        {
            var gift = gifts[i];
            if (i >= floor && Stack(ref gift, ceiling, rng)) { _placed.Add(gift); continue; }
            Settle(ref gift, stand, ceiling, rng);
            _placed.Add(gift);
            Extent = Math.Max(Extent, new Vector2(gift.Position.X, gift.Position.Z).Length() + gift.Reach);
        }
        Draw();
    }

    private static Gift Wrap(BaseOptions options, int index, float scale, Rng rng)
    {
        float kind = rng.Value;
        var gift = new Gift { Turn = rng.Value * Mathf.Tau, Chance = rng.Value };
        if (kind < 0.16f) { gift.Round = true; float wide = rng.Range(0.15f, 0.25f); gift.Size = new Vector3(wide, wide * rng.Range(0.45f, 0.95f), wide); }
        else if (kind < 0.40f) gift.Size = new Vector3(rng.Range(0.24f, 0.36f), rng.Range(0.045f, 0.08f), rng.Range(0.18f, 0.26f));
        else if (kind < 0.55f) { float side = rng.Range(0.17f, 0.24f); gift.Size = new Vector3(side, side * rng.Range(0.95f, 1.25f), side); }
        else gift.Size = new Vector3(rng.Range(0.2f, 0.34f), rng.Range(0.1f, 0.19f), rng.Range(0.14f, 0.24f));
        gift.Size *= scale;
        gift.Reach = gift.Round ? gift.Size.X / 2 : new Vector2(gift.Size.X, gift.Size.Z).Length() / 2;
        // the first ones go through the colours in order, so that each is used
        gift.Paper = index < options.GiftColors.Count ? options.GiftColors[index] : rng.Pick(options.GiftColors);
        gift.Ribbon = index < options.RibbonColors.Count ? options.RibbonColors[index] : rng.Pick(options.RibbonColors);
        if (gift.Ribbon.IsEqualApprox(gift.Paper)) gift.Ribbon = gift.Paper.Luminance > 0.5f ? gift.Paper.Darkened(0.35f) : gift.Paper.Lightened(0.45f);
        gift.Pattern = rng.Index(8);
        return gift;
    }

    // the height of the lowest branches for each 5 cm of distance from the trunk
    private static float[] Clearance(TreeShape shape)
    {
        var low = new float[60];
        Array.Fill(low, 10f);
        foreach (var branch in shape.Branches)
            foreach (var p in branch.Points) { int i = Math.Min((int)(new Vector2(p.X, p.Z).Length() / 0.05f), 59); low[i] = Math.Min(low[i], p.Y); }
        foreach (var tier in shape.Tiers) for (int i = 0; i < 60 && i * 0.05f < tier.BottomRadius; i++) low[i] = Math.Min(low[i], tier.Bottom);
        return low;
    }

    private static bool Fits(in Gift gift, float height, float distance, float[] ceiling)
    {
        int from = Math.Clamp((int)((distance - gift.Reach * 0.8f) / 0.05f), 0, 59), to = Math.Clamp((int)((distance + gift.Reach * 0.8f) / 0.05f), 0, 59);
        for (int i = from; i <= to; i++) if (height > ceiling[i] - 0.01f) return false;
        return true;
    }

    // looks for the free place nearest to the trunk in a few directions, more of them in front
    private void Settle(ref Gift gift, float stand, float[] ceiling, Rng rng)
    {
        float best = float.MaxValue; var place = Vector3.Zero; float turn = 0;
        for (int attempt = 0; attempt < 16; attempt++)
        {
            float angle = Mathf.Pi / 2 + (attempt % 3 == 2 ? rng.Around(Mathf.Pi) : rng.Around(0.85f) + rng.Around(0.6f)), rotation = -angle + Mathf.Pi / 2 + rng.Around(0.5f);
            var way = TreeShape.Direction(angle);
            float bias = rng.Value * 0.16f + 0.05f * Mathf.Abs(Mathf.Wrap(angle - Mathf.Pi / 2, -Mathf.Pi, Mathf.Pi));
            for (float r = stand + (gift.Round ? gift.Size.X : gift.Size.Z) / 2 + 0.015f; r + bias < best; r += 0.02f)
            {
                var candidate = gift with { Position = way * r, Turn = rotation };
                if (!candidate.Round && r < stand + candidate.Reach && ReachesStand(candidate, stand)) continue;
                if (!Fits(candidate, candidate.Size.Y, r, ceiling) || Collides(candidate)) continue;
                best = r + bias; place = candidate.Position; turn = rotation;
                break;
            }
        }
        gift.Position = place; gift.Turn = turn;
    }

    private static bool ReachesStand(in Gift gift, float stand)
    {
        var local = -new Vector2(gift.Position.X, gift.Position.Z);
        Axes(gift, out var u, out var v);
        float x = Math.Max(Math.Abs(local.Dot(u)) - gift.Size.X / 2, 0), z = Math.Max(Math.Abs(local.Dot(v)) - gift.Size.Z / 2, 0);
        return x * x + z * z < stand * stand;
    }

    private static void Axes(in Gift gift, out Vector2 u, out Vector2 v) { u = new(Mathf.Cos(gift.Turn), -Mathf.Sin(gift.Turn)); v = new(Mathf.Sin(gift.Turn), Mathf.Cos(gift.Turn)); }

    private bool Collides(in Gift gift)
    {
        const float gap = 0.008f;
        foreach (var other in _placed)
        {
            if (other.Position.Y > 0.001f) continue;
            var d = new Vector2(other.Position.X - gift.Position.X, other.Position.Z - gift.Position.Z);
            float reach = gift.Reach + other.Reach + gap;
            if (d.LengthSquared() > reach * reach) continue;
            if (gift.Round && other.Round) return true;
            Axes(gift, out var u, out var v); Axes(other, out var s, out var t);
            // two boxes are apart when they are along one of their sides' directions; a round one counts as its circle
            if (!(Apart(u, gift, other) || Apart(v, gift, other) || Apart(s, gift, other) || Apart(t, gift, other)
                || ((gift.Round || other.Round) && Apart(d.Normalized(), gift, other)))) return true;

            bool Apart(Vector2 axis, in Gift a, in Gift b) => Math.Abs(d.Dot(axis)) > Half(a, axis) + Half(b, axis) + gap;
        }
        return false;
    }

    private static float Half(in Gift gift, Vector2 axis)
    {
        if (gift.Round) return gift.Size.X / 2;
        Axes(gift, out var u, out var v);
        return Math.Abs(axis.Dot(u)) * gift.Size.X / 2 + Math.Abs(axis.Dot(v)) * gift.Size.Z / 2;
    }

    private bool Stack(ref Gift gift, float[] ceiling, Rng rng)
    {
        int start = rng.Index(_placed.Count);
        for (int k = 0; k < _placed.Count; k++)
        {
            int i = (start + k) % _placed.Count;
            var under = _placed[i];
            if (under.Covered || under.Position.Y > 0.001f || gift.Reach > Math.Min(under.Size.X, under.Size.Z) * 0.62f) continue;
            float top = under.Size.Y + 0.004f, distance = new Vector2(under.Position.X, under.Position.Z).Length();
            if (!Fits(gift, top + gift.Size.Y, distance, ceiling)) continue;
            under.Covered = true; _placed[i] = under;
            gift.Position = under.Position + Vector3.Up * top;
            gift.Turn = under.Turn + rng.Around(0.5f);
            return true;
        }
        return false;
    }

    private void Draw()
    {
        int round = 0, uncovered = 0;
        foreach (var gift in _placed) { if (gift.Round) round++; if (!gift.Covered) uncovered++; }
        _boxes.InstanceCount = _placed.Count - round; _drums.InstanceCount = round; _bands.InstanceCount = _placed.Count * 2; _bows.InstanceCount = uncovered;
        int b = 0, d = 0, r = 0, w = 0;
        foreach (var gift in _placed)
        {
            var place = new Transform3D(new Basis(Vector3.Up, gift.Turn), gift.Position);
            var custom = new Color(gift.Pattern / 8f, gift.Chance, gift.Round ? 1 : 0, 0);
            var body = place * new Transform3D(Basis.FromScale(gift.Size), Vector3.Zero);
            if (gift.Round) { _drums.SetInstanceTransform(d, body); _drums.SetInstanceColor(d, gift.Paper); _drums.SetInstanceCustomData(d++, custom); }
            else { _boxes.SetInstanceTransform(b, body); _boxes.SetInstanceColor(b, gift.Paper); _boxes.SetInstanceCustomData(b++, custom); }

            float small = Math.Min(gift.Size.X, gift.Size.Z), ribbon = Mathf.Clamp(small * 0.11f, 0.006f, 0.05f), thick = 0.0016f + small * 0.004f;
            // now and then the ribbons cross off the middle
            var cross = gift.Round || gift.Chance > 0.35f ? Vector3.Zero : new Vector3(gift.Size.X * 0.22f, 0, gift.Size.Z * -0.18f);
            var over = new Vector3(0, gift.Size.Y + thick, 0);
            Band(new Vector3(cross.X, 0, 0), new Vector3(ribbon, over.Y, gift.Size.Z + 2 * thick));
            Band(new Vector3(0, 0, cross.Z), new Vector3(gift.Size.X + 2 * thick, over.Y - 0.0004f, ribbon));
            if (gift.Covered) continue;
            float bow = Mathf.Clamp(small * 0.62f, 0.03f, 0.24f);
            _bows.SetInstanceTransform(w, place * new Transform3D(new Basis(Vector3.Up, gift.Chance * 1.4f + 0.4f).Scaled(Vector3.One * bow), over + cross));
            _bows.SetInstanceColor(w++, gift.Ribbon);

            void Band(Vector3 offset, Vector3 size) { _bands.SetInstanceTransform(r, place * new Transform3D(Basis.FromScale(size), offset)); _bands.SetInstanceColor(r++, gift.Ribbon); }
        }
    }

    // a full bow of ribbon, 1 wide, lying on y = 0: two rings of loops, a knot and two tails
    private static ArrayMesh BowMesh(Material material)
    {
        var kit = new MeshKit();
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < 4; i++)
            {
                float angle = i * Mathf.Pi / 2 + ring * Mathf.Pi / 4, length = ring == 0 ? 0.5f : 0.36f, lift = ring == 0 ? 0.18f : 0.75f;
                Vector3 way = TreeShape.Direction(angle), across = way.Cross(Vector3.Up);
                var up = Vector3.Up * Mathf.Cos(lift) - way * Mathf.Sin(lift); var ahead = way * Mathf.Cos(lift) + Vector3.Up * Mathf.Sin(lift);
                var path = new List<Vector3>();
                for (int k = 0; k <= 14; k++) { float a = Mathf.Tau * k / 14; path.Add(ahead * length * 0.5f * (1 - Mathf.Cos(a)) + up * (0.13f * Mathf.Sin(a) * -1 + 0.10f * (1 - Mathf.Cos(a)) * 0.5f) + Vector3.Up * 0.03f); }
                Strip(kit, path, across, t => 0.075f * Mathf.Lerp(0.45f, 1, Mathf.Sin(t * Mathf.Pi)));
            }
        foreach (int s in new[] { -1, 1 })
        {
            var way = TreeShape.Direction(0.35f + (s < 0 ? Mathf.Pi - 0.9f : 0));
            var path = new List<Vector3>();
            for (int k = 0; k <= 8; k++) { float t = k / 8f; path.Add(way * (0.62f * t) + Vector3.Up * (0.02f + 0.05f * Mathf.Sin(t * 7) * (1 - t * 0.6f) + 0.01f)); }
            Strip(kit, path, way.Cross(Vector3.Up), t => 0.06f * Mathf.Lerp(0.6f, 1.1f, t));
        }
        kit.Ellipsoid(new Vector3(0, 0.10f, 0), new Vector3(0.075f, 0.075f, 0.075f), 12, 8);
        return kit.ToMesh(material);
    }

    // a ribbon along a path, seen from both sides
    private static void Strip(MeshKit kit, List<Vector3> path, Vector3 across, Func<float, float> half)
    {
        foreach (int face in new[] { 1, -1 })
        {
            int first = kit.VertexCount;
            for (int i = 0; i < path.Count; i++)
            {
                var along = path[Math.Min(i + 1, path.Count - 1)] - path[Math.Max(i - 1, 0)]; var normal = along.Cross(across).Normalized() * face; float w = half(i / (path.Count - 1f));
                kit.Vertex(path[i] - across * w + normal * 0.004f, normal, new(0, i)); kit.Vertex(path[i] + across * w + normal * 0.004f, normal, new(1, i));
            }
            for (int i = 0; i < path.Count - 1; i++) { int k = first + 2 * i; kit.Triangle(k, k + 1, k + 2); kit.Triangle(k + 1, k + 3, k + 2); }
        }
    }
}
