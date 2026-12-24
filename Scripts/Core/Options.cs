using System;

namespace ChristmasTree;

/// <summary>
/// Describes a property of the design to the options panel, which is built from these by reflection: a new option is a
/// property with this attribute, nothing else. The control depends on the property's type: float and int make a slider
/// (Min, Max, Step), bool a switch, an enum a list, Color a colour button, List&lt;Color&gt; an editable palette.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class OptionAttribute : Attribute
{
    public string Label { get; }
    public double Min { get; }
    public double Max { get; }
    public double Step { get; }
    /// <summary>Shown after the value, e.g. "m", "cm", "°". "%" shows a 0..1 value times 100.</summary>
    public string Unit { get; init; } = "";
    /// <summary>One short sentence for the tooltip.</summary>
    public string Tip { get; init; } = "";
    /// <summary>A heading put above this option (starts a group).</summary>
    public string Group { get; init; }
    /// <summary>An int shown as a number field with a dice button instead of a slider.</summary>
    public bool IsSeed { get; init; }

    public OptionAttribute(string label) { Label = label; }
    public OptionAttribute(string label, double min, double max, double step) { Label = label; Min = min; Max = max; Step = step; }
}

/// <summary>The option only shows while another property of the same object has one of these values.</summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
public sealed class ShowIfAttribute : Attribute
{
    public string Property { get; }
    public object[] Values { get; }
    /// <summary>Shows it while the property has none of the values instead.</summary>
    public bool Not { get; init; }
    public ShowIfAttribute(string property, params object[] values) { Property = property; Values = values; }
}
