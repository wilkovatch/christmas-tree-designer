using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace ChristmasTree;

/// <summary>A finished file and what it contains.</summary>
public sealed record ModelFile(byte[] Data, int Triangles);

/// <summary>
/// Makes a 3D model for other programs out of what is on the stage. They do not have this program's shaders, so what those do is
/// done here once and for all: ribbons get their width, snow its lumps, patterns are painted into pictures. <see cref="Gather"/> reads
/// the stage on the main thread; <see cref="Build"/> does the long work on any thread.
/// </summary>
public sealed partial class ModelBuilder
{
    /// <summary>The arrays of a mesh.</summary>
    private sealed record Form(Vector3[] Points, Vector3[] Normals, float[] Tangents, Vector2[] Uvs, Vector2[] Widths, Color[] Colors, int[] Indices);

    /// <summary>One of many: its place, the four numbers its shader reads, and its colour.</summary>
    private readonly record struct Copy(Transform3D Place, Vector4 Data, Color Color);

    /// <summary>Where the user finds the models (the tests use another folder).</summary>
    public static string Folder { get; set; } = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.MyDocuments, System.Environment.SpecialFolderOption.DoNotVerify), "Christmas trees");

    /// <summary>Makes the model in the background and saves it. Throws IOException or UnauthorizedAccessException.</summary>
    public async Task<(string Path, int Size)> Save()
    {
        ModelFile file;
        try { file = await Task.Run(Build); }
        catch (Exception e) when (e is OutOfMemoryException or OverflowException) { throw new IOException(e.Message, e); }
        string path = DesignFiles.NewFile(Folder, _name, ".glb"), unfinished = path + ".new";
        // under its name only when it is whole
        try { await File.WriteAllBytesAsync(unfinished, file.Data); File.Move(unfinished, path); }
        catch { try { File.Delete(unfinished); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } throw; }
        return (path, file.Data.Length);
    }

    private readonly ModelDetail _detail;
    private readonly string _name;
    private readonly Shades _shades = new();
    private readonly List<Action> _work = new();
    private readonly Dictionary<string, ModelMesh> _merged = new();
    private readonly List<ModelNode> _nodes = new();

    private ModelBuilder(ModelDetail detail, string name) { _detail = detail; _name = name; }

    /// <summary>A number that depends on the detail.</summary>
    private T By<T>(T light, T medium, T full) => _detail switch { ModelDetail.Light => light, ModelDetail.Medium => medium, _ => full };

    public static ModelBuilder Gather(Stage stage, ModelOptions options)
    {
        stage.Refresh();
        var builder = new ModelBuilder(options.Detail, stage.Design.Name);
        builder.AddTree(stage.Foliage, stage.Shape);
        builder.AddNodes(stage.Garlands, "Garlands");
        builder.AddLights(stage.LightStrings);
        builder.AddOrnaments(stage.Ornaments);
        builder.AddTopper(stage.Topper, stage.Design.Topper);
        if (options.Base) builder.AddBase(stage.BaseItems);
        // the trunk ends a little above the floor; without a stand, or in snow that is not exported, it needs its foot
        if (!options.Base || stage.BaseItems.IsInSnow) builder.AddFoot(stage.Shape);
        return builder;
    }

    public ModelFile Build()
    {
        foreach (var work in _work) work();
        _work.Clear();
        var nodes = _merged.Values.Select(mesh => new ModelNode(mesh.Name, mesh, Transform3D.Identity, null)).Concat(_nodes).ToList();
        return new(Glb.Write(_name, nodes), nodes.Sum(n => n.Mesh.Triangles));
    }

    /// <summary>The mesh that everything of one kind goes into.</summary>
    private ModelMesh Merged(string name) => _merged.TryGetValue(name, out var mesh) ? mesh : _merged[name] = new(name);

    /// <summary>A look with plain colours. Nearly the same ones are one material.</summary>
    private Look Plain(string name, float metallic, float roughness, bool twoSided = false, float glow = 0, float dim = 1)
        => new(name, _shades, Mathf.Snapped(metallic, 0.05f), Mathf.Snapped(roughness, 0.05f), twoSided, Mathf.Snapped(glow, 0.1f), dim);

    // --- reading the stage ---

    private static Form Read(Mesh mesh, int surface = 0)
    {
        using var arrays = mesh.SurfaceGetArrays(surface);
        return new(Get<Vector3[]>(Mesh.ArrayType.Vertex), Get<Vector3[]>(Mesh.ArrayType.Normal), Get<float[]>(Mesh.ArrayType.Tangent), Get<Vector2[]>(Mesh.ArrayType.TexUV),
            Get<Vector2[]>(Mesh.ArrayType.TexUV2), Get<Color[]>(Mesh.ArrayType.Color), Get<int[]>(Mesh.ArrayType.Index));

        T Get<[MustBeVariant] T>(Mesh.ArrayType type) => arrays[(int)type].VariantType == Variant.Type.Nil ? default : arrays[(int)type].As<T>();
    }

    private static List<Copy> CopiesOf(Node3D node, Transform3D at)
    {
        if (node is not MultiMeshInstance3D { Multimesh: { } many }) return [new(at, default, Colors.White)];
        var data = many.Buffer;
        int colors = many.UseColors ? 4 : 0, stride = 12 + colors + (many.UseCustomData ? 4 : 0), count = many.VisibleInstanceCount >= 0 ? many.VisibleInstanceCount : many.InstanceCount;
        var copies = new List<Copy>(count);
        for (int i = 0; i < count; i++)
        {
            int k = i * stride, c = k + 12 + colors;
            var place = new Transform3D(new Basis(new(data[k], data[k + 4], data[k + 8]), new(data[k + 1], data[k + 5], data[k + 9]), new(data[k + 2], data[k + 6], data[k + 10])), new(data[k + 3], data[k + 7], data[k + 11]));
            copies.Add(new(at * place, many.UseCustomData ? new(data[c], data[c + 1], data[c + 2], data[c + 3]) : default, colors > 0 ? new(data[k + 12], data[k + 13], data[k + 14], data[k + 15]) : Colors.White));
        }
        return copies;
    }

    private static string ShaderOf(Material material) => (material as ShaderMaterial)?.Shader.ResourcePath.GetFile().GetBaseName() ?? "";
    private static float Number(Material material, string name, float fallback) => ((ShaderMaterial)material).GetShaderParameter(name) is { VariantType: not Variant.Type.Nil } value ? value.AsSingle() : fallback;
    private static Vector3 ColorOf(Material material, string name) => ShaderMath.Linear(((ShaderMaterial)material).GetShaderParameter(name).AsColor());

    /// <summary>Everything drawn under a node, for the kinds of surfaces that need no knowledge of the design.</summary>
    private void AddNodes(Node3D root, string name)
    {
        foreach (var child in root.GetChildren()) if (child is Node3D { Visible: true } node) Visit(node, node.Transform);

        void Visit(Node3D node, Transform3D at)
        {
            var mesh = (node as MeshInstance3D)?.Mesh ?? (node as MultiMeshInstance3D)?.Multimesh.Mesh;
            for (int surface = 0; mesh != null && surface < mesh.GetSurfaceCount(); surface++)
                AddSurface(node, at, mesh, surface, ((GeometryInstance3D)node).MaterialOverride ?? mesh.SurfaceGetMaterial(surface), name);
            foreach (var child in node.GetChildren()) if (child is Node3D { Visible: true } inner) Visit(inner, at * inner.Transform);
        }
    }

    private void AddSurface(Node3D node, Transform3D at, Mesh mesh, int surface, Material material, string name)
    {
        string shader = ShaderOf(material);
        if (shader is "base_smoke" or "bulb_halo" or "snow_ground") return;
        var copies = CopiesOf(node, at);
        if (shader is "garland_piece" or "garland_tinsel" && Lighter(node) is { } lighter) { AddPieces(Read(lighter.ToMesh()), copies, material, shader); return; }
        var form = Read(mesh, surface);
        switch (shader)
        {
            case "garland_piece" or "garland_tinsel": AddPieces(form, copies, material, shader); break;
            case "garland_ribbon": AddRibbon(form, material); break;
            case "wire":
            {
                var color = ColorOf(material, "color") * 0.8f; var look = Plain("Wire", Number(material, "metallic", 0), Number(material, "roughness", 0.5f));
                _work.Add(() => AddToned(Merged("Wires").Of(look), form, at, _ => color));
                break;
            }
            case "room_prop": AddProp(form, copies, name); break;
            case "base_gift": AddParcels(form, copies); break;
            case "base_skirt": AddSkirt(form, material); break;
            case "": AddStandard(form, copies, (StandardMaterial3D)material, name); break;
            default: throw new InvalidOperationException($"The model export does not know the shader {shader}");
        }
    }

    // --- plain colours ---

    /// <summary>Adds a mesh with a colour for each vertex. Triangles whose corners have different hues get one colour.</summary>
    private void AddToned(Piece piece, Form form, Transform3D place, Func<int, Vector3> color)
    {
        int first = piece.Points.Count, count = form.Points.Length;
        var turn = place.Basis.Inverse().Transposed();
        var ramps = new int[count];
        for (int i = 0; i < count; i++)
        {
            var (ramp, along) = _shades.Tone(color(i));
            ramps[i] = ramp;
            piece.Vertex(place * form.Points[i], (turn * form.Normals[i]).Normalized(), Shades.At(ramp, along));
        }
        for (int t = 0; t < form.Indices.Length; t += 3)
        {
            int a = form.Indices[t], b = form.Indices[t + 1], c = form.Indices[t + 2];
            if (ramps[a] == ramps[b] && ramps[a] == ramps[c]) { piece.Triangle(first + a, first + b, first + c); continue; }
            var (ramp, along) = _shades.Tone((color(a) + color(b) + color(c)) / 3);
            var uv = Shades.At(ramp, along);
            piece.Triangle(Again(a), Again(b), Again(c));
            int Again(int i) => piece.Vertex(piece.Points[first + i], piece.Normals[first + i], uv);
        }
    }

    private void AddStandard(Form form, List<Copy> copies, StandardMaterial3D material, string name)
    {
        var color = ShaderMath.Linear(material.AlbedoColor); bool tinted = material.VertexColorUseAsAlbedo;
        var look = Plain(tinted ? "Satin" : material.Metallic > 0.3f ? "Metal" : "Plastic", material.Metallic, material.Roughness);
        _work.Add(() =>
        {
            foreach (var copy in copies) { var own = tinted ? color * ShaderMath.Linear(copy.Color) : color; AddToned(Merged(name).Of(look), form, copy.Place, _ => own); }
        });
    }
}
