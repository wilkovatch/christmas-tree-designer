using System;
using Godot;

namespace ChristmasTree;

/// <summary>One of the places a tree can stand in. It is built once and then follows the options and the tree's size.</summary>
public abstract partial class Place : Node3D
{
    protected ReflectionProbe Probe { get; private set; }
    private ShaderMaterial _ambient;
    private bool _nudge;

    /// <summary>How far from the trunk things lie on the floor.</summary>
    public float Reach { get; set; }

    /// <summary>How far away the farthest camera is.</summary>
    public float Farthest { get; set; }
    /// <summary>Shadows must reach as far as the tree is away from the camera, but the farther they do, the coarser they are.</summary>
    protected void Reaching(DirectionalLight3D lamp, float usual) => lamp.DirectionalShadowMaxDistance = Math.Max(usual, Farthest + 8);

    /// <summary>Follows the options. Cheap: runs while a slider is dragged.</summary>
    public abstract void Apply(SceneOptions scene, TreeShape shape, Godot.Environment environment);
    /// <summary>What moves on its own, every frame.</summary>
    public virtual void Tick(float delta) { }

    /// <summary>Light from everywhere, by direction (linear colours).</summary>
    protected void SetAmbient(Godot.Environment environment, Color above, Color around, Color below)
    {
        if (_ambient == null)
        {
            _ambient = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/sky_ambient.gdshader") };
            environment.Sky = new Sky { SkyMaterial = _ambient, RadianceSize = Sky.RadianceSizeEnum.Size32, ProcessMode = Sky.ProcessModeEnum.Quality };
            environment.AmbientLightSource = Godot.Environment.AmbientSource.Sky;
            environment.AmbientLightSkyContribution = 1;
            environment.ReflectedLightSource = Godot.Environment.ReflectionSource.Sky;
        }
        _ambient.SetShaderParameter("above", Vector(above));
        _ambient.SetShaderParameter("around", Vector(around));
        _ambient.SetShaderParameter("below", Vector(below));
    }

    protected static Vector3 Vector(Color c) => new(c.R, c.G, c.B);

    /// <summary>What shiny ornaments reflect: the place without the tree, seen from the middle of the tree.</summary>
    protected void PlaceProbe(Vector3 at, Vector3 size, Vector3 center, bool interior)
    {
        if (Probe == null) AddChild(Probe = new ReflectionProbe { Layers = Layers.Scenery | Layers.Lamps, CullMask = Layers.Scenery,
            UpdateMode = ReflectionProbe.UpdateModeEnum.Once, AmbientMode = ReflectionProbe.AmbientModeEnum.Environment, BoxProjection = true,
            BlendDistance = 0.01f }); // up to the walls: the mirror hangs there
        Probe.Interior = interior;
        Probe.Size = size;
        // it renders again when it moves
        _nudge = !_nudge;
        Probe.Position = center + Vector3.Up * (_nudge ? 0.0005f : 0);
        Probe.OriginOffset = at - center;
        Probe.MaxDistance = 300;
    }

    /// <summary>Lets something disappear when the camera passes a vertical plane, given by a horizontal direction and a distance from the tree.</summary>
    protected static void Hide(Node node, Vector3 outward, float limit, string slot = "hide_a")
    {
        if (node is GeometryInstance3D geometry) geometry.SetInstanceShaderParameter(slot, new Vector3(outward.X, outward.Z, limit));
        foreach (var child in node.GetChildren()) Hide(child, outward, limit, slot);
    }
}
