using System;

namespace ChristmasTree;

/// <summary>
/// Finds out in the first seconds of the program whether the computer is too slow for the picture quality. Told of every frame.
/// </summary>
public sealed class SpeedWatch(int least = SpeedWatch.Least)
{
    /// <summary>Fewer frames per second than this are slow.</summary>
    public const int Least = 20;
    /// <summary>What should be reached where the program chooses the quality.</summary>
    public const int LeastWanted = 25;
    // the very first frames are slow everywhere: shaders are being compiled
    private const double Settles = 3, Span = 2, Until = 27, Rests = 1;
    // more than this of a single frame does not count while waiting: one long frame does not make everything else ready
    private const double Most = 0.1;

    private double _settled, _rest, _watched, _span;
    private int _frames;
    private bool _wasSlow;

    /// <summary>Whether the start is over: nothing is said after it.</summary>
    public bool IsOver => _watched >= Until;

    /// <summary>
    /// Takes the time since the frame before. True when it was slow for two spans in a row: a single long frame spoils
    /// only one.
    /// </summary>
    public bool Frame(double seconds)
    {
        if (IsOver) return false;
        if (_settled < Settles) { _settled += Math.Min(seconds, Most); return false; }
        if (_rest > 0) { _rest -= Math.Min(seconds, Most); return false; }
        _watched += seconds;
        _frames++;
        if ((_span += seconds) < Span) return false;
        bool isSlow = _frames < least * _span, isSure = isSlow && _wasSlow;
        (_wasSlow, _frames, _span) = (isSlow, 0, 0);
        return isSure;
    }

    /// <summary>Forgets what was not measured to the end, because something else than drawing takes the time now.</summary>
    public void Pause() => (_wasSlow, _frames, _span) = (false, 0, 0);

    /// <summary>Something was built, which makes the next frame a long one: does not look for a moment.</summary>
    public void Rest() { Pause(); _rest = Rests; }
}
