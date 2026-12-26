using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Godot;

namespace ChristmasTree;

/// <summary>The user arguments (after "--"), as --name or --name=value. Those of <see cref="Main"/> are listed there.</summary>
public sealed class CommandLine
{
    public const string Names = "design preset random folder quality size window screenshot camera time no-ui ui tab layer scroll panel hang dialog tour step show photo with model previews speed language texts test";

    private readonly Dictionary<string, string> _values = new();

    /// <summary>An argument there is not, or null. A misspelled automated run must not start the normal program on the user's screen.</summary>
    public string Unknown => _values.Keys.Except(Names.Split(' ')).FirstOrDefault();

    public CommandLine(IEnumerable<string> arguments)
    {
        foreach (var argument in arguments)
        {
            var parts = argument.TrimStart('-').Split('=', 2);
            _values[parts[0]] = parts.Length > 1 ? parts[1] : "";
        }
    }

    public bool Has(string name) => _values.ContainsKey(name);
    public string Get(string name) => _values.GetValueOrDefault(name);
    public double Number(string name, double fallback) => Has(name) ? double.Parse(Get(name), CultureInfo.InvariantCulture) : fallback;

    /// <summary>A run that does something and quits by itself: it leaves the user's files and screen alone.</summary>
    public bool IsAutomated => Has("screenshot") || Has("photo") || Has("model") || Has("previews") || Has("speed") || Has("texts") || Has("test");

    /// <summary>The design asked for by --design, --preset or --random, or null.</summary>
    public TreeDesign Design()
    {
        if (Has("design")) return TreeDesign.FromJson(File.ReadAllText(Get("design")));
        if (Has("random")) return RandomDesign.Make((int)Number("random", 1));
        if (!Has("preset")) return null;
        return Presets.Find(Get("preset"))?.Design() ?? throw new ArgumentException($"No preset \"{Get("preset")}\". There are: {string.Join(", ", Presets.All.Select(p => p.Name))}");
    }

    /// <summary>Applies --with=Look=Sepia,Transparent=true to the options of a picture or a 3D model.</summary>
    public void SetOptions(object options)
    {
        foreach (var part in (Get("with") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var (name, value) = part.Split('=') is [var n, var v] ? (n, v) : (part, "true");
            var property = options.GetType().GetProperty(name) is { CanWrite: true } found ? found : throw new ArgumentException($"There is no option \"{name}\"");
            property.SetValue(options, property.PropertyType.IsEnum ? Enum.Parse(property.PropertyType, value) : Convert.ChangeType(value, property.PropertyType, CultureInfo.InvariantCulture));
        }
    }

    public void SetView(OrbitCamera camera)
    {
        if (!Has("camera")) return;
        var v = Array.ConvertAll(Get("camera").Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
        camera.Yaw = v[0];
        if (v.Length > 1) camera.Pitch = v[1];
        if (v.Length > 2) camera.Zoom = v[2];
        if (v.Length > 3) camera.Target = v[3];
    }
}
