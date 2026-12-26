using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>
/// The light the bulbs give: a pool of small lamps without shadows, each standing for bulbs of about the same colour near
/// each other, and a large soft one for the glow of the whole tree on the room.
/// </summary>
public partial class BulbGlow : Node3D
{
    // how bright a string of default bulbs makes the foliage, and the room
    private const float Strength = 0.3f, RoomStrength = 2f;
    // how far apart (metres) bulbs of opposite colours count as being, and bulbs that don't switch together
    private const float ColorDistance = 0.45f, GroupDistance = 0.6f;

    private readonly List<OmniLight3D> _lamps = new();
    private OmniLight3D _room;
    private int _used;
    private BulbSet[] _sets = Array.Empty<BulbSet>();
    // for each set the lamp of each bulb, and the energy a bulb at level 1 gives
    private int[][] _lampOf = Array.Empty<int[]>();
    private float[] _energy = Array.Empty<float>();
    private Vector3[] _sums = Array.Empty<Vector3>();
    private float _roomShare;

    /// <summary>"strengths" is how much light each set gives (1 for a default string), "areas" the area it is spread over, in m².</summary>
    public void Arrange(BulbSet[] sets, float[] strengths, float[] areas, TreeShape shape, int pool)
    {
        int bulbs = 0; float area = 0, strength = 0;
        for (int s = 0; s < sets.Length; s++) if (strengths[s] > 0) { bulbs += sets[s].Count; area = Math.Max(area, areas[s]); strength += strengths[s]; }
        _sets = sets; _used = Math.Min(pool, bulbs);
        _sums = new Vector3[_used]; _lampOf = new int[sets.Length][]; _energy = new float[sets.Length];
        while (_lamps.Count < _used)
        {
            var lamp = new OmniLight3D { OmniAttenuation = 1.35f, LightSpecular = 0.25f, Layers = Layers.Tree };
            _lamps.Add(lamp); AddChild(lamp);
        }
        for (int i = 0; i < _lamps.Count; i++) _lamps[i].Visible = i < _used;
        // it fades slowly, or the gifts next to it would be far brighter than the walls
        if (_room == null) AddChild(_room = new OmniLight3D { OmniAttenuation = 0.4f, LightSpecular = 0, Layers = Layers.Tree, LightCullMask = Layers.Scenery });
        _room.Visible = _used > 0;
        if (_used == 0) return;

        // the fewer lamps, the farther each must reach; all together they light the surface equally however many there are
        float range = Mathf.Clamp(Quality.BulbReach * Mathf.Sqrt(area / _used), 0.25f, 1.2f) + 0.1f;
        float crowd = Mathf.Pow(Math.Max(strength, 1), -0.35f); // eyes get used to a very bright tree
        for (int s = 0; s < sets.Length; s++) _energy[s] = Strength * crowd * strengths[s] * Math.Max(areas[s], 0.05f) / (range * Math.Max(sets[s].Count, 1));
        Cluster(bulbs, strengths);

        var centers = new Vector3[_used]; var counts = new int[_used];
        for (int s = 0; s < sets.Length; s++) if (_lampOf[s] != null) for (int i = 0; i < sets[s].Count; i++) { int k = _lampOf[s][i]; centers[k] += sets[s].Position[i]; counts[k]++; }
        for (int i = 0; i < _used; i++)
        {
            // a little out of the tree, so that it lights the sides of the needles that are seen
            var center = counts[i] > 0 ? centers[i] / counts[i] : Vector3.Up * shape.Height / 2;
            _lamps[i].Position = center + TreeShape.Direction(TreeShape.AngleOf(center)) * 0.035f + Vector3.Up * 0.01f;
            _lamps[i].OmniRange = range;
        }
        _room.Position = Vector3.Up * Mathf.Lerp(shape.Bottom, shape.Top, 0.35f);
        _room.OmniRange = 3.5f + 1.6f * shape.Height;
        _roomShare = RoomStrength * range * Mathf.Sqrt(shape.Height / 2.2f) / Math.Max(area, 0.05f);
    }

    // k-means in space and colour, begun with bulbs at equal distances along the strings
    private void Cluster(int bulbs, float[] strengths)
    {
        var place = new Vector3[bulbs]; var tint = new Vector3[bulbs]; var lamp = new int[bulbs];
        int n = 0;
        for (int s = 0; s < _sets.Length; s++)
        {
            if (strengths[s] <= 0) continue;
            for (int i = 0; i < _sets[s].Count; i++)
            {
                place[n] = _sets[s].Position[i];
                tint[n] = (_sets[s].Tint(i) + Vector3.Right * (_sets[s].Group(i) * GroupDistance / ColorDistance)) * ColorDistance;
                n++;
            }
        }
        var centers = new Vector3[_used]; var tints = new Vector3[_used]; var counts = new int[_used];
        for (int k = 0; k < _used; k++) { int i = (int)((k + 0.5f) * bulbs / _used); centers[k] = place[i]; tints[k] = tint[i]; }
        for (int i = 0; i < bulbs; i++) lamp[i] = Math.Min((int)((long)i * _used / bulbs), _used - 1);
        for (int pass = 0; pass < (bulbs == _used ? 0 : bulbs > 3000 ? 2 : 4); pass++)
        {
            for (int i = 0; i < bulbs; i++)
            {
                float best = float.MaxValue; Vector3 p = place[i], c = tint[i];
                for (int k = 0; k < _used; k++)
                {
                    float d = p.DistanceSquaredTo(centers[k]);
                    if (d < best && (d += c.DistanceSquaredTo(tints[k])) < best) { best = d; lamp[i] = k; }
                }
            }
            Array.Clear(counts);
            var places = new Vector3[_used]; var colors = new Vector3[_used];
            for (int i = 0; i < bulbs; i++) { int k = lamp[i]; places[k] += place[i]; colors[k] += tint[i]; counts[k]++; }
            for (int k = 0; k < _used; k++) if (counts[k] > 0) { centers[k] = places[k] / counts[k]; tints[k] = colors[k] / counts[k]; }
        }
        n = 0;
        for (int s = 0; s < _sets.Length; s++)
        {
            if (strengths[s] <= 0) continue;
            _lampOf[s] = new int[_sets[s].Count];
            for (int i = 0; i < _sets[s].Count; i++) _lampOf[s][i] = lamp[n++];
        }
    }

    /// <summary>Gives the lamps the light that their bulbs have now.</summary>
    public void Follow()
    {
        if (_used == 0) return;
        Array.Clear(_sums);
        for (int s = 0; s < _sets.Length; s++)
        {
            if (_lampOf[s] == null) continue;
            var lamps = _lampOf[s]; var set = _sets[s]; float energy = _energy[s];
            for (int i = 0; i < lamps.Length; i++) _sums[lamps[i]] += set.Light(i) * energy;
        }
        var total = Vector3.Zero;
        for (int k = 0; k < _used; k++) { total += _sums[k]; Give(_lamps[k], _sums[k]); }
        Give(_room, total * _roomShare);
    }

    private static void Give(OmniLight3D lamp, Vector3 light)
    {
        float energy = Math.Max(light.X, Math.Max(light.Y, light.Z));
        // deep colours give the eye little light: they get more energy to show on the tree
        lamp.LightEnergy = energy * 1.4f / (0.55f + light.Dot(new(0.2126f, 0.7152f, 0.0722f)) / Math.Max(energy, 1e-5f));
        if (energy > 1e-5f) lamp.LightColor = new Color(light.X / energy, light.Y / energy, light.Z / energy).LinearToSrgb();
    }
}
