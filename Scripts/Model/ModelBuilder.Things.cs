using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static ChristmasTree.ShaderMath;

namespace ChristmasTree;

/// <summary>What is on the tree and under it: ornaments, topper, lights, garlands, stand, skirt, gifts, train.</summary>
public sealed partial class ModelBuilder
{
    // --- ornaments and toppers: ornament, ornament_glass ---

    private void AddOrnaments(Ornaments ornaments)
    {
        var models = new Dictionary<OrnamentType, (Form Form, OrnamentModel Model)>(); var meshes = new Dictionary<object, ModelMesh>();
        foreach (var (node, type, finish) in ornaments.Batches)
        {
            if (!models.TryGetValue(type, out var found)) { var model = OrnamentModel.Build(type, By(0.4f, 0.7f, 1f)); models[type] = found = (Read(model.Mesh), model); }
            var copies = CopiesOf(node, node.Transform).ConvertAll(c => c with { Data = OrnamentInstances.Unpack(c.Data) }); var (form, own) = found;
            var few = Few(copies.Select(c => c.Data.X));
            for (int i = 0; i < copies.Count; i++) copies[i] = copies[i] with { Data = copies[i].Data with { X = few[copies[i].Data.X] } };
            _work.Add(() =>
            {
                foreach (var copy in copies)
                {
                    // ornaments that look the same share a mesh; only snow is different on each
                    var pattern = (Pattern)Mathf.RoundToInt(copy.Data.Z); float seed = pattern == Pattern.Snow ? Mathf.Snapped(copy.Data.W, 0.25f) : 0;
                    var key = (type, finish, copy.Data.X, pattern == Pattern.Plain && form.Colors.All(c => PartOf(c) is Part.Body or Part.Metal or Part.Own) ? 0 : copy.Data.Y, pattern, seed);
                    if (!meshes.TryGetValue(key, out var mesh)) meshes[key] = mesh = Dress(type.ToString(), form, own.Mapping, own.Center, own.Extent, finish, Unpack(copy.Data.X), Unpack(copy.Data.Y), pattern, seed, 0);
                    _nodes.Add(new(type.ToString(), mesh, copy.Place, "Ornaments"));
                }
            });
        }
        foreach (var child in ornaments.GetChildren())
            if (child is MultiMeshInstance3D { Multimesh: { Mesh: { } wire } } node && node.Layers != Layers.Ghost && !ornaments.Batches.Exists(b => b.Node == node))
                AddStandard(Read(wire), CopiesOf(node, node.Transform), (StandardMaterial3D)wire.SurfaceGetMaterial(0), "Hooks");
    }

    /// <summary>
    /// With colours that go over into each other every ornament has its own, and so its own mesh and its own picture. Those that
    /// are hard to tell apart become one, until there are few enough.
    /// </summary>
    private static Dictionary<float, float> Few(IEnumerable<float> packed)
    {
        const int most = 32;
        var all = packed.Distinct().Order().ToList();
        for (float near = 0; ; near += 0.01f)
        {
            var kept = new List<(float Packed, Vector3 Color)>(); var found = new Dictionary<float, float>();
            foreach (float one in all)
            {
                int c = (int)one; var color = new Vector3(c >> 16, c >> 8 & 255, c & 255) / 255;
                int same = kept.FindIndex(k => k.Color.DistanceTo(color) <= near);
                if (same < 0) { same = kept.Count; kept.Add((one, color)); }
                found[one] = kept[same].Packed;
            }
            if (kept.Count <= most) return found;
        }
    }

    private void AddTopper(Topper topper, TopperOptions options)
    {
        foreach (var child in topper.GetChildren())
        {
            if (child is not MultiMeshInstance3D node) continue;
            var form = Read(node.Multimesh.Mesh); var copy = CopiesOf(node, node.Transform)[0]; var data = OrnamentInstances.Unpack(copy.Data);
            // read now: the design can be edited while the model is made
            var (middle, finish, glow) = (Vector3.Up * TopperModel.Middle(options.Type), options.Finish, options.Glow);
            _work.Add(() => _nodes.Add(new("Topper", Dress("Topper", form, OrnamentModel.Mappings.Ball, middle, 0.5f, finish,
                Unpack(data.X), Unpack(data.Y), Pattern.Plain, 0, glow), copy.Place, null)));
        }
    }

    private static Vector3 Unpack(float packed) { int c = (int)packed; return Linear(Color.Color8((byte)(c >> 16), (byte)(c >> 8), (byte)c)); }
    private static Part PartOf(Color color) => (Part)(Mathf.RoundToInt(color.A * 255 / 20) - 1);

    private ModelMesh Dress(string name, Form form, OrnamentModel.Mappings mapping, Vector3 center, float extent, Finish finish, Vector3 main, Vector3 second, Pattern pattern, float seed, float glow)
    {
        var mesh = new ModelMesh(name);
        bool isGlass = finish == Finish.Glass, isGlitter = finish == Finish.Glitter;
        var (metallic, roughness) = finish switch { Finish.Glossy => (0.4f, 0.1f), Finish.Satin => (0.35f, 0.35f), Finish.Matte => (0, 0.8f), Finish.Glitter => (0.45f, 0.4f), _ => (0, 0.05f) };
        float shine = 0.4f * glow;
        string title = $"{name} {finish}".ToLowerInvariant();

        float reach = 0.01f, tall = 0.01f; var radii = new float[33];

        // the top of a box has snow on it, its sides have less and its bottom none: each has a part of the picture
        const int edge = 2;
        bool isBox = mapping == OrnamentModel.Mappings.Box && pattern != Pattern.Plain;
        static float Grain(float x, float y) => 0.55f + 0.9f * Hash3(new(Mathf.Floor(x), Mathf.Floor(y), 7)).X;

        // clear glass is hardly seen, coloured glass tints what is behind it
        static float Clear(Vector3 color) => Mathf.Lerp(0.55f, 0.22f, Math.Min(color.X, Math.Min(color.Y, color.Z)) / Math.Max(Math.Max(color.X, Math.Max(color.Y, color.Z)), 0.02f));

        // glass is seen through and glitter is grainy: both need a picture, plain colours do not
        Look Coat(Vector3 a, Vector3 b, Pattern printed) => printed == Pattern.Plain && !isGlass && !isGlitter ? null
            : new(printed == Pattern.Plain ? title : $"{title} {printed}".ToLowerInvariant(), Print(a, b, printed), metallic, roughness, false, shine);
        Look body = Coat(main, second, pattern), other = Coat(second, second, Pattern.Plain), bare = Coat(main, main, Pattern.Plain), candy = null;
        Vector2 Flat(Vector3 q, Vector3 n) => mapping != OrnamentModel.Mappings.Box || n.Z > Math.Max(n.X, n.Y) ? new(q.X, q.Y) : n.X > n.Y ? new(q.Z, q.Y) : new(q.X, q.Z);
        for (int i = 0; i < form.Points.Length; i++)
        {
            if (PartOf(form.Colors[i]) != Part.Body) continue;
            var q = (form.Points[i] - center) / extent;
            reach = Math.Max(reach, Math.Max(Math.Abs(q.X), Math.Max(Math.Abs(q.Y), mapping == OrnamentModel.Mappings.Box ? Math.Abs(q.Z) : 0))); tall = Math.Max(tall, Math.Abs(q.Y));
        }
        for (int i = 0; i < form.Points.Length; i++)
        {
            if (PartOf(form.Colors[i]) != Part.Body) continue;
            var q = (form.Points[i] - center) / extent; int row = Mathf.RoundToInt((q.Y / tall + 1) / 2 * (radii.Length - 1));
            radii[row] = Math.Max(radii[row], new Vector2(q.X, q.Z).Length());
        }
        for (int i = 1; i < radii.Length; i++) if (radii[i] == 0) radii[i] = radii[i - 1];

        var placed = new Dictionary<(Piece, int, float), int>();
        for (int t = 0; t < form.Indices.Length; t += 3)
        {
            int a = form.Indices[t], b = form.Indices[t + 1], c = form.Indices[t + 2];
            var part = PartOf(form.Colors[a]);
            if (part == Part.Candy)
            {
                // the stripes repeat along the tube
                candy ??= new($"{title} stripes", new Picture("Stripes", isGlitter ? 512 : 128, isGlitter ? 128 : 4, (x, y) =>
                {
                    var color = Mix(main, second, Candy(isGlitter ? x / 512 : x / 128)) * (isGlitter ? Grain(x, y) : 1);
                    return new(color.X, color.Y, color.Z, isGlass ? Clear(color) : 1);
                }) { HasAlpha = isGlass }, metallic * 0.25f, Math.Max(roughness, 0.05f), false, shine);
                var piece = mesh.Of(Darker(candy, a, b, c));
                piece.Triangle(Put(piece, a, Stripe(a)), Put(piece, b, Stripe(b)), Put(piece, c, Stripe(c)));
                Vector2 Stripe(int i) => new(form.Uvs[i].Y * 5.2f + form.Uvs[i].X, isGlitter ? form.Uvs[i].X : 0.5f);
                continue;
            }
            var coat = part switch { Part.Body => body, Part.Second => other, Part.Plain => bare, _ => null };
            if (coat != null)
            {
                var piece = mesh.Of(Darker(coat, a, b, c));
                var places = Places(a, b, c, part == Part.Body && isBox ? coat.Picture.Height : 0);
                piece.Triangle(Put(piece, a, places[0]), Put(piece, b, places[1]), Put(piece, c, places[2]));
                continue;
            }
            var look = part switch
            {
                Part.Metal => Plain("Brass", 0.85f, 0.25f), Part.Own => Plain("Painted", 0, 0.75f), Part.Icing => Plain("Icing", 0, 0.45f),
                _ => Plain(title, metallic, roughness, false, shine),
            };
            var plain = mesh.Of(look);
            var tones = new[] { a, b, c }.Select(i => _shades.Tone(Tone(i))).ToArray();
            if (tones[0].Ramp != tones[1].Ramp || tones[0].Ramp != tones[2].Ramp) Array.Fill(tones, _shades.Tone((Tone(a) + Tone(b) + Tone(c)) / 3));
            plain.Triangle(Put(plain, a, Shades.At(tones[0].Ramp, tones[0].Along)), Put(plain, b, Shades.At(tones[1].Ramp, tones[1].Along)), Put(plain, c, Shades.At(tones[2].Ramp, tones[2].Along)));

            Vector3 Tone(int i) => part is Part.Metal or Part.Own ? Linear(form.Colors[i]) : (part is Part.Body or Part.Plain ? main : second) * form.Colors[i].R;
        }
        return mesh;

        // hollows are darker. Pictures know nothing of that, so there are up to eight darker versions of the look
        Look Darker(Look look, int a, int b, int c)
        {
            float tone = (form.Colors[a].R + form.Colors[b].R + form.Colors[c].R) / 3;
            float dim = Mathf.Clamp(Mathf.Snapped(isGlass ? Mathf.Lerp(1, tone, 0.5f) : tone, 0.125f), 0.125f, 1);
            return look with { Dim = dim, Glow = look.Glow * dim };
        }

        // a vertex is there once for each place in the picture
        int Put(Piece piece, int i, Vector2 uv)
        {
            var key = (piece, i, uv.X * 31 + uv.Y);
            return placed.TryGetValue(key, out int at) ? at : placed[key] = piece.Vertex(form.Points[i], form.Normals[i], uv);
        }

        // "side" is the size of a part of the picture of a box in pixels, 0 when it has only one
        Vector2[] Places(int a, int b, int c, int side)
        {
            int[] corners = [a, b, c];
            var qs = Array.ConvertAll(corners, i => (form.Points[i] - center) / extent);
            if (mapping is OrnamentModel.Mappings.Flat or OrnamentModel.Mappings.Box)
            {
                var sum = form.Normals[a] + form.Normals[b] + form.Normals[c]; var n = sum.Abs();
                int face = n.Y < Math.Max(n.X, n.Z) ? 0 : sum.Y > 0 ? 1 : 2;
                return Array.ConvertAll(qs, q =>
                {
                    var flat = Flat(q, n) / reach; var uv = new Vector2(0.5f + 0.5f * flat.X, 0.5f - 0.5f * flat.Y);
                    return side == 0 ? uv : new((face * side + edge + uv.X * (side - 2 * edge)) / (3 * side), (edge + uv.Y * (side - 2 * edge)) / side);
                });
            }
            var turns = Array.ConvertAll(qs, q => new Vector2(q.X, q.Z).Length() < 1e-3f ? float.NaN : Fract(Mathf.Atan2(q.Z, q.X) / Mathf.Tau));
            Unroll(turns);
            return Enumerable.Range(0, 3).Select(k => new Vector2(turns[k], 0.5f - 0.5f * (mapping == OrnamentModel.Mappings.Ball ? Mathf.Asin(Mathf.Clamp(qs[k].Y / Math.Max(qs[k].Length(), 1e-4f), -1, 1)) / (Mathf.Pi / 2) : qs[k].Y / tall))).ToArray();
        }

        // the way back from the picture to the place on the body
        Picture Print(Vector3 a, Vector3 b, Pattern printed)
        {
            bool around = mapping is OrnamentModel.Mappings.Ball or OrnamentModel.Mappings.Turned, parts = isBox && printed != Pattern.Plain;
            int high = printed == Pattern.Plain && !isGlitter ? 4 : By(128, 256, 512), wide = around ? 2 * high : high * (parts ? 3 : 1);
            return new($"{name} {printed}", wide, high, (x, y) =>
            {
                float u = x / wide, v = 1 - 2 * y / high, turn = u * Mathf.Tau, radius = 1; Vector3 q; var flat = Vector2.Zero; float up;
                if (mapping == OrnamentModel.Mappings.Ball) { float way = v * Mathf.Pi / 2; q = new(Mathf.Cos(turn) * Mathf.Cos(way), Mathf.Sin(way), Mathf.Sin(turn) * Mathf.Cos(way)); up = q.Y; }
                else if (around) { radius = radii[Math.Clamp(Mathf.RoundToInt((v + 1) / 2 * (radii.Length - 1)), 0, radii.Length - 1)]; q = new(Mathf.Cos(turn) * radius, v * tall, Mathf.Sin(turn) * radius); up = 0.55f * q.Y; }
                else
                {
                    int face = parts ? Math.Min((int)(x / high), 2) : 0;
                    if (parts) { u = (x - face * high - edge) / (high - 2 * edge); v = 1 - 2 * (y - edge) / (high - 2 * edge); }
                    flat = new Vector2(2 * u - 1, v) * reach;
                    float end = face == 1 ? 1 : -1;
                    (q, up) = face == 0 ? (new(flat.X, flat.Y, 0.3f), 0.55f * flat.Y) : (new Vector3(flat.X, end * tall, flat.Y), Mathf.Lerp(end * tall, end, 0.45f));
                }
                float mask = PatternMask(printed, mapping, q, flat, up, radius, q * extent + center, seed);
                var color = Mix(a, b, mask);
                if (isGlitter) color *= Grain(x, y);
                return new(color.X, color.Y, color.Z, isGlass ? Mathf.Lerp(Clear(color), 0.9f, mask) : 1);
            }) { HasAlpha = isGlass };
        }
    }

    // --- lights: bulb, bulb_wax, wire ---

    private void AddLights(LightStrings lights)
    {
        foreach (var (node, bulbs) in lights.Shown)
        {
            var copies = CopiesOf(node, node.Transform); var mesh = node.Multimesh.Mesh;
            // the colour each bulb has in the palette, whatever its effect does right now
            for (int i = 0; i < copies.Count; i++) { var c = bulbs.Tint(i); copies[i] = copies[i] with { Data = new(c.X, c.Y, c.Z, bulbs.Brightness) }; }
            for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
            {
                var material = mesh.SurfaceGetMaterial(surface); string shader = ShaderOf(material);
                // a candle that is off has no flame
                if (shader is "bulb_halo" || shader == "bulb" && bulbs.Brightness < 0.02f && ((ShaderMaterial)material).GetShaderParameter("is_flame").AsBool()) continue;
                var form = Read(mesh, surface);
                if (shader == "") AddStandard(form, copies, (StandardMaterial3D)material, "Lights");
                else if (shader == "bulb_wax")
                {
                    var wax = Linear(new Color(0.93f, 0.87f, 0.74f));
                    _work.Add(() => { foreach (var copy in copies) AddToned(Merged("Lights").Of(Plain("Wax", 0, 0.45f)), form, copy.Place, _ => wax); });
                }
                else
                {
                    var look = Plain("Bulbs", 0, 0.2f, false, 3 * bulbs.Brightness, 0.3f);
                    _work.Add(() =>
                    {
                        foreach (var copy in copies)
                        {
                            var tint = new Vector3(copy.Data.X, copy.Data.Y, copy.Data.Z);
                            tint = Mix(new(Mathf.Pow(tint.X, 1.3f), Mathf.Pow(tint.Y, 1.3f), Mathf.Pow(tint.Z, 1.3f)), Vector3.One, 0.08f);
                            // white light is not to outshine coloured light
                            tint /= 0.65f + 0.6f * (0.2126f * tint.X + 0.7152f * tint.Y + 0.0722f * tint.Z);
                            tint /= Math.Max(1, Math.Max(tint.X, Math.Max(tint.Y, tint.Z)));
                            // flat shapes are brightest in the middle (see BulbShape)
                            AddToned(Merged("Lights").Of(look), form, copy.Place, i => form.Colors[i].G > 0.5f && form.Colors[i].B < 0.5f ? tint * Mathf.Lerp(0.35f, 1, form.Colors[i].R) : tint);
                        }
                    });
                }
            }
        }
        foreach (var child in lights.Wires) AddSurface(child, child.Transform, child.Mesh, 0, child.Mesh.SurfaceGetMaterial(0), "Wires");
    }

    // --- garlands: garland_piece, garland_tinsel, garland_ribbon ---

    // the pieces are made for close views; there are thousands of them
    private MeshKit Lighter(Node3D node)
    {
        string piece = node.GetMeta("piece", "").AsString();
        if (piece == "tinsel") return By(GarlandPieces.Tinsel(20, 2.6f), GarlandPieces.Tinsel(48, 1.5f), GarlandPieces.Tinsel(110));
        if (piece.StartsWith("bead")) return GarlandPieces.Bead(0.5f, By(6, 8, 14));
        if (piece.StartsWith("popcorn")) return By(GarlandPieces.Popcorn(piece[^1] - '0', 5, 3), GarlandPieces.Popcorn(piece[^1] - '0', 6, 4), null);
        return null;
    }

    private void AddPieces(Form form, List<Copy> copies, Material material, string shader)
    {
        bool isFoil = shader == "garland_tinsel";
        float shine = Number(material, "shine", 0.8f), pearl = 0.2f * Number(material, "pearl", 0);
        var look = isFoil ? Plain("Tinsel", 0.55f * shine, Mathf.Lerp(0.95f, 0.3f, shine), true) : Plain("Garland", 0.8f * Number(material, "metallic", 0), Number(material, "roughness", 0.5f));
        _work.Add(() =>
        {
            foreach (var copy in copies)
            {
                var tint = Mix(new(copy.Data.X, copy.Data.Y, copy.Data.Z), new(1, 0.92f, 0.95f), pearl);
                AddToned(Merged("Garlands").Of(look), form, copy.Place, i => tint * new Vector3(form.Colors[i].R, form.Colors[i].G, form.Colors[i].B));
            }
        });
    }

    private void AddRibbon(Form form, Material material)
    {
        var colors = ((ShaderMaterial)material).GetShaderParameter("colors").AsVector3Array(); int count = (int)Number(material, "color_count", 1); float shine = Number(material, "shine", 0.8f);
        _work.Add(() =>
        {
            var picture = new Picture("Ribbon", 128, 4, (x, _) =>
            {
                float side = Math.Abs(x / 64 - 1); var color = colors[0];
                if (count > 1 && side > 0.76f) color = colors[1];
                float room = 0.62f / Math.Max(count - 2, 1);
                for (int i = 2; i < count; i++) if (Math.Abs(side - 0.62f + (i - 1.5f) * room) < Math.Min(room * 0.28f, 0.10f)) color = colors[i];
                return Solid(side > 0.9f ? color * 0.8f : color);
            });
            var piece = Merged("Garlands").Of(new("Ribbon", picture, Mathf.Snapped(0.35f * shine, 0.05f), Mathf.Lerp(0.95f, 0.36f, shine), true));
            int first = piece.Points.Count;
            for (int i = 0; i < form.Points.Length; i++) piece.Vertex(form.Points[i], form.Normals[i], new(Mathf.Clamp(form.Uvs[i].X, 0.004f, 0.996f), 0.5f));
            for (int t = 0; t < form.Indices.Length; t += 3) piece.Triangle(first + form.Indices[t], first + form.Indices[t + 1], first + form.Indices[t + 2]);
        });
    }

    // --- under the tree: room_prop, base_skirt, base_gift ---

    private void AddFoot(TreeShape shape)
    {
        using var mesh = Stand.Build(StandType.None, shape.Options.TrunkColor, Stand.SizeFor(StandType.None, shape), shape.TrunkRadius);
        AddProp(Read(mesh), [new(Transform3D.Identity, default, Colors.White)], "Trunk");
    }

    private void AddBase(BaseItems items)
    {
        foreach (var child in items.GetChildren())
            if (child is Node3D { Visible: true } node) AddNodesOf(node, node.Name);
        if (_parcels.Count > 0) _work.Add(WrapParcels);
    }

    // a node itself and what is under it
    private void AddNodesOf(Node3D node, string name)
    {
        if (node is MeshInstance3D { Mesh: { } mesh } drawn) for (int s = 0; s < mesh.GetSurfaceCount(); s++) AddSurface(drawn, drawn.Transform, mesh, s, drawn.MaterialOverride ?? mesh.SurfaceGetMaterial(s), name);
        AddNodes(node, name);
    }

    private void AddProp(Form form, List<Copy> copies, string name)
    {
        _work.Add(() =>
        {
            var mesh = Merged(name);
            // the kinds of material (see Stuff) one after the other
            foreach (var kind in form.Indices.Where((_, i) => i % 3 == 0).GroupBy(i => (Stuff)Mathf.RoundToInt(form.Colors[i].A * 20)).Select(g => g.Key).ToList())
            {
                var part = Only(form, i => (Stuff)Mathf.RoundToInt(form.Colors[i].A * 20) == kind);
                var (look, shade) = kind switch
                {
                    Stuff.WoodX or Stuff.WoodY or Stuff.WoodZ => (Plain("Wood", 0, 0.45f), 0.88f), Stuff.Fabric => (Plain("Fabric", 0, 0.95f), 1f), Stuff.Metal => (Plain("Metal", 0.85f, 0.35f), 1f),
                    Stuff.Lamp or Stuff.LitWindow or Stuff.Flame => (Plain("Lamp", 0, 0.9f, false, 2), 1f), Stuff.Glaze => (Plain("Glaze", 0, 0.15f), 1f), Stuff.Mirror => (Plain("Mirror", 1, 0), 1f),
                    Stuff.Marble => (Plain("Marble", 0, 0.4f), 0.97f), Stuff.Greenery or Stuff.Earth or Stuff.Snow or Stuff.Plaster or Stuff.Brick or Stuff.Embers => (Plain("Rough", 0, 0.9f), 0.95f), _ => (Plain("Paint", 0, 0.6f), 1f),
                };
                foreach (var copy in copies) AddToned(mesh.Of(look), part, copy.Place, i => Linear(part.Colors[i]) * shade);
            }
        });
    }

    // the triangles whose first corner fits, with only the vertices they need
    private static Form Only(Form form, Func<int, bool> fits)
    {
        var places = new Dictionary<int, int>(); var from = new List<int>(); var indices = new List<int>();
        for (int t = 0; t < form.Indices.Length; t += 3)
            if (fits(form.Indices[t])) for (int k = 0; k < 3; k++) { int i = form.Indices[t + k]; if (!places.TryGetValue(i, out int at)) { places[i] = at = from.Count; from.Add(i); } indices.Add(at); }
        return new(from.Select(i => form.Points[i]).ToArray(), from.Select(i => form.Normals[i]).ToArray(), null, null, null, from.Select(i => form.Colors[i]).ToArray(), indices.ToArray());
    }

    private void AddSkirt(Form form, Material material)
    {
        Vector3 cloth = ColorOf(material, "cloth"), trim = ColorOf(material, "trim"); float radius = Number(material, "radius", 0.7f), band = Number(material, "band", 0.07f), reach = radius * 1.02f;
        int size = By(512, 1024, 2048);
        _work.Add(() =>
        {
            float ring = radius - band - 0.085f, count = Math.Max(Mathf.Round(Mathf.Tau * ring / 0.17f), 6);
            var picture = new Picture("Skirt", size, size, (x, y) =>
            {
                var p = new Vector2(x / size * 2 - 1, y / size * 2 - 1) * reach; float r = p.Length(), around = Fract(Mathf.Atan2(p.Y, p.X) / Mathf.Tau);
                var place = new Vector3(p.X, 0, p.Y); float fur = 0.6f * Noise(place * 85) + 0.4f * Noise(place * 190);
                if (radius - r < band + 0.004f * Mathf.Sin(around * 300) * Mathf.Sin(around * 171)) return Solid(trim * (0.62f + 0.55f * fur));
                var color = cloth * (0.86f + 0.22f * Noise(place * 24) + 0.12f * (Noise(place * 420) - 0.5f));
                // embroidery: large and small flakes in turns, dots between, a stitched line on both sides
                float cell = around * count; var q = new Vector2((Fract(cell) - 0.5f) * Mathf.Tau * r / count, r - ring);
                bool thread = IsFlake(q, Mathf.PosMod(Mathf.Floor(cell), 2) < 0.5f ? 0.052f : 0.034f) || new Vector2(Math.Abs(q.X) - Mathf.Tau * ring / count * 0.5f, q.Y).Length() < 0.0055f
                    || Math.Abs(Math.Abs(q.Y) - 0.068f) < 0.002f && Wave(cell * 9) > 0.2f;
                return Solid(thread && ring > 0.14f && r > 0.02f ? trim * 0.92f : color);
            });
            var piece = Merged("Skirt").Of(new("Felt", picture, 0, 0.95f, true));
            foreach (var (p, n) in form.Points.Zip(form.Normals)) piece.Vertex(p, n, new Vector2(p.X, p.Z) / reach / 2 + Vector2.One / 2);
            for (int t = 0; t < form.Indices.Length; t += 3) piece.Triangle(form.Indices[t], form.Indices[t + 1], form.Indices[t + 2]);
        });
    }

    private readonly List<(Form Form, Copy Copy)> _parcels = new();
    private void AddParcels(Form form, List<Copy> copies) { foreach (var copy in copies) _parcels.Add((form, copy)); }

    // every parcel has three squares in the picture: top, side and front; on a round one the way around takes the last two
    private void WrapParcels()
    {
        int side = By(128, 256, 384), columns = Mathf.CeilToInt(Mathf.Sqrt(_parcels.Count / 3f)), rows = (_parcels.Count + columns - 1) / columns;
        const float edge = 3;
        var sizes = _parcels.ConvertAll(p => p.Copy.Place.Basis.Scale);
        var picture = new Picture("Wrapping paper", 3 * side * columns, side * rows, (x, y) =>
        {
            int column = (int)(x / (3 * side)), i = (int)(y / side) * columns + column;
            if (i >= _parcels.Count) return Solid(Vector3.Zero);
            float lx = x - column * 3 * side, ly = y % side; int face = (int)(lx / side); bool round = _parcels[i].Copy.Data.Z > 0.5f;
            if (round && face > 0) { face = 1; lx -= side; } else lx -= face * side;
            var (low, high) = Bounds(sizes[i], face, round); float wide = round && face > 0 ? 2 * side : side;
            return Solid(Paper(_parcels[i].Copy, new(Mathf.Lerp(low.X, high.X, (lx - edge) / (wide - 2 * edge)), Mathf.Lerp(low.Y, high.Y, (ly - edge) / (side - 2 * edge)))));
        });
        var piece = Merged("Gifts").Of(new("Wrapping paper", picture, 0, 0.45f));
        for (int i = 0; i < _parcels.Count; i++)
        {
            var (form, copy) = _parcels[i]; bool round = copy.Data.Z > 0.5f; var size = sizes[i];
            var turn = copy.Place.Basis.Inverse().Transposed();
            for (int t = 0; t < form.Indices.Length; t += 3)
            {
                var n = Vector3.Zero; for (int k = 0; k < 3; k++) n += form.Normals[form.Indices[t + k]].Abs();
                int face = n.Y > 2.1f ? 0 : round || n.X > n.Z ? 1 : 2, first = piece.Points.Count;
                var (low, high) = Bounds(size, face, round); float wide = round && face > 0 ? 2 * side : side;
                var turns = new float[3];
                for (int k = 0; k < 3; k++) { var p = form.Points[form.Indices[t + k]]; turns[k] = new Vector2(p.X, p.Z).Length() < 1e-4f ? float.NaN : Fract(Mathf.Atan2(p.Z, p.X) / Mathf.Tau); }
                Unroll(turns);
                for (int k = 0; k < 3; k++)
                {
                    int v = form.Indices[t + k]; var at = form.Points[v] * size;
                    var p = face == 0 ? new Vector2(at.X, at.Z) : round ? new(turns[k] * Mathf.Tau * size.X / 2, at.Y) : face == 1 ? new(at.Z, at.Y) : new(at.X, at.Y);
                    var share = (p - low) / (high - low);
                    var pixel = new Vector2((i % columns * 3 + face) * side + edge + share.X * (wide - 2 * edge), i / columns * side + edge + share.Y * (side - 2 * edge));
                    piece.Vertex(copy.Place * form.Points[v], (turn * form.Normals[v]).Normalized(), pixel / new Vector2(picture.Width, picture.Height));
                }
                piece.Triangle(first, first + 1, first + 2);
            }
        }

        // the part of the paper that a face shows, in metres
        static (Vector2, Vector2) Bounds(Vector3 size, int face, bool round) => face == 0 ? (new(-size.X / 2, -size.Z / 2), new(size.X / 2, size.Z / 2))
            : round ? (new(0, 0), new(1.05f * Mathf.Pi * size.X, size.Y)) : face == 1 ? (new(-size.Z / 2, 0), new(size.Z / 2, size.Y)) : (new(-size.X / 2, 0), new(size.X / 2, size.Y));

        static Vector3 Paper(Copy copy, Vector2 p)
        {
            var paper = Linear(copy.Color); int pattern = Mathf.RoundToInt(copy.Data.X * 8); float bright = 0.2126f * paper.X + 0.7152f * paper.Y + 0.0722f * paper.Z;
            // a paler or a deeper tone of the paper, sometimes gold or white
            var print = copy.Data.Y > 0.62f ? bright > 0.35f ? new(0.62f, 0.38f, 0.12f) : new(0.95f, 0.66f, 0.26f) : bright > 0.35f ? paper * new Vector3(0.52f, 0.46f, 0.44f) : Mix(paper * 2.2f, Vector3.One * 0.75f, 0.18f);
            return Mix(paper, print, ShaderMath.Print(pattern, p) * 0.88f);
        }
    }
}
