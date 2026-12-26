using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;
using static ChristmasTree.Texts;

namespace ChristmasTree;

/// <summary>What the dialogs look like: a pane of glass with a title, a close button and a body.</summary>
public static class Dialogs
{
    public static Glass Make(string title, Control body, Action close, string subtitle = null, Control extra = null)
    {
        var pane = new Glass(22, 18, 0.9f);
        var rows = new VBoxContainer().Gap(16);
        pane.AddChild(rows);
        var top = new HBoxContainer().Gap(14);
        var titles = new VBoxContainer().Gap(0).Fill();
        titles.AddChild(Skin.Label(title, 24, Skin.GoldBright, Skin.Serif));
        if (subtitle != null) titles.AddChild(Skin.Label(subtitle, 13, Skin.Muted));
        top.AddChild(titles);
        if (extra != null) { extra.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin; top.AddChild(extra); }
        var button = Skin.IconButton("close", Tip(T("Close"), "Esc"));
        button.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
        button.Pressed += close;
        top.AddChild(button);
        rows.AddChild(top);
        rows.AddChild(body);
        return pane;
    }

    /// <summary>A grid of cards that scrolls when it is higher than the window allows.</summary>
    public static Control Grid(IReadOnlyList<Control> cards, int columns, float room)
    {
        var grid = new GridContainer { Columns = columns };
        grid.AddThemeConstantOverride("h_separation", 10); grid.AddThemeConstantOverride("v_separation", 10);
        foreach (var card in cards) grid.AddChild(card);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(grid);
        int rows = (cards.Count + columns - 1) / columns;
        float height = Enumerable.Range(0, rows).Sum(row => cards.Skip(row * columns).Take(columns).Max(card => card.CustomMinimumSize.Y) + 10) - 10;
        scroll.CustomMinimumSize = new(Math.Min(columns, Math.Max(cards.Count, 3)) * (PictureCard.Width + 10) + (height > room ? 4 : -10), Math.Min(height, room));
        return scroll;
    }

    /// <summary>All that the mouse and the keys do, in one row of columns or in two when the room is narrow.</summary>
    public static Control Help(float room)
    {
        Control[] columns =
        [
            Column(T("Mouse"), (T("Drag"), T("Turn around the tree")), (T("Wheel"), T("Closer or farther")), (T("Right drag"), T("Look higher or lower")), (T("Double-click a name"), T("Reset that option")), (T("Click a number"), T("Type a value"))),
            Column(T("Hanging by hand"), (T("Click"), T("Hang an ornament")), (T("Drag an ornament"), T("Move it")), (T("Right-click"), T("Take it off")), (Keys("Esc"), T("Done"))),
            Column(T("Design"), ("R", T("Surprise me")), (Keys("Ctrl+Z"), T("Undo")), (Keys("Ctrl+Y"), T("Redo")), (Keys("Ctrl+S"), T("Save")), (Keys("Ctrl+O"), T("Open")), (Keys("Ctrl+E"), T("Export a 3D model")), (Keys("Ctrl+C"), T("Copy the design as text")), (Keys("Ctrl+V"), T("Paste a design"))),
            Column(T("View"), (Keys("Tab"), T("Open or close the panel")), ("H", T("Only the tree")), ("L", T("Lights out")), (Keys("Space"), T("Turn around the tree automatically")), (Keys("Home"), T("Back to the front")), ("P", T("Prepare a picture")), (Keys("Shift+P"), T("Save a picture")), ("F11", T("Full screen")), ("F1", T("This help"))),
        ];
        var grid = new GridContainer { Columns = 4 };
        // before it is in the window it does not have the fonts to measure with
        grid.Ready += () => grid.Columns = columns.Sum(c => c.GetCombinedMinimumSize().X) + 3 * 24 > room ? 2 : 4;
        grid.AddThemeConstantOverride("h_separation", 24); grid.AddThemeConstantOverride("v_separation", 20);
        foreach (var column in columns) { column.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin; grid.AddChild(column); }
        return grid;

        static Control Column(string title, params (string Keys, string What)[] lines)
        {
            var column = new VBoxContainer().Gap(8);
            column.AddChild(Skin.Label(title, 14, Skin.Gold, Skin.Bold));
            var grid = new GridContainer { Columns = 2 };
            grid.AddThemeConstantOverride("h_separation", 14); grid.AddThemeConstantOverride("v_separation", 8);
            foreach (var (keys, what) in lines)
            {
                var caps = new HBoxContainer().Gap(4);
                foreach (var key in keys.Split('+'))
                {
                    var cap = new PanelContainer();
                    cap.AddThemeStyleboxOverride("panel", Skin.Box(new(1, 0.95f, 0.85f, 0.09f), 6, 8, 2, new(1, 0.95f, 0.85f, 0.16f)));
                    cap.AddChild(Skin.Label(key, 13));
                    caps.AddChild(cap);
                }
                grid.AddChild(caps);
                grid.AddChild(Skin.Label(what, 14, Skin.Muted));
            }
            column.AddChild(grid);
            return column;
        }
    }

    /// <summary>The picture of a preset, read from its file, or null when it was never rendered.</summary>
    public static Texture2D PictureOf(Preset preset)
    {
        string path = $"res://Previews/{preset.Id}.png", file = ProjectSettings.GlobalizePath(path);
        if (File.Exists(file)) return ReadPicture(file);
        return ResourceLoader.Exists(path) ? GD.Load<Texture2D>(path) : null;
    }

    public static Texture2D ReadPicture(string file)
    {
        try
        {
            var image = new Image();
            if (!File.Exists(file) || image.LoadPngFromBuffer(File.ReadAllBytes(file)) != Error.Ok) return null;
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}

/// <summary>A design to choose: its picture, or a drawing of its tree and colours while there is none.</summary>
public partial class PictureCard : Button
{
    public const float Width = 142, Height = 236;
    private const float PictureHeight = 164;
    private const int MostLines = 3;

    public PictureCard(string name, string about, Texture2D picture, TreeDesign design)
    {
        // long names and descriptions make it higher
        name = Skin.InLines(name, Width - 14, 14, Skin.Bold);
        int nameLines = Skin.LinesOf(name), aboutLines = Math.Clamp(LinesIn(about, Width - 12), 2, MostLines);
        ThemeTypeVariation = Skin.Card; FocusMode = FocusModeEnum.None; CustomMinimumSize = new(Width, Height + (nameLines - 1) * 18 + (aboutLines - 2) * 16);
        var rows = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore }.Gap(0);
        rows.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect, LayoutPresetMode.KeepSize, 6);
        AddChild(rows);
        rows.AddChild(new Picture { Texture = picture, Design = design, CustomMinimumSize = new(0, PictureHeight), MouseFilter = MouseFilterEnum.Ignore });
        var title = Skin.Label(name, 14, null, Skin.Bold); var detail = Skin.Label(about, 12, Skin.Muted);
        title.CustomMinimumSize = new(0, 24 + (nameLines - 1) * 18); title.AddThemeConstantOverride("line_spacing", -2);
        detail.AutowrapMode = TextServer.AutowrapMode.WordSmart; detail.MaxLinesVisible = MostLines; detail.VerticalAlignment = VerticalAlignment.Top; detail.SizeFlagsVertical = SizeFlags.ExpandFill;
        detail.AddThemeConstantOverride("line_spacing", -2);
        title.ClipText = true;
        foreach (var label in new[] { title, detail }) { label.HorizontalAlignment = HorizontalAlignment.Center; label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; }
        rows.AddChild(title); rows.AddChild(detail);
    }

    private static int LinesIn(string text, float width)
    {
        using var paragraph = new TextParagraph { Width = width, BreakFlags = TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive };
        paragraph.AddString(text, Skin.Regular, 12);
        return paragraph.GetLineCount();
    }

    private sealed partial class Picture : Control
    {
        public Texture2D Texture;
        public TreeDesign Design;

        public override void _Draw()
        {
            var rect = new Rect2(Vector2.Zero, Size);
            if (Texture != null)
            {
                // fills the frame and cuts what does not fit
                var size = Texture.GetSize(); float scale = Math.Max(Size.X / size.X, Size.Y / size.Y); var part = Size / scale;
                var points = Rounded(rect, 8);
                DrawPolygon(points, new[] { Colors.White }, points.Select(p => ((size - part) / 2 + p / scale) / size).ToArray(), Texture);
                return;
            }
            var wall = Design.Scene.Setting == SettingType.Forest ? new Color("1b2a44") : Design.Scene.BackdropColor.Darkened(0.35f);
            var frame = Rounded(rect, 8);
            DrawPolygon(frame, frame.Select(p => wall.Darkened(0.55f * p.Y / Size.Y)).ToArray());
            var tint = Design.Tree.Color.Lerp(Design.Tree.TipColor, 0.4f).Lerp(Design.Tree.SnowColor, Design.Tree.Snow * 0.6f);
            float side = Math.Min(Size.X * 0.9f, Size.Y * 0.62f);
            DrawTextureRect(Icons.Get("TreeStyle." + Design.Tree.Style), new Rect2((Size.X - side) / 2, Size.Y * 0.08f, side, side), false, tint.Lightened(0.15f));
            var colors = DesignRules.ColorsOf(Design).Select(c => c.ToHtml(false)).Distinct().Take(6).Select(c => new Color(c)).ToList();
            for (int i = 0; i < colors.Count; i++) ChipGrid.Paint(this, new(Size.X / 2 + (i - (colors.Count - 1) / 2f) * 17, Size.Y - 22), 7, colors[i]);
        }

        private static Vector2[] Rounded(Rect2 rect, float radius)
        {
            var points = new List<Vector2>();
            Vector2[] corners = [rect.Position + Vector2.One * radius, new(rect.End.X - radius, rect.Position.Y + radius), rect.End - Vector2.One * radius, new(rect.Position.X + radius, rect.End.Y - radius)];
            for (int c = 0; c < 4; c++) for (int i = 0; i <= 5; i++) points.Add(corners[c] + Vector2.FromAngle(Mathf.Pi + (c + i / 5f) * Mathf.Pi / 2) * radius);
            return points.ToArray();
        }
    }
}
