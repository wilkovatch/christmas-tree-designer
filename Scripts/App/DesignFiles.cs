using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;

namespace ChristmasTree;

/// <summary>The files of the program in the user's folder: saved designs with their pictures, the last design, the settings.</summary>
public static class DesignFiles
{
    public static readonly Vector2I ThumbnailSize = new(240, 300);

    /// <summary>Where everything is kept (the tests use another one).</summary>
    public static string Root { get; set; } = ProjectSettings.GlobalizePath("user://");
    public static string Folder => Path.Combine(Root, "designs");
    private static string LastPath => Path.Combine(Root, "last.json");
    private static string SettingsPath => Path.Combine(Root, "settings.json");

    private static readonly string[] Reserved = ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];

    /// <summary>The file a design of this name is saved in.</summary>
    public static string PathOf(string name)
    {
        string safe = new string(name.Select(c => c < ' ' || "<>:\"/\\|?*".Contains(c) ? '_' : c).ToArray()).Trim().TrimEnd('.');
        if (safe == "" || Reserved.Contains(safe.Split('.')[0].ToUpperInvariant())) safe = "_" + safe;
        return Path.Combine(Folder, safe + ".json");
    }

    public static string PictureOf(string file) => Path.ChangeExtension(file, ".png");

    /// <summary>The saved designs, the newest first.</summary>
    public static List<string> List() => !Directory.Exists(Folder) ? new() : Directory.GetFiles(Folder, "*.json").OrderByDescending(File.GetLastWriteTimeUtc).ToList();

    /// <summary>Saves under the design's name. Throws IOException or UnauthorizedAccessException.</summary>
    public static string Save(TreeDesign design)
    {
        string path = PathOf(design.Name);
        Write(path, design.ToJson(true));
        return path;
    }

    public static void Delete(string file) { File.Delete(file); File.Delete(PictureOf(file)); }

    public static bool TryLoad(string file, out TreeDesign design, out string problem)
    {
        try { return TryParse(File.ReadAllText(file), out design, out problem); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { design = null; problem = e.Message; return false; }
    }

    /// <summary>Reads a design from any text. Text that is not a design is told apart from one that is damaged.</summary>
    public static bool TryParse(string text, out TreeDesign design, out string problem)
    {
        design = null; problem = "This is not a tree design";
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            using (var document = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
            {
                var root = document.RootElement;
                string[] parts = [nameof(TreeDesign.Tree), nameof(TreeDesign.Ornaments), nameof(TreeDesign.Lights), nameof(TreeDesign.Garlands), nameof(TreeDesign.Topper), nameof(TreeDesign.Base), nameof(TreeDesign.Scene)];
                if (root.ValueKind != JsonValueKind.Object || !parts.Any(part => root.TryGetProperty(part, out _))) return false;
            }
            problem = "This design has a part that cannot be read";
            design = TreeDesign.FromJson(text);
            return true;
        }
        catch (JsonException) { return false; }
    }

    public static void SaveLast(string json) => TryWrite(LastPath, json);
    public static TreeDesign LoadLast()
    {
        if (!File.Exists(LastPath)) return null;
        if (TryLoad(LastPath, out var design, out _)) return design;
        SetLastAside();
        return null;
    }

    /// <summary>Keeps a last design that cannot be used under another name, where the next one does not overwrite it.</summary>
    public static void SetLastAside()
    {
        try { File.Move(LastPath, Path.Combine(Root, "last.damaged.json"), true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Cannot move {LastPath}: {e.Message}"); }
    }

    public static void SaveSettings(Settings settings) => TryWrite(SettingsPath, JsonSerializer.Serialize(settings, Indented));
    public static Settings LoadSettings()
    {
        try { return File.Exists(SettingsPath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(SettingsPath), Indented) ?? new() : new(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return new(); }
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };

    private static void TryWrite(string path, string text)
    {
        try { Write(path, text); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { GD.PushWarning($"Cannot write {path}: {e.Message}"); }
    }

    // through a temporary file, so that a crash cannot leave half a design
    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path + ".new", text);
        File.Move(path + ".new", path, true);
    }
}

/// <summary>What the program remembers besides designs.</summary>
public sealed class Settings
{
    public Quality.Levels Quality { get; set; } = ChristmasTree.Quality.Levels.High;
    public bool PanelOpen { get; set; } = true;
    /// <summary>The hint about the mouse was shown once.</summary>
    public bool SeenHint { get; set; }
    /// <summary>The file the last design belongs to, null when it was never saved.</summary>
    public string LastFile { get; set; }
}
