using System;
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
        // the OpenGL renderer keeps only 16 bits of each number: 15 go into each, see unpack in ornament_common.gdshaderinc
        int a = Rgb(main), b = Rgb(second);
        _data.Add(Pack(a >> 9)); _data.Add(Pack(a & 511 | b >> 18 << 9)); _data.Add(Pack(b >> 3 & 32767));
        _data.Add(Pack(b & 7 | (int)pattern << 3 | Math.Clamp((int)(seed * 512), 0, 511) << 6));
    }

    /// <summary>The main and the second colour (24 bits each), the pattern and the random number from the custom data of an instance.</summary>
    public static Vector4 Unpack(Vector4 data)
    {
        int a = Bits(data.X), b = Bits(data.Y), c = Bits(data.Z), d = Bits(data.W);
        return new(a << 9 | b & 511, b >> 9 << 18 | c << 3 | d & 7, d >> 3 & 7, (d >> 6) / 512f);
    }

    private static int Rgb(Color color) => color.R8 << 16 | color.G8 << 8 | color.B8;

    // 14 bits and the sign, as a half precision float that is neither tiny nor infinite
    private static float Pack(int bits) => (float)BitConverter.UInt16BitsToHalf((ushort)((bits & 16383) + 1024 | bits >> 14 << 15));
    private static int Bits(float number) { int half = BitConverter.HalfToUInt16Bits((Half)number); return (half & 32767) - 1024 | half >> 15 << 14; }

    public MultiMesh ToMultiMesh(Mesh mesh) => Instances.Many(mesh, _data.ToArray());
}
