using System;
using System.Collections.Generic;
using Godot;

namespace ChristmasTree;

/// <summary>
/// A living room on Christmas Eve. Every wall has its own space (x along it, +Z into the room) and disappears, with what
/// stands against it, when the camera goes behind it; that is done in the shaders, so reflections always see the whole room.
/// </summary>
public partial class Room : Place
{
    // the ceiling has a layer of its own: the main lamp, which hangs just under it, leaves it alone
    private const uint CeilingLayer = 4;
    private const float Recess = 0.13f, FloorLevel = -0.006f, Rail = 0.92f;

    private static readonly Vector3 LampStand = new(0.12f, 0, -0.62f);

    private readonly Node3D[] _walls = new Node3D[4]; // back, right, front, left
    private readonly MeshInstance3D[] _faces = new MeshInstance3D[4], _panes = new MeshInstance3D[2];
    private readonly ShaderMaterial _wall = Load("room_wall"), _prop = Load("room_prop"), _floorBoards = Load("room_floor"), _rugWool = Load("room_rug");
    private readonly ShaderMaterial[] _night = { Load("room_night"), Load("room_night") };
    private MeshInstance3D _floor, _ceiling, _rug, _frontWindow, _backWindow, _bookcase, _breast;
    private Node3D _hearth, _console, _corner, _door, _pictures, _sideboard;
    private SpotLight3D _key, _moon, _fire;
    private OmniLight3D _fill, _embers, _lamp, _tableLamp;
    private Vector3 _firePlace;
    private float _time, _paneTop;
    private string _size;

    private static ShaderMaterial Load(string name) => ShaderKit.Material(name);

    public override void _Ready()
    {
        AddChild(_floor = new MeshInstance3D { Name = "Floor", MaterialOverride = _floorBoards, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(_ceiling = new MeshInstance3D { Name = "Ceiling", Layers = CeilingLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        AddChild(_rug = new MeshInstance3D { Name = "Rug", MaterialOverride = _rugWool, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        for (int i = 0; i < 4; i++)
        {
            AddChild(_walls[i] = new Node3D { Name = new[] { "Back", "Right", "Front", "Left" }[i], RotationDegrees = new Vector3(0, -90 * i, 0) });
            _walls[i].AddChild(_faces[i] = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        for (int i = 0; i < 2; i++) _walls[i * 2].AddChild(_panes[i] = new MeshInstance3D { MaterialOverride = _night[i], CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _night[1].SetShaderParameter("seed", 0.7f);
        _walls[0].AddChild(_backWindow = new MeshInstance3D());
        _walls[2].AddChild(_frontWindow = new MeshInstance3D());

        _walls[0].AddChild(_hearth = new Node3D { Name = "Fireplace" });
        _hearth.AddChild(_breast = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.DoubleSided });
        _hearth.AddChild(Prop(kit => { Furniture.Fireplace(kit); Furniture.MantelDecorations(kit); }));
        var basket = Prop(Furniture.LogBasket); basket.Position = new Vector3(-1.02f, 0, 0.5f); _hearth.AddChild(basket);
        var flames = new[] { (0.10f, 0.50f, 0.66f), (0.16f, 0.62f, 0.60f), (0.24f, 0.46f, 0.42f) };
        for (int i = 0; i < flames.Length; i++)
        {
            var (z, wide, tall) = flames[i];
            var material = Load("fire");
            material.SetShaderParameter("seed", i * 0.37f + 0.2f);
            _hearth.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(wide * 1.25f, tall) }, MaterialOverride = material,
                Position = new Vector3((i - 1) * 0.03f, 0.10f + tall / 2, z), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        }
        _walls[0].AddChild(_console = Prop(kit => Furniture.Sideboard(kit, false)));

        AddChild(_corner = new Node3D { Name = "Corner" });
        MeshInstance3D table = Prop(Furniture.SideTable), lampStand = Prop(Furniture.FloorLamp);
        table.Position = new Vector3(-0.62f, 0, 0.12f); lampStand.Position = LampStand;
        _corner.AddChild(Prop(Furniture.Armchair)); _corner.AddChild(table); _corner.AddChild(lampStand);
        _walls[1].AddChild(_door = Prop(Furniture.Door));
        _walls[1].AddChild(_pictures = Prop(kit =>
        {
            Furniture.Painting(kit, -0.35f, 1.62f, 0.62f, 0.46f, "7d93a8");
            Furniture.Painting(kit, 0.32f, 1.50f, 0.26f, 0.34f, "9a7f8c");
            Furniture.Painting(kit, 0.32f, 1.95f, 0.26f, 0.2f, "6f9088");
        }));
        _walls[2].AddChild(_sideboard = Prop(kit => { Furniture.Sideboard(kit, true); Furniture.Painting(kit, 0, 1.55f, 0.95f, 0.62f, "8896ad"); }));
        _walls[3].AddChild(_bookcase = Prop(kit =>
        {
            Furniture.Bookcase(kit, 2.15f);
            Furniture.Painting(kit, 1.25f, 1.75f, 0.5f, 0.66f, "8a95a5");
            Furniture.Painting(kit, 1.87f, 1.62f, 0.34f, 0.42f, "a58a78");
        }));

        AddChild(_key = new SpotLight3D { LightCullMask = ~CeilingLayer, ShadowEnabled = true, LightSize = Quality.SoftLamps ? 0.22f : 0, ShadowBias = 0.03f, ShadowNormalBias = 1.2f,
            ShadowBlur = 1.6f, SpotAngle = 62, SpotAngleAttenuation = 0.9f, SpotAttenuation = 0.9f, SpotRange = 14, LightColor = new Color(1, 0.86f, 0.70f), LightSpecular = 0.5f });
        AddChild(_fill = new OmniLight3D { OmniRange = 9, OmniAttenuation = 0.8f, LightColor = new Color(1, 0.88f, 0.74f), LightSpecular = 0 });
        // the projector needs a shadow; nothing casts one
        AddChild(_moon = new SpotLight3D { ShadowEnabled = true, ShadowCasterMask = 1u << 19, SpotAngle = 14, SpotAttenuation = 0.1f, SpotRange = 14,
            LightColor = new Color(0.55f, 0.70f, 1), LightProjector = PaneShadow(), LightSpecular = 0.5f });
        AddChild(_fire = new SpotLight3D { ShadowEnabled = !Quality.IsLite, LightSize = Quality.SoftLamps ? 0.12f : 0, ShadowBias = 0.03f, ShadowNormalBias = 1.2f, ShadowBlur = 1.5f, SpotAngle = 78,
            SpotAngleAttenuation = 0.6f, SpotAttenuation = 0.55f, SpotRange = 7.5f, LightColor = new Color(1, 0.47f, 0.16f), LightSpecular = 0.25f });
        AddChild(_embers = new OmniLight3D { OmniRange = 1.3f, OmniAttenuation = 1.2f, LightColor = new Color(1, 0.40f, 0.10f) });
        AddChild(_lamp = new OmniLight3D { OmniRange = 4.2f, OmniAttenuation = 1.5f, LightColor = new Color(1, 0.74f, 0.45f), LightSpecular = 0.3f });
        AddChild(_tableLamp = new OmniLight3D { OmniRange = 3f, OmniAttenuation = 1.5f, LightColor = new Color(1, 0.74f, 0.45f), LightSpecular = 0.3f });
    }

    private MeshInstance3D Prop(Action<MeshKit> build)
    {
        var kit = new MeshKit();
        build(kit);
        return new MeshInstance3D { Mesh = kit.ToMesh(_prop) };
    }

    // the light of a window with four by two panes, soft at the edges
    private static ImageTexture PaneShadow()
    {
        const int size = 256;
        var image = Image.CreateEmpty(size, size, false, Image.Format.Rgb8);
        static float Bar(float x, float half) => Mathf.SmoothStep(half, half + 0.03f, Math.Abs(x));
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size * 2 - 1, v = (y + 0.5f) / size * 2 - 1;
            float inside = (1 - Mathf.SmoothStep(0.47f, 0.52f, Math.Abs(u))) * (1 - Mathf.SmoothStep(0.67f, 0.72f, Math.Abs(v)));
            float light = inside * Bar(u, 0.035f) * Bar(v, 0.015f) * Bar(Math.Abs(v) - 0.345f, 0.015f);
            image.SetPixel(x, y, new Color(light, light, light));
        }
        return ImageTexture.CreateFromImage(image);
    }

    public override void Apply(SceneOptions scene, TreeShape shape, Godot.Environment environment)
    {
        // the room fits the tree, in steps: closer walls for a small one, a higher ceiling for a tall one
        float r = Mathf.Clamp(Mathf.Ceil(shape.MaxRadius / 0.15f) * 0.15f, 0.35f, 1.7f), back = Math.Max(1.65f + 1.1f * r, Mathf.Ceil((Reach + 0.87f) / 0.15f) * 0.15f), front = back + 1.25f, side = back + 1.5f,
            ceiling = Math.Max(2.9f, Mathf.Ceil((shape.Height + 0.75f) / 0.25f) * 0.25f);
        string size = $"{r:0.00} {back:0.00} {ceiling:0.00} {scene.Fireplace}";
        if (size != _size) { _size = size; Arrange(r, back, front, side, ceiling, scene.Fireplace); }

        float light = scene.Light, glow = Mathf.Pow(light, 1.35f);
        _wall.SetShaderParameter("wall_color", scene.BackdropColor);
        foreach (var night in _night) night.SetShaderParameter("snowfall", scene.Snowfall);
        _prop.SetShaderParameter("lamp", 2.6f * Mathf.Pow(light, 0.6f));
        _key.LightEnergy = 7f * glow;
        _fill.LightEnergy = 0.9f * glow;
        _lamp.LightEnergy = 1.5f * Mathf.Pow(light, 0.8f);
        _tableLamp.LightEnergy = 1.1f * Mathf.Pow(light, 0.8f);
        _key.Visible = _fill.Visible = _lamp.Visible = _tableLamp.Visible = light > 0;
        _moon.LightEnergy = 1.1f - 0.6f * light; // more would make white gifts glare
        _fire.Visible = _embers.Visible = scene.Fireplace;

        // light bounced off the walls, the ceiling and the floor
        var wall = scene.BackdropColor.SrgbToLinear();
        Color warm = new(1, 0.80f, 0.60f), night0 = new(0.016f, 0.022f, 0.040f), fire = scene.Fireplace ? new Color(0.020f, 0.008f, 0.003f) : new Color(0, 0, 0);
        SetAmbient(environment, night0 + fire + warm * 0.34f * glow, night0 + fire + (warm * 0.5f + wall) * 0.30f * glow,
            night0 + fire * 1.5f + warm * new Color(0.20f, 0.13f, 0.08f) * glow);
        environment.BackgroundColor = scene.BackdropColor.Darkened(0.93f - 0.25f * light);
        environment.SsrEnabled = Quality.Level == Quality.Levels.High;
        environment.SsrMaxSteps = 48; environment.SsrFadeIn = 0.1f; environment.SsrFadeOut = 1.5f; environment.SsrDepthTolerance = 0.12f;

        PlaceProbe(new Vector3(0, Mathf.Clamp(shape.Height * 0.5f, 0.6f, 1.6f), 0), new Vector3(side * 2, ceiling + 0.1f, back + front),
            new Vector3(0, ceiling / 2, (front - back) / 2), true);
        Probe.CullMask = Layers.Scenery | CeilingLayer;
    }

    // sizes the room and puts everything in its place
    private void Arrange(float r, float back, float front, float side, float ceiling, bool fireplace)
    {
        float hearthX = -Math.Max(r + 1.35f, 2.0f), windowX = Math.Max(r + 1.3f, 1.95f), paneHalf = 0.62f, paneTop = Mathf.Clamp(ceiling - 0.62f, 2.1f, 3.1f);
        const float paneBottom = 0.97f;
        float middle = (front - back) / 2, length = back + front;
        SetMesh(_floor, Plane(side + 0.12f, length / 2 + 0.12f));
        _floor.Position = new Vector3(0, FloorLevel, middle);
        // the ceiling goes on beyond the walls: a camera behind a hidden wall still looks at it from below
        float wide = side + 8, deep = length / 2 + 8;
        var top = new MeshKit(); top.Use(Stuff.Plaster, "cbc5b8"); top.Quad(new(-wide, 0, -deep), new(wide, 0, -deep), new(wide, 0, deep), new(-wide, 0, deep), Vector3.Down);
        SetMesh(_ceiling, top.ToMesh(_prop));
        _ceiling.Position = new Vector3(0, ceiling, middle);
        float rug = r + 0.95f;
        var wool = new MeshKit(); wool.Lathe(new Vector2[] { new(rug, FloorLevel), new(rug - 0.004f, -0.001f), new(rug * 0.5f, -0.001f), new(0, -0.001f) }, 96);
        SetMesh(_rug, wool.ToMesh());
        _rugWool.SetShaderParameter("radius", rug);

        float[] distance = { back, side, front, side }, half = { side, length / 2, side, length / 2 }, window = { windowX, float.NaN, windowX, float.NaN };
        for (int i = 0; i < 4; i++)
        {
            var inward = _walls[i].Basis.Z;
            _walls[i].Position = -inward * distance[i] + (i % 2 == 1 ? Vector3.Back * middle : Vector3.Zero);
            bool open = !float.IsNaN(window[i]);
            SetMesh(_faces[i], WallMesh(half[i], ceiling, open ? new Rect2(window[i] - paneHalf, paneBottom, paneHalf * 2, paneTop - paneBottom) : null));
            Hide(_walls[i], -inward, distance[i] - 0.75f);
            Hide(_faces[i], -inward, distance[i] + 0.02f);
        }
        foreach (var (pane, frame, x) in new[] { (0, _backWindow, windowX), (1, _frontWindow, windowX) })
        {
            _panes[pane].Position = frame.Position = new Vector3(x, 0, 0);
            if (paneTop == _paneTop) continue;
            var glass = new MeshKit(); glass.Quad(new(-paneHalf, paneBottom, -Recess), new(paneHalf, paneBottom, -Recess), new(paneHalf, paneTop, -Recess),
                new(-paneHalf, paneTop, -Recess), Vector3.Back);
            SetMesh(_panes[pane], glass.ToMesh());
            _night[pane].SetShaderParameter("pane", new Vector4(-paneHalf, paneBottom, paneHalf, paneTop));
            var kit = new MeshKit(); Furniture.Window(kit, paneHalf * 2, paneBottom, paneTop, Recess);
            SetMesh(frame, kit.ToMesh(_prop));
        }
        _paneTop = paneTop;

        _hearth.Visible = fireplace; _console.Visible = !fireplace;
        _hearth.Position = _console.Position = new Vector3(hearthX, 0, 0);
        SetMesh(_breast, BreastMesh(ceiling));
        _corner.Position = new Vector3(side - 0.95f, 0, -back + 0.98f);
        _corner.RotationDegrees = new Vector3(0, -42, 0);
        Hide(_corner, Vector3.Forward, back - 1.5f); Hide(_corner, Vector3.Right, side - 1.5f, "hide_b");
        _door.Position = new Vector3(length / 2 - 1.05f, 0, 0);
        _pictures.Position = new Vector3(-0.1f, 0, 0);
        _sideboard.Position = new Vector3(-Math.Max(r + 1.2f, 1.9f), 0, 0);
        _bookcase.Position = new Vector3(-0.55f, 0, 0);

        _key.LookAtFromPosition(new Vector3(side * 0.42f, ceiling - 0.25f, front - 0.35f), new Vector3(-0.1f, (ceiling - 0.95f) * 0.42f, 0), Vector3.Up);
        _fill.Position = new Vector3(-side * 0.3f, ceiling * 0.55f, front * 0.4f); _fill.OmniRange = side * 2.4f;
        // moonlight falls through the window onto the floor beside the tree
        var pane0 = new Vector3(windowX, (paneBottom + paneTop) / 2, -back);
        var to = new Vector3(windowX - 0.75f, 0, -back + 2.5f);
        var from = pane0 + (pane0 - to).Normalized() * 3.2f;
        _moon.LookAtFromPosition(from, to, Vector3.Up);
        _moon.SpotAngle = Mathf.RadToDeg(Mathf.Atan((paneTop - paneBottom) / 2 / 0.70f / 3.2f));
        _firePlace = new Vector3(hearthX, 0.46f, -back + Furniture.BreastDepth - 0.04f);
        _embers.Position = new Vector3(hearthX, 0.36f, -back + 0.26f);
        _lamp.Position = _corner.Transform * (LampStand + Vector3.Up * Furniture.FloorLampHeight);
        _tableLamp.Position = _walls[2].Transform * (_sideboard.Position + new Vector3(0.52f, 0.8f + Furniture.TableLampHeight, 0.24f));
    }

    private static void SetMesh(MeshInstance3D node, Mesh mesh)
    {
        node.Mesh?.Dispose();
        node.Mesh = mesh;
    }

    private static ArrayMesh Plane(float halfX, float halfZ)
    {
        var kit = new MeshKit();
        kit.Quad(new(-halfX, 0, -halfZ), new(halfX, 0, -halfZ), new(halfX, 0, halfZ), new(-halfX, 0, halfZ), Vector3.Up);
        return kit.ToMesh();
    }

    private ArrayMesh WallMesh(float half, float ceiling, Rect2? hole)
    {
        var kit = new MeshKit();
        var holes = new List<Rect2>();
        if (hole.HasValue) holes.Add(hole.Value);
        kit.WallFace(-half, half, Rail, ceiling, 0, holes);
        // panelling, darker than the paper
        kit.Tint = new Color(0.80f, 0.80f, 0.80f);
        kit.WallFace(-half, half, 0, Rail, 0, new());
        int count = Math.Max(Mathf.RoundToInt(half * 2 / 0.62f), 1);
        float pitch = half * 2 / count;
        for (int i = 0; i < count; i++) kit.Frame(-half + pitch * i + 0.09f, 0.23f, -half + pitch * (i + 1) - 0.09f, Rail - 0.12f, 0, Furniture.Panel);
        kit.Moulding(new Vector3[] { new(-half, 0, 0), new(half, 0, 0) }, false, Vector3.Back, Furniture.Skirting);
        kit.Moulding(new Vector3[] { new(-half, Rail, 0), new(half, Rail, 0) }, false, Vector3.Back, Furniture.ChairRail);
        var mesh = kit.ToMesh(_wall);
        var trim = new MeshKit();
        trim.Use(Stuff.Paint, "d9cfbd");
        trim.Moulding(new Vector3[] { new(-half, ceiling, 0), new(half, ceiling, 0) }, false, Vector3.Back, Furniture.Crown);
        // the top of the wall, seen from above when the ceiling is gone
        trim.Use(Stuff.Paint, "4a4038");
        trim.Quad(new(-half - 0.12f, ceiling, -0.12f), new(half + 0.12f, ceiling, -0.12f), new(half + 0.12f, ceiling, 0), new(-half - 0.12f, ceiling, 0), Vector3.Up);
        return trim.ToMesh(_prop, mesh);
    }

    // the chimney: papered like the wall, with the opening for the fire
    private ArrayMesh BreastMesh(float ceiling)
    {
        const float half = Furniture.BreastHalf, z = Furniture.BreastDepth;
        var kit = new MeshKit();
        kit.WallFace(-half, half, 0, ceiling, z, new() { new Rect2(-Furniture.HearthHalf, 0, Furniture.HearthHalf * 2, Furniture.HearthTop) });
        foreach (int s in new[] { -1, 1 }) kit.Quad(new(s * half, 0, 0), new(s * half, 0, z), new(s * half, ceiling, z), new(s * half, ceiling, 0), new(s, 0, 0));
        var mesh = kit.ToMesh(_wall);
        var trim = new MeshKit();
        trim.Use(Stuff.Paint, "d9cfbd");
        var profile = Array.ConvertAll(Furniture.Crown, p => new Vector2(p.Y, -p.X));
        trim.Moulding(new Vector3[] { new(-half, ceiling, 0), new(-half, ceiling, z), new(half, ceiling, z), new(half, ceiling, 0) }, false, Vector3.Down, profile);
        return trim.ToMesh(_prop, mesh);
    }

    public override void Tick(float delta)
    {
        if (!_fire.Visible) return;
        _time += delta;
        // a fire flickers fast and a little, and flares slowly
        float flicker = 0.84f + 0.10f * Mathf.Sin(_time * 7.3f + 2 * Mathf.Sin(_time * 3.1f)) + 0.07f * Mathf.Sin(_time * 13.7f) + 0.09f * Mathf.Sin(_time * 1.7f + Mathf.Sin(_time * 0.6f) * 3);
        _fire.LightEnergy = 1.9f * flicker;
        _embers.LightEnergy = 0.7f * flicker;
        // its shadows sway with it; while it stays where it is, they are not drawn again for every frame
        if (Quality.SoftLamps || !_fire.Position.IsEqualApprox(_firePlace)) SwayFire(Quality.SoftLamps ? 1 : 0);
    }

    private void SwayFire(float amount) =>
        _fire.LookAtFromPosition(_firePlace + amount * new Vector3(0.018f * Mathf.Sin(_time * 5.1f), 0.015f * Mathf.Sin(_time * 6.7f), 0), _firePlace + new Vector3(0.55f, -0.02f, 1.6f), Vector3.Up);
}
