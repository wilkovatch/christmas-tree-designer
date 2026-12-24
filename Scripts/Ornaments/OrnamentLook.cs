using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>The materials of ornaments and toppers.</summary>
public static class OrnamentLook
{
    public static ShaderMaterial Material(Finish finish, OrnamentModel model = null)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(finish == Finish.Glass ? "res://Shaders/ornament_glass.gdshader" : "res://Shaders/ornament.gdshader") };
        material.SetShaderParameter("finish", (int)finish);
        if (model != null) SetModel(material, model);
        return material;
    }

    public static void SetModel(ShaderMaterial material, OrnamentModel model)
    {
        material.SetShaderParameter("mapping", (int)model.Mapping);
        material.SetShaderParameter("body_center", model.Center);
        material.SetShaderParameter("body_extent", model.Extent);
    }

    /// <summary>Tells a material how bright the room is that it seems to reflect.</summary>
    public static void SetRoom(ShaderMaterial material, SceneOptions scene)
    {
        material.SetShaderParameter("room_light", 0.015f + 0.75f * scene.Light);
        material.SetShaderParameter("place", (int)scene.Setting);
    }
}

/// <summary>Instances of a mesh for a MultiMesh, with their own colours, pattern and random number as the ornament shaders read them.</summary>
public sealed class OrnamentInstances
{
    private readonly List<float> _data = new();
    public int Count => _data.Count / 16;

    public void Add(Transform3D place, Color main, Color second, Pattern pattern, float seed)
    {
        for (int row = 0; row < 3; row++) { _data.Add(place.Basis.Column0[row]); _data.Add(place.Basis.Column1[row]); _data.Add(place.Basis.Column2[row]); _data.Add(place.Origin[row]); }
        _data.Add(Pack(main)); _data.Add(Pack(second)); _data.Add((int)pattern); _data.Add(seed);
    }

    // 24 bits are exact in a float
    private static float Pack(Color color) => color.R8 * 65536 + color.G8 * 256 + color.B8;

    public MultiMesh ToMultiMesh(Mesh mesh)
    {
        var multi = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = Count };
        if (Count > 0) multi.Buffer = _data.ToArray();
        return multi;
    }
}
