using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>What sits on top of the tree.</summary>
public partial class Topper : StagePart
{
    protected override object[] Inputs(TreeDesign design) => new object[] { design.Topper, design.Scene.Light, design.Scene.Setting };

    private readonly Dictionary<TopperType, ArrayMesh> _meshes = new();
    private readonly Dictionary<Finish, ShaderMaterial> _materials = new();

    protected override void Rebuild(TreeDesign design, TreeShape shape)
    {
        Clear();
        var topper = design.Topper;
        if (topper.Type == TopperType.None) return;
        float size = topper.Size / 100, middle = TopperModel.Middle(topper.Type);
        if (!_materials.TryGetValue(topper.Finish, out var material)) _materials[topper.Finish] = material = OrnamentLook.Material(topper.Finish);
        OrnamentLook.SetRoom(material, design.Scene);
        material.SetShaderParameter("body_center", Vector3.Up * middle);
        material.SetShaderParameter("glow", topper.Glow * 1.6f);
        if (!_meshes.TryGetValue(topper.Type, out var mesh)) _meshes[topper.Type] = mesh = TopperModel.Build(topper.Type);
        // the stars and the snowflake are pushed down over the leader, so that their sleeve hardly shows
        var foot = shape.Tip - Vector3.Up * (topper.Type is TopperType.Star or TopperType.MoravianStar or TopperType.Snowflake ? 0.18f * size : 0);
        Add(mesh, new Transform3D(Basis.FromScale(Vector3.One * size), foot));
        if (topper.Type == TopperType.Bow) Add(TopperModel.BowTails(shape, size), Transform3D.Identity);
        if (topper.Glow > 0)
            AddChild(new OmniLight3D
            {
                Position = foot + Vector3.Up * middle * size, LightColor = topper.Color.Lerp(Colors.White, 0.25f), LightEnergy = topper.Glow * (0.25f + 1.6f * size),
                OmniRange = 0.7f + 4 * size, OmniAttenuation = 1.4f, LightSize = 0.3f * size, LightSpecular = 0.4f,
            });
        Layers.Set(this, Layers.Tree);

        // the shader takes the colours from instance data, so even one topper is a multimesh
        void Add(Mesh model, Transform3D place)
        {
            var instance = new OrnamentInstances();
            instance.Add(place, topper.Color, topper.SecondColor, Pattern.Plain, 0.5f);
            using var multimesh = instance.ToMultiMesh(model);
            AddChild(new MultiMeshInstance3D { Multimesh = multimesh, MaterialOverride = material,
                CastShadow = topper.Finish == Finish.Glass ? GeometryInstance3D.ShadowCastingSetting.Off : GeometryInstance3D.ShadowCastingSetting.On });
        }
    }
}
