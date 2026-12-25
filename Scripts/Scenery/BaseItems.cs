using System;
using Godot;

namespace ChristmasTree;

/// <summary>What the tree stands in and what lies under it: stand, skirt, gifts, toy train. Each is made again only when something of its own changed.</summary>
public partial class BaseItems : StagePart
{
    private MeshInstance3D _stand, _skirt;
    private Gifts _gifts;
    private Train _train;
    private ShaderMaterial _prop, _cloth, _snow;
    private string _standKey, _skirtKey, _giftsKey;

    // the place matters for the snow around a trunk without a stand
    protected override object[] Inputs(TreeDesign design) => new object[] { design.Base, design.Scene.Setting, design.Tree.TrunkColor };

    /// <summary>How far from the trunk the farthest thing lies.</summary>
    public float Reach => _train.Visible ? _train.Reach : _gifts.Extent;

    /// <summary>The trunk stands in a mound of snow.</summary>
    public bool IsInSnow { get; private set; }

    public override void _Ready()
    {
        _prop = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/room_prop.gdshader") };
        _cloth = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/base_skirt.gdshader") };
        _snow = new ShaderMaterial { Shader = GD.Load<Shader>("res://Shaders/snow_ground.gdshader") };
        AddChild(_stand = new MeshInstance3D { Name = "Stand", MaterialOverride = _prop });
        AddChild(_skirt = new MeshInstance3D { Name = "Skirt", MaterialOverride = _cloth });
        AddChild(_gifts = new Gifts { Name = "Gifts" });
        AddChild(_train = new Train { Name = "Train" });
    }

    protected override void Rebuild(TreeDesign design, TreeShape shape)
    {
        var options = design.Base;
        var size = Stand.SizeFor(options.Stand, shape);
        bool snow = options.Stand == StandType.None && !options.Skirt && design.Scene.Setting == SettingType.Forest;
        IsInSnow = snow;
        string key = $"{options.Stand} {options.StandColor.ToHtml()} {size} {shape.TrunkRadius} {snow} {shape.Options.TrunkColor.ToHtml()}";
        if (key != _standKey)
        {
            _standKey = key;
            Swap(_stand, snow ? Stand.SnowMound(shape.TrunkRadius) : Stand.Build(options.Stand,
                options.Stand == StandType.None ? shape.Options.TrunkColor : options.StandColor, size, shape.TrunkRadius));
            _stand.MaterialOverride = snow ? _snow : _prop;
        }

        float cloth = options.Skirt ? Mathf.Clamp(shape.MaxRadius * 0.9f, size.Foot + 0.18f, 1.35f) : 0;
        _skirt.Visible = options.Skirt;
        key = $"{options.Stand} {size} {cloth} {options.Seed}";
        if (options.Skirt && key != _skirtKey) { _skirtKey = key; Swap(_skirt, Stand.Skirt(options.Stand, size, shape.TrunkRadius, cloth, options.Seed)); }
        _cloth.SetShaderParameter("cloth", options.SkirtColor);
        _cloth.SetShaderParameter("trim", options.SkirtTrim);
        _cloth.SetShaderParameter("radius", cloth);
        _cloth.SetShaderParameter("band", Mathf.Clamp(cloth * 0.1f, 0.03f, 0.075f));

        key = $"{Stage.ShapeKey(design.Tree)} {size} {options.Gifts} {options.GiftSize} {options.Seed} {string.Join(",", options.GiftColors)} {string.Join(",", options.RibbonColors)}";
        if (key != _giftsKey) { _giftsKey = key; _gifts.Arrange(options, shape, size.Foot); }

        _train.Set(options, Math.Max(Math.Max(cloth, size.Foot + 0.1f), _gifts.Extent) + 0.11f, shape.Height);
        Layers.Set(this, Layers.Scenery | Layers.Base);
        // the snow belongs to the forest
        if (snow) _stand.Layers = Layers.Scenery;
    }

    private static void Swap(MeshInstance3D node, ArrayMesh mesh)
    {
        node.Mesh?.Dispose();
        node.Mesh = mesh;
    }
}
