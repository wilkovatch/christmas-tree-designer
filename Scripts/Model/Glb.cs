using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace ChristmasTree;

/// <summary>What a surface of a model looks like, in the terms every 3D program knows. Its colours come from a picture.</summary>
/// <param name="Glow">How strongly it shines in the colours of the picture.</param>
/// <param name="Dim">Darkens the picture where light falls on it (a bulb shines, but is not white itself).</param>
public sealed record Look(string Name, Picture Picture, float Metallic, float Roughness, bool TwoSided = false, float Glow = 0, float Dim = 1);

/// <summary>Triangles with one look.</summary>
public sealed class Piece
{
    public readonly List<Vector3> Points = new(), Normals = new();
    public readonly List<Vector2> Uvs = new();
    public readonly List<int> Indices = new();

    public int Vertex(Vector3 point, Vector3 normal, Vector2 uv)
    {
        Points.Add(point); Normals.Add(normal); Uvs.Add(uv);
        return Points.Count - 1;
    }

    /// <summary>Seen from the side its normals point to: counter-clockwise, as glTF wants it. Triangles without a surface are left out.</summary>
    public void Triangle(int a, int b, int c)
    {
        var face = (Points[b] - Points[a]).Cross(Points[c] - Points[a]);
        if (a == b || b == c || a == c || face == Vector3.Zero) return;
        Indices.Add(a);
        if (face.Dot(Normals[a] + Normals[b] + Normals[c]) < 0) { Indices.Add(c); Indices.Add(b); } else { Indices.Add(b); Indices.Add(c); }
    }
}

public sealed class ModelMesh(string name)
{
    public string Name { get; } = name;
    public Dictionary<Look, Piece> Pieces { get; } = new();
    public Piece Of(Look look) => Pieces.TryGetValue(look, out var piece) ? piece : Pieces[look] = new();
    public int Triangles => Pieces.Values.Sum(p => p.Indices.Count / 3);
}

/// <summary>A mesh at a place. Several nodes can share a mesh.</summary>
public sealed record ModelNode(string Name, ModelMesh Mesh, Transform3D Place, string Group);

/// <summary>Writes a glTF 2.0 file in one piece (.glb), textures included.</summary>
public static class Glb
{
    private const int Float = 5126, UInt = 5125, UShort = 5123, Points = 34962, Indices = 34963;

    public static byte[] Write(string name, IReadOnlyList<ModelNode> nodes)
    {
        using var data = new MemoryStream();
        var writer = new BinaryWriter(data);
        var views = new List<object>(); var accessors = new List<object>(); var meshes = new List<object>(); var materials = new List<object>();
        var images = new List<object>(); var textures = new List<object>();
        var lookIds = new Dictionary<Look, int>(); var pictureIds = new Dictionary<Picture, int>(); var meshIds = new Dictionary<ModelMesh, int>();
        bool shines = false;

        foreach (var mesh in nodes.Select(n => n.Mesh).Distinct())
        {
            var primitives = new List<object>();
            foreach (var (look, piece) in mesh.Pieces)
            {
                if (piece.Indices.Count == 0) continue;
                var attributes = new Dictionary<string, int> { ["POSITION"] = AddPoints(piece.Points, true), ["NORMAL"] = AddPoints(piece.Normals.ConvertAll(Unit), false), ["TEXCOORD_0"] = AddUvs(piece.Uvs, look.Picture) };
                primitives.Add(new { attributes, indices = AddIndices(piece), material = Material(look) });
            }
            if (primitives.Count == 0) continue;
            meshIds[mesh] = meshes.Count;
            meshes.Add(new { name = mesh.Name, primitives });
        }

        // the root, then the groups, then what is in them
        var shown = nodes.Where(n => meshIds.ContainsKey(n.Mesh)).ToList();
        var groups = shown.Select(n => n.Group).Where(g => g != null).Distinct().ToList();
        var all = new List<object> { null };
        foreach (string group in groups) all.Add(new { name = group, children = Enumerable.Range(0, shown.Count).Where(i => shown[i].Group == group).Select(i => 1 + groups.Count + i).ToArray() });
        foreach (var node in shown) all.Add(NodeOf(node, meshIds[node.Mesh]));
        all[0] = new { name, children = Enumerable.Range(1, groups.Count).Concat(Enumerable.Range(0, shown.Count).Where(i => shown[i].Group == null).Select(i => 1 + groups.Count + i)).ToArray() };

        var root = new Dictionary<string, object>
        {
            ["asset"] = new { version = "2.0", generator = "Christmas Tree Designer" }, ["scene"] = 0, ["scenes"] = new[] { new { nodes = new[] { 0 } } }, ["nodes"] = all,
            ["meshes"] = meshes, ["materials"] = materials, ["textures"] = textures, ["images"] = images,
            // the shades are exact in the middle of their pixels; the other pictures go around and get smaller with the distance
            ["samplers"] = new object[] { new { magFilter = 9729, minFilter = 9729, wrapS = 33071, wrapT = 33071 }, new { magFilter = 9729, minFilter = 9987, wrapS = 10497, wrapT = 10497 } },
            ["accessors"] = accessors, ["bufferViews"] = views, ["buffers"] = new[] { new { byteLength = Pad() } },
        };
        if (shines) root["extensionsUsed"] = new[] { "KHR_materials_emissive_strength" };
        return Pack(JsonSerializer.SerializeToUtf8Bytes(root), data);

        long Pad() { while (data.Length % 4 != 0) writer.Write((byte)0); return data.Length; }

        int View(long from, int? target)
        {
            views.Add(target == null ? new { buffer = 0, byteOffset = from, byteLength = data.Length - from } : new { buffer = 0, byteOffset = from, byteLength = data.Length - from, target });
            Pad();
            return views.Count - 1;
        }

        int AddPoints(List<Vector3> points, bool bounds)
        {
            long from = data.Length;
            foreach (var p in points) { writer.Write(p.X); writer.Write(p.Y); writer.Write(p.Z); }
            int view = View(from, Points);
            if (bounds)
            {
                Vector3 low = points[0], high = low;
                foreach (var p in points) { low = low.Min(p); high = high.Max(p); }
                accessors.Add(new { bufferView = view, componentType = Float, count = points.Count, type = "VEC3", min = Numbers(low), max = Numbers(high) });
            }
            else accessors.Add(new { bufferView = view, componentType = Float, count = points.Count, type = "VEC3" });
            return accessors.Count - 1;
        }

        int AddUvs(List<Vector2> uvs, Picture picture)
        {
            long from = data.Length;
            var scale = picture.UvScale;
            bool small = uvs.TrueForAll(uv => uv.X * scale.X is >= 0 and <= 1 && uv.Y * scale.Y is >= 0 and <= 1);
            foreach (var uv in uvs)
            {
                var p = uv * scale;
                if (small) { writer.Write((ushort)Mathf.RoundToInt(p.X * 65535)); writer.Write((ushort)Mathf.RoundToInt(p.Y * 65535)); }
                else { writer.Write(p.X); writer.Write(p.Y); }
            }
            int view = View(from, Points);
            accessors.Add(small ? new { bufferView = view, componentType = UShort, normalized = true, count = uvs.Count, type = "VEC2" } : new { bufferView = view, componentType = Float, count = uvs.Count, type = "VEC2" });
            return accessors.Count - 1;
        }

        int AddIndices(Piece piece)
        {
            long from = data.Length;
            bool small = piece.Points.Count < 65535;
            foreach (int i in piece.Indices) if (small) writer.Write((ushort)i); else writer.Write((uint)i);
            accessors.Add(new { bufferView = View(from, Indices), componentType = small ? UShort : UInt, count = piece.Indices.Count, type = "SCALAR" });
            return accessors.Count - 1;
        }

        int Texture(Picture picture)
        {
            if (pictureIds.TryGetValue(picture, out int id)) return id;
            long from = data.Length;
            writer.Write(picture.ToPng());
            images.Add(new { name = picture.Name, mimeType = "image/png", bufferView = View(from, null) });
            textures.Add(new { sampler = picture is Shades ? 0 : 1, source = images.Count - 1 });
            return pictureIds[picture] = textures.Count - 1;
        }

        int Material(Look look)
        {
            if (lookIds.TryGetValue(look, out int id)) return id;
            var texture = new { index = Texture(look.Picture) };
            var material = new Dictionary<string, object>
            {
                ["name"] = look.Name, ["doubleSided"] = look.TwoSided,
                ["pbrMetallicRoughness"] = new { baseColorTexture = texture, baseColorFactor = new[] { look.Dim, look.Dim, look.Dim, 1 }, metallicFactor = look.Metallic, roughnessFactor = look.Roughness },
            };
            if (look.Picture.HasAlpha) material["alphaMode"] = "BLEND";
            if (look.Glow > 0)
            {
                float factor = Math.Min(look.Glow, 1);
                material["emissiveTexture"] = texture; material["emissiveFactor"] = new[] { factor, factor, factor };
                if (look.Glow > 1) { shines = true; material["extensions"] = new { KHR_materials_emissive_strength = new { emissiveStrength = look.Glow } }; }
            }
            materials.Add(material);
            return lookIds[look] = materials.Count - 1;
        }
    }

    private static object NodeOf(ModelNode node, int mesh)
    {
        if (node.Place == Transform3D.Identity) return new { name = node.Name, mesh };
        var (x, y, z, o) = (node.Place.Basis.X, node.Place.Basis.Y, node.Place.Basis.Z, node.Place.Origin);
        return new { name = node.Name, mesh, matrix = new[] { x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, o.X, o.Y, o.Z, 1 } };
    }

    private static float[] Numbers(Vector3 v) => [v.X, v.Y, v.Z];
    private static Vector3 Unit(Vector3 v) => v.LengthSquared() > 1e-12f ? v.Normalized() : Vector3.Up;

    // the header and the two chunks, each filled up to a multiple of four
    private static byte[] Pack(byte[] json, MemoryStream data)
    {
        int text = (json.Length + 3) / 4 * 4, binary = (int)data.Length;
        var file = new byte[12 + 8 + text + 8 + binary];
        using var writer = new BinaryWriter(new MemoryStream(file));
        writer.Write(0x46546C67u); writer.Write(2u); writer.Write((uint)file.Length);
        writer.Write((uint)text); writer.Write(0x4E4F534Au); writer.Write(json);
        for (int i = json.Length; i < text; i++) writer.Write((byte)' ');
        writer.Write((uint)binary); writer.Write(0x004E4942u); writer.Write(data.GetBuffer(), 0, binary);
        return file;
    }
}
