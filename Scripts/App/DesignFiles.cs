using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Godot;
using static ChristmasTree.Texts;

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

    /// <summary>A path for something made out of a design that is still free. The folder is there afterwards.</summary>
    public static string NewFile(string folder, string name, string extension)
    {
        Directory.CreateDirectory(folder);
        string start = Path.GetFileNameWithoutExtension(PathOf(name)) + DateTime.Now.ToString(" yyyy-MM-dd HH.mm.ss"), path = Path.Combine(folder, start + extension);
        for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, $"{start} ({i}){extension}");
        return path;
    }

    /// <summary>Saves a design beside the others, never in the place of one, and returns its file.</summary>
    public static string SaveCopy(string json)
    {
        string path = NewFile(Folder, TreeDesign.FromJson(json).Name, ".json");
        File.WriteAllText(path, json);
        return path;
    }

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
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { design = null; problem = Reason(e); return false; }
    }

    /// <summary>Why a file could not be used, in the user's language. The system's own message, often in another one, goes to the log.</summary>
    public static string Reason(Exception e)
    {
        GD.Print(e.Message);
        return e switch
        {
            UnauthorizedAccessException => T("There is no permission for this file."),
            FileNotFoundException or DirectoryNotFoundException => T("The file is not there."),
            _ => T("The file cannot be read or written."),
        };
    }

    /// <summary>Reads a design from any text. Text that is not a design is told apart from one that is damaged.</summary>
    public static bool TryParse(string text, out TreeDesign design, out string problem)
    {
        design = null; problem = T("This is not a tree design.");
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            using (var document = JsonDocument.Parse(text, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip }))
            {
                var root = document.RootElement;
                string[] parts = [nameof(TreeDesign.Tree), nameof(TreeDesign.Ornaments), nameof(TreeDesign.Lights), nameof(TreeDesign.Garlands), nameof(TreeDesign.Topper), nameof(TreeDesign.Base), nameof(TreeDesign.Scene)];
                if (root.ValueKind != JsonValueKind.Object || !parts.Any(part => root.TryGetProperty(part, out _))) return false;
            }
            problem = T("This design has a part that cannot be read.");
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
    /// <summary>The picture quality the user has picked, null for the best one that is fast enough (see <see cref="AutoQuality"/>).</summary>
    public Quality.Levels? PickedQuality { get; set; }
    /// <summary>The graphics processor that was too slow for the quality chosen for it, and the one that was taken then.</summary>
    public string SlowGraphics { get; set; }
    public Quality.Levels SlowQuality { get; set; }
    /// <summary>The pixels of the window then: a smaller screen may be fast enough.</summary>
    public long SlowPixels { get; set; }
    /// <summary>Only read, from files of older versions. High was there without anybody having picked it.</summary>
    public Quality.Levels Quality { set { if (value != ChristmasTree.Quality.Levels.High) PickedQuality ??= value; } }
    public bool PanelOpen { get; set; } = true;
    /// <summary>The code of the language the user has picked, null to follow the computer's.</summary>
    public string Language { get; set; }
    /// <summary>The hint at the tutorial was used or closed.</summary>
    public bool SeenTour { get; set; }
    /// <summary>The file the last design belongs to, null when it was never saved.</summary>
    public string LastFile { get; set; }
}
