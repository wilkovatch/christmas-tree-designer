using Godot;

namespace ChristmasTree;

/// <summary>Snow falling everywhere around the camera (snowfall.gdshader moves it).</summary>
public partial class Snowfall : MultiMeshInstance3D
{
    private const int Most = 9000;
    private readonly ShaderMaterial _material = new() { Shader = GD.Load<Shader>("res://Shaders/snowfall.gdshader") };

    public override void _Ready()
    {
        Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = new Vector2(2, 2) },
            InstanceCount = (int)(Most * Quality.Particles) };
        for (int i = 0; i < Multimesh.InstanceCount; i++) Multimesh.SetInstanceTransform(i, Transform3D.Identity);
        MaterialOverride = _material;
        CastShadow = ShadowCastingSetting.Off;
        CustomAabb = new Aabb(new Vector3(-50, -10, -50), new Vector3(100, 60, 100));
    }

    /// <summary>Amount 0..1 and the flakes' brightness (linear).</summary>
    public void Set(float amount, Color color)
    {
        Visible = amount > 0;
        Multimesh.VisibleInstanceCount = Mathf.RoundToInt(Multimesh.InstanceCount * amount);
        _material.SetShaderParameter("color", new Vector3(color.R, color.G, color.B));
    }
}
