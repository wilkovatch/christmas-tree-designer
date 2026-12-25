using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.ShaderMath;

namespace ChristmasTree;

/// <summary>The tree: needles or foil, wood, paper, slats, and the snow on them.</summary>
public sealed partial class ModelBuilder
{
    private void AddTree(Foliage foliage, TreeShape shape)
    {
        foreach (var (node, end, variant) in foliage.Twigs) AddTwigs(shape.Options, end, variant, CopiesOf(node, node.Transform), node.MaterialOverride);
        foreach (var child in foliage.GetChildren())
        {
            if (child is not GeometryInstance3D { CastShadow: not GeometryInstance3D.ShadowCastingSetting.ShadowsOnly } node || foliage.Twigs.Exists(t => t.Node == node)) continue;
            var mesh = (node as MeshInstance3D)?.Mesh ?? ((MultiMeshInstance3D)node).Multimesh.Mesh;
            var material = node.MaterialOverride ?? mesh.SurfaceGetMaterial(0);
            switch (ShaderOf(material))
            {
                case "foliage_bark": AddBark(Read(mesh), material, shape); break;
                case "foliage_paper": AddPaper(Read(mesh), material); break;
                case "foliage_planks": AddPlanks(Read(mesh), CopiesOf(node, node.Transform), material); break;
                case "foliage_snow": AddSnow(node is MultiMeshInstance3D ? Clump() : Read(mesh), CopiesOf(node, node.Transform), material); break;
            }
        }
    }

    // --- needles and foil: foliage_ribbon, foliage_needles, foliage_tinsel ---

    private void AddTwigs(TreeOptions options, bool end, int variant, List<Copy> twigs, Material material)
    {
        bool isFoil = options.Style == TreeStyle.Tinsel, isLight = _detail == ModelDetail.Light;
        using var mesh = TwigMesh.Build(options.Style, end, variant, options.NeedleLength, By(1f, 0.27f, 1f), isLight);
        var form = Read(mesh);
        Vector3 color = Linear(options.Color), tip = Linear(options.TipColor), wood = Linear(options.TrunkColor), white = Linear(options.SnowColor);
        float flatness = isFoil ? 1 : Number(material, "flatness", 1), youth = Number(material, "youth", 1), bloom = Number(material, "bloom", 0), snow = options.Snow;
        var look = isFoil ? Plain("Foil", 0.6f, 0.3f, true) : Plain("Needles", 0, 0.55f, true);
        var known = new Dictionary<int, int>();
        _work.Add(() =>
        {
            var piece = Merged(isFoil ? "Foil" : "Needles").Of(look);
            var ends = new int[form.Points.Length];
            foreach (var twig in twigs)
            {
                float grow = twig.Place.Basis.X.Length();
                var turn = twig.Place.Basis.Inverse().Transposed();
                // the shoots are thin ribbons that turn to the eye; here two of them are crossed
                for (int pass = 0; pass < (isLight ? 1 : 2); pass++)
                {
                    int ramp = -1; var before = new Color(-1, -1, -1, -1);
                    for (int i = 0; i < ends.Length; i++)
                    {
                        var data = form.Colors[i]; bool isWood = data.A > 0.5f;
                        if (pass == 1 && !isWood) continue;
                        if (data != before) { before = data; ramp = RampOf(twig.Data, data, isWood); }
                        Vector3 up = (turn * form.Normals[i]).Normalized(), across = (twig.Place.Basis * new Vector3(form.Tangents[4 * i], form.Tangents[4 * i + 1], form.Tangents[4 * i + 2])).Normalized(), along = across.Cross(up).Normalized();
                        // round needles look the same from everywhere, a flat ribbon does not: they are turned at random and a bit wider
                        float round = isWood ? 0 : 1 - flatness, spin = isWood ? pass * Mathf.Pi / 2 : round * Mathf.Pi * (Fract(data.R * 57.3f + data.B * 13.7f) - 0.5f);
                        across = across.Rotated(along, spin);
                        var at = twig.Place * form.Points[i] + across * (form.Uvs[i].X * form.Widths[i].X * grow * (1 + 0.3f * round));
                        var outward = new Vector3(at.X, 0.45f * new Vector2(at.X, at.Z).Length() + 0.02f, at.Z).Normalized();
                        var normal = across.Cross(along);
                        // the crown is lit as a whole, not each needle for itself
                        ends[i] = piece.Vertex(at, ((normal.Dot(outward) < 0 ? -normal : normal) + 0.7f * outward).Normalized(), Shades.At(ramp, form.Uvs[i].Y));
                    }
                    for (int t = 0; t < form.Indices.Length; t += 3)
                        if (pass == 0 || form.Colors[form.Indices[t]].A > 0.5f) piece.Triangle(ends[form.Indices[t]], ends[form.Indices[t + 1]], ends[form.Indices[t + 2]]);
                }
            }
        });

        // twig: youth, openness, random, snow. needle: random, height above the shoot, place along it
        int RampOf(Vector4 twig, Color needle, bool isWood)
        {
            float settled = snow > 0 ? 0.30f * needle.G + 0.22f * twig.X * needle.B + 0.20f * needle.R - 0.93f + (0.12f + 1.25f * snow) * Mathf.Lerp(0.3f, 1, twig.W) : -1;
            int y = Mathf.RoundToInt(5 * Mathf.Clamp(twig.X, 0, 1)), o = Mathf.RoundToInt(7 * twig.Y), z = Mathf.RoundToInt(3 * twig.Z), w = Mathf.RoundToInt(3 * needle.R), s = Mathf.RoundToInt(9 * Mathf.Clamp((settled + 0.4f) / 0.55f, 0, 1));
            int key = ((((isWood ? 1 : 0) * 6 + y) * 8 + o) * 4 + z) * 40 + w * 10 + s;
            if (known.TryGetValue(key, out int ramp)) return ramp;
            float young = y / 5f, open = o / 7f, own = z / 3f, wild = w / 3f, frost = s / 9f * 0.55f - 0.4f;
            return known[key] = _shades.Ramp((isFoil ? "foil" : "needle", key), along =>
            {
                var tone = isFoil ? Foil(along) : Needle(along);
                float share = s == 0 ? 0 : Smooth(-0.10f, 0.10f, frost + 0.28f * along) * Math.Min(1, snow * 12);
                return Mix(tone, white * Mathf.Lerp(0.75f, 1, open), share);
            });

            Vector3 Foil(float along) => (isWood ? wood : Mix(color, tip, Mathf.Clamp(young * 0.75f + (wild - 0.5f) * 0.7f + 0.25f * along, 0, 1))) * Mathf.Lerp(0.45f, 1, open);

            Vector3 Needle(float along)
            {
                if (isWood) return wood * Mathf.Lerp(0.7f, 1.1f, wild) * Mathf.Lerp(0.28f, 1, open);
                var tone = Mix(color, tip, Mathf.Clamp(young * youth * Mathf.Lerp(0.55f, 1.15f, along) + (wild - 0.5f) * 0.25f + 0.12f * along, 0, 1));
                tone *= Mathf.Lerp(0.72f, 1.28f, own) * Mathf.Lerp(0.8f, 1.2f, wild) * Mathf.Lerp(0.5f, 1.1f, Smooth(0, 0.6f, along)) * Mathf.Lerp(0.28f, 1, open);
                tone *= Mix(new(1.07f, 1.02f, 0.92f), new(0.92f, 0.99f, 1.1f), Fract(own * 2.4f));
                return Mix(tone, Vector3.One * ((tone.X + tone.Y + tone.Z) / 3 + 0.06f * open), bloom * wild * 0.45f);
            }
        }
    }

    // --- wood: foliage_bark ---

    private void AddBark(Form form, Material material, TreeShape shape)
    {
        var color = Linear(shape.Options.TrunkColor); var white = Linear(shape.Options.SnowColor);
        float snow = shape.Options.Snow; bool grown = Number(material, "bark", 1) > 0.5f;
        int size = By(1, 2, 4);
        _work.Add(() =>
        {
            // the trunk comes first and has a picture of its own; how dark it is differs from row to row
            int trunk = 0; float top = 0.01f;
            var rows = new List<Vector3>(); // height, openness, radius
            while (trunk < form.Points.Length && form.Colors[trunk].G > 0.99f)
            {
                var uv = form.Uvs[trunk]; var p = form.Points[trunk];
                if (rows.Count == 0 || uv.Y != rows[^1].X) rows.Add(new(uv.Y, form.Colors[trunk].R, new Vector2(p.X, p.Z).Length()));
                top = Math.Max(top, uv.Y); trunk++;
            }
            var mesh = Merged("Trunk");
            if (trunk > 0)
            {
                int width = 128 * size, height = 512 * size;
                var picture = new Picture("Bark", width, height, (x, y) =>
                {
                    float at = y / height * top; var row = Row(rows, at);
                    return Solid(Bark(TreeShape.Direction(x / width * Mathf.Tau) * row.Z + Vector3.Up * at, 1) * Mathf.Lerp(0.5f, 1, row.Y));
                });
                var bark = mesh.Of(new("Bark", picture, 0, grown ? 0.9f : 0.45f));
                for (int i = 0; i < trunk; i++) bark.Vertex(form.Points[i], form.Normals[i], new(form.Uvs[i].X, form.Uvs[i].Y / top));
                for (int t = 0; t < form.Indices.Length; t += 3) if (form.Indices[t] < trunk) bark.Triangle(form.Indices[t], form.Indices[t + 1], form.Indices[t + 2]);
            }
            var wood = mesh.Of(Plain("Wood", 0, grown ? 0.9f : 0.45f));
            var places = new int[form.Points.Length];
            for (int i = trunk; i < places.Length; i++)
            {
                // each branch has one openness; the snow on its upper side is the place on the ramp
                var data = form.Colors[i]; var n = form.Normals[i];
                int open = Mathf.RoundToInt(data.R * 12);
                float share = snow > 0.01f ? Smooth(0.5f, 0.75f, n.Y * 0.9f + 0.5f * snow - 0.2f + 0.3f * Noise(form.Points[i] * 60)) * data.R * snow : 0;
                places[i] = wood.Vertex(form.Points[i], n, Shades.At(_shades.Ramp(("wood", open), t => Mix(color * 0.85f * Mathf.Lerp(0.5f, 1, open / 12f), white, t)), share));
            }
            for (int t = 0; t < form.Indices.Length; t += 3) if (form.Indices[t] >= trunk) wood.Triangle(places[form.Indices[t]], places[form.Indices[t + 1]], places[form.Indices[t + 2]]);
        });

        Vector3 Bark(Vector3 p, float rough)
        {
            float grain;
            if (grown)
            {
                var q = p + 0.006f * new Vector3(Noise(p * 60), Noise(p * 60 + Vector3.One * 9), Noise(p * 60 + Vector3.One * 17));
                float crack = Math.Abs(2 * Noise(q * new Vector3(95, 24, 95)) - 1), small = Math.Abs(2 * Noise(q * new Vector3(210, 75, 210) + Vector3.One * 3) - 1), fine = Noise(p * new Vector3(520, 160, 520));
                grain = Mathf.Lerp(fine * 0.5f + 0.35f, 0.55f * Smooth(0, 0.4f, crack) + 0.27f * Smooth(0, 0.5f, small) + 0.18f * fine, rough);
            }
            else grain = 0.6f + 0.4f * Noise(p * new Vector3(240, 5, 240));
            return color * Mathf.Lerp(0.25f, 1.3f, grain) * Mix(new(0.92f, 0.97f, 1.06f), new(1.08f, 0.98f, 0.9f), Noise(p * new Vector3(30, 12, 30)));
        }
    }

    // a value between rows sorted by their X
    private static Vector3 Row(List<Vector3> rows, float at)
    {
        int i = 0;
        while (i < rows.Count - 2 && rows[i + 1].X < at) i++;
        if (rows.Count == 1) return rows[0];
        return rows[i].Lerp(rows[i + 1], Mathf.Clamp((at - rows[i].X) / Math.Max(rows[i + 1].X - rows[i].X, 1e-6f), 0, 1));
    }

    // --- snow: foliage_snow ---

    private Form Clump()
    {
        var kit = new MeshKit { Tint = new Color(0, 0.5f, 0) };
        kit.Sphere(Vector3.Zero, 1, By(5, 7, 10), By(3, 4, 6));
        using var mesh = kit.ToMesh();
        return Read(mesh);
    }

    private void AddSnow(Form form, List<Copy> copies, Material material)
    {
        var color = ColorOf(material, "snow_color");
        var look = Plain("Snow", 0, 0.8f);
        _work.Add(() =>
        {
            var piece = Merged("Snow").Of(look);
            foreach (var copy in copies)
            {
                int first = piece.Points.Count;
                float size = copy.Place.Basis.X.Length();
                var turn = copy.Place.Basis.Inverse().Transposed();
                for (int i = 0; i < form.Points.Length; i++)
                {
                    var p = copy.Place * form.Points[i]; var n = (turn * form.Normals[i]).Normalized();
                    Vector3 a = n.Cross(Math.Abs(n.Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized(), b = n.Cross(a);
                    const float e = 0.004f;
                    float amount = form.Colors[i].G * size, here = Lump(p), open = Mathf.Clamp(form.Colors[i].R + copy.Data.Y, 0, 1);
                    var normal = (n - amount * (a * (Lump(p + a * e) - here) + b * (Lump(p + b * e) - here)) / e * 0.8f).Normalized();
                    normal = (normal + 0.5f * new Vector3(p.X, 0.9f * new Vector2(p.X, p.Z).Length() + 0.05f, p.Z).Normalized()).Normalized();
                    float hollow = Smooth(-0.55f, 0.25f, here) * Smooth(-1, 0.1f, n.Y);
                    var (ramp, along) = _shades.Tone(color * (Mathf.Lerp(0.72f, 1, open) * Mathf.Lerp(0.78f, 1, hollow)));
                    piece.Vertex(p + n * here * amount, normal, Shades.At(ramp, along));
                }
                for (int t = 0; t < form.Indices.Length; t += 3) piece.Triangle(first + form.Indices[t], first + form.Indices[t + 1], first + form.Indices[t + 2]);
            }
        });
    }

    // --- folded paper: foliage_paper ---

    private void AddPaper(Form form, Material material)
    {
        Vector3 color = ColorOf(material, "color"), tip = ColorOf(material, "tip_color"), white = ColorOf(material, "snow_color");
        float snow = Number(material, "snow", 0);
        _work.Add(() =>
        {
            // a strip of the picture for the outside and one for the inside of each tier: from fold to ridge, and from the rim up
            const int wide = 32, high = 128, edge = 2;
            var strips = new List<(float Random, List<Vector3> Rows)>();
            var stripOf = new int[form.Points.Length];
            var last = new Color(-1, 0, 0); float around = 0;
            for (int i = 0; i < stripOf.Length; i++)
            {
                var data = form.Colors[i];
                // a new tier begins where the way around does
                if (data.A != last.A || form.Uvs[i].X < around - 0.5f) { strips.Add((data.A, new())); strips.Add((data.A, new())); }
                last = data; around = form.Uvs[i].X;
                stripOf[i] = strips.Count - (data.G > 0.5f ? 1 : 2);
                var rows = strips[stripOf[i]].Rows;
                if (!rows.Exists(r => r.X == form.Uvs[i].Y)) rows.Add(new(form.Uvs[i].Y, data.R, 0));
            }
            foreach (var (_, rows) in strips) rows.Sort((a, b) => a.X.CompareTo(b.X));
            int columns = Math.Max(Mathf.CeilToInt(Mathf.Sqrt(strips.Count * high / (float)wide)), 1), lines = (strips.Count + columns - 1) / columns;
            var picture = new Picture("Paper", columns * wide, lines * high, (x, y) =>
            {
                int strip = Math.Min((int)(y / high) * columns + (int)(x / wide), strips.Count - 1);
                bool inside = strip % 2 == 1;
                float ridge = Mathf.Clamp((x % wide - edge) / (wide - 2 * edge), 0, 1), up = Mathf.Clamp((y % high - edge) / (high - 2 * edge), 0, 1), open = Row(strips[strip].Rows, up).Y;
                // a border along the rim: a broad band and a thin line, printed in the second colour
                float band = up < 0.085f || up is > 0.115f and < 0.135f ? 1 : 0;
                var tone = Mix(color * Mathf.Lerp(0.86f, 1.14f, strips[strip].Random), tip, inside ? 0.85f : band) * Mathf.Lerp(0.80f, 1.03f, Smooth(0, 0.7f, ridge)) * Mathf.Lerp(0.45f, 1, open);
                if (inside || snow <= 0) return Solid(tone);
                float dust = Mathf.Sqrt(snow) * (0.75f * Mathf.Exp(-up * 11) + 0.22f * ridge + 0.12f) + 0.35f * (Noise(new(x * 0.4f, y * 0.4f, strip)) - 0.5f);
                return Solid(Mix(tone, white * Mathf.Lerp(0.7f, 1, open), Smooth(0.42f, 0.62f, dust)));
            });
            var piece = Merged("Paper").Of(new("Paper", picture, 0, 0.8f));
            for (int i = 0; i < stripOf.Length; i++)
            {
                var uv = new Vector2(stripOf[i] % columns * wide + edge + form.Colors[i].B * (wide - 2 * edge), stripOf[i] / columns * high + edge + form.Uvs[i].Y * (high - 2 * edge));
                piece.Vertex(form.Points[i], form.Normals[i], uv / new Vector2(picture.Width, picture.Height));
            }
            for (int t = 0; t < form.Indices.Length; t += 3) piece.Triangle(form.Indices[t], form.Indices[t + 1], form.Indices[t + 2]);
        });
    }

    // --- slats: foliage_planks ---

    private void AddPlanks(Form form, List<Copy> planks, Material material)
    {
        Vector3 color = ColorOf(material, "color"), tip = ColorOf(material, "tip_color"), white = ColorOf(material, "snow_color");
        float snow = Number(material, "snow", 0);
        // each slat is unrolled into a strip; it goes on a bit beyond both edges, where the way around closes
        const float before = 0.1f, whole = 1.4f;
        int wide = By(256, 512, 1024), high = Math.Min(By(48, 96, 128), 4096 / Math.Max(planks.Count, 1));
        _work.Add(() =>
        {
            var picture = new Picture("Slats", wide, high * planks.Count, (x, y) =>
            {
                int i = Math.Min((int)(y / high), planks.Count - 1);
                var size = new Vector3(planks[i].Data.X, planks[i].Data.Y, planks[i].Data.Z) / 2;
                float turn = ((y - i * high) / high * whole - before) * Mathf.Tau, cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                float reach = Math.Min(size.Y / Math.Max(Math.Abs(cos), 1e-4f), size.Z / Math.Max(Math.Abs(sin), 1e-4f));
                bool isTop = cos > 0 && reach * cos > size.Y * 0.97f;
                return Solid(Slat(new((x / wide * 2 - 1) * size.X, cos * reach, sin * reach), size, planks[i].Data.W, isTop, planks[i].Place.Origin.Y));
            });
            var piece = Merged("Slats").Of(new("Slats", picture, 0, 0.55f));
            for (int i = 0; i < planks.Count; i++)
            {
                var size = new Vector3(planks[i].Data.X, planks[i].Data.Y, planks[i].Data.Z) / 2; float bevel = 0.44f * Math.Min(size.Y, size.Z);
                var local = Array.ConvertAll(Enumerable.Range(0, form.Points.Length).ToArray(), k => form.Points[k].Sign() * (size - Vector3.One * bevel) + form.Normals[k] * bevel);
                for (int t = 0; t < form.Indices.Length; t += 3)
                {
                    var turns = new float[3];
                    for (int k = 0; k < 3; k++) { var p = local[form.Indices[t + k]]; turns[k] = Fract(Mathf.Atan2(p.Z, p.Y) / Mathf.Tau); }
                    Unroll(turns);
                    int first = piece.Points.Count;
                    for (int k = 0; k < 3; k++)
                    {
                        int v = form.Indices[t + k];
                        piece.Vertex(planks[i].Place * local[v], (planks[i].Place.Basis * form.Normals[v]).Normalized(), new((local[v].X / size.X + 1) / 2 * 0.998f + 0.001f, (i + Mathf.Clamp((turns[k] + before) / whole, 0.02f, 0.98f)) / planks.Count));
                    }
                    piece.Triangle(first, first + 1, first + 2);
                }
            }
        });

        Vector3 Slat(Vector3 p, Vector3 size, float random, bool isTop, float height)
        {
            // cut from a log: rings around a wandering heart, pushed aside by a few knots
            float seed = random * 731, knot = 0;
            var heart = new Vector2(0.05f + 0.10f * Fract(seed * 0.37f), 0.08f * (Fract(seed * 0.71f) - 0.5f));
            var q = new Vector2(p.Y, p.Z) + heart + 0.012f * new Vector2(Noise(new(p.X * 3, seed, 0)) - 0.5f, Noise(new(p.X * 3, seed, 5)) - 0.5f);
            for (int k = 0; k < 2; k++)
            {
                var off = (new Vector2(p.X, p.Z + p.Y * 0.4f) - new Vector2((Hash3(new(seed, k, 1)).X - 0.5f) * 1.3f, (Hash3(new(seed, k, 2)).X - 0.5f) * 0.03f)) * new Vector2(38, 85);
                knot = Math.Max(knot, Mathf.Exp(-off.LengthSquared()));
            }
            float ring = Fract((q.Length() + 0.020f * knot + 0.0025f * Noise(new(p.X * 14, p.Y * 60, p.Z * 60 + seed))) * 170), grain = Smooth(0, 0.75f, ring) * (1 - Smooth(0.86f, 1, ring));
            var tone = Mix(color, tip, random) * Mix(new(0.97f, 1, 1.03f), new(1.05f, 1, 0.93f), Fract(seed * 0.13f)) * Mathf.Lerp(1.08f, 0.70f, grain) * Mathf.Lerp(1, 0.35f, Smooth(0.35f, 0.95f, knot));
            if (Math.Abs(p.X) > size.X - 0.003f) tone *= 0.75f;
            float open = Mathf.Lerp(0.45f, 1, Smooth(0.1f, 1.3f, Math.Abs(p.X) / 0.1f));
            float dust = snow * 1.25f * (isTop ? 1 : 0) + 0.45f * (Noise(new(p.X * 70, height * 70, p.Z * 70)) - 0.5f);
            return Mix(tone, white, snow > 0 ? Smooth(0.25f, 0.45f, dust) : 0) * Mathf.Lerp(0.75f, 1, open);
        }
    }

    /// <summary>Makes the three places (0..1) around something continuous for a triangle that lies across the seam. NaN: in the middle, any place will do.</summary>
    private static void Unroll(float[] turns)
    {
        float most = -1, sum = 0; int known = 0;
        foreach (float t in turns) if (!float.IsNaN(t)) most = Math.Max(most, t);
        for (int k = 0; k < 3; k++) if (!float.IsNaN(turns[k])) { if (turns[k] < most - 0.5f) turns[k]++; sum += turns[k]; known++; }
        for (int k = 0; k < 3; k++) if (float.IsNaN(turns[k])) turns[k] = known > 0 ? sum / known : 0;
    }
}
