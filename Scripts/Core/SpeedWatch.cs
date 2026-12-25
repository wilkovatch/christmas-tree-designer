namespace ChristmasTree;

/// <summary>
/// Finds out in the first seconds of the program whether the computer is too slow for the picture quality. Told of every frame.
/// </summary>
public sealed class SpeedWatch
{
    /// <summary>Fewer frames per second than this are slow.</summary>
    public const int Least = 20;
    // the very first frames are slow everywhere: shaders are being compiled
    private const double Settles = 2, Span = 2, Until = 30;

    private double _watched, _span;
    private int _frames;
    private bool _wasSlow;

    /// <summary>Whether the start is over: nothing is said after it.</summary>
    public bool IsOver => _watched >= Until;

    /// <summary>
    /// Takes the time since the frame before. True when it was slow for two spans in a row: a single long frame, such as when
    /// a preset is loaded, spoils only one.
    /// </summary>
    public bool Frame(double seconds)
    {
        _watched += seconds;
        if (IsOver || _watched - seconds < Settles) return false;
        _frames++;
        if ((_span += seconds) < Span) return false;
        bool isSlow = _frames < Least * _span, isSure = isSlow && _wasSlow;
        (_wasSlow, _frames, _span) = (isSlow, 0, 0);
        return isSure;
    }

    /// <summary>Forgets what was not measured to the end, because something else than drawing takes the time now.</summary>
    public void Pause() => (_wasSlow, _frames, _span) = (false, 0, 0);
}
