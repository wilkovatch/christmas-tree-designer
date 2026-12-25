namespace ChristmasTree;

/// <summary>Light: for games and web pages. Full: every needle.</summary>
public enum ModelDetail { Light, Medium, Full }

/// <summary>What the file of a 3D model contains.</summary>
public sealed class ModelOptions
{
    [Option("Detail", Tip = "How many needles, and how round everything is. Less detail makes a smaller file")] public ModelDetail Detail { get; set; } = ModelDetail.Medium;
    [Option("Stand and gifts", Tip = "What the tree stands in and what lies under it")] public bool Base { get; set; } = true;
}
