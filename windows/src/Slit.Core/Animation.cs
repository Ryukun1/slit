namespace Slit.Core;

/// <summary>How an animated value travels from its start to its end.</summary>
public interface IAnimationCurve
{
    /// <summary>Seconds after which the value has arrived.</summary>
    double Duration { get; }

    /// <summary>
    /// Share of the way travelled after <paramref name="elapsed"/> seconds: 0
    /// at the start, 1 once arrived. A spring may pass 1 on the way.
    /// </summary>
    double Progress(double elapsed);
}

/// <summary>
/// A spring described the way the Mac app describes its own: how long one
/// oscillation takes, and how quickly it dies down (1 is no bounce at all).
/// </summary>
public sealed record SpringCurve(double Response, double DampingFraction) : IAnimationCurve
{
    /// <summary>The spring counts as at rest once this little movement is left.</summary>
    private const double SettledShare = 0.001;

    private double AngularFrequency => 2 * Math.PI / Response;

    public double Duration => -Math.Log(SettledShare) / (Math.Min(DampingFraction, 1) * AngularFrequency);

    public double Progress(double elapsed)
    {
        if (elapsed <= 0) return 0;
        if (elapsed >= Duration) return 1;

        var frequency = AngularFrequency;
        if (DampingFraction >= 1)
        {
            return 1 - Math.Exp(-frequency * elapsed) * (1 + frequency * elapsed);
        }

        var decay = DampingFraction * frequency;
        var damped = frequency * Math.Sqrt(1 - DampingFraction * DampingFraction);
        return 1 - Math.Exp(-decay * elapsed)
            * (Math.Cos(damped * elapsed) + decay / damped * Math.Sin(damped * elapsed));
    }
}

/// <summary>Starts quickly and slows into its end.</summary>
public sealed record EaseOutCurve(double Duration) : IAnimationCurve
{
    public double Progress(double elapsed)
    {
        var share = Math.Clamp(elapsed / Duration, 0, 1);
        return 1 - Math.Pow(1 - share, 3);
    }
}

/// <summary>A number on its way from one value to another.</summary>
public sealed record AnimatedScalar(double From, double To, double StartTime, IAnimationCurve? Curve)
{
    public static AnimatedScalar At(double value) => new(value, value, 0, null);

    public double Value(double now) =>
        Curve is null ? To : From + (To - From) * Curve.Progress(now - StartTime);

    public bool IsSettled(double now) => Curve is null || now - StartTime >= Curve.Duration;

    /// <summary>Head for a new value from wherever this one is now.</summary>
    public AnimatedScalar Retarget(double to, double now, IAnimationCurve curve) =>
        new(Value(now), to, now, curve);
}

/// <summary>A rectangle on its way from one frame to another.</summary>
public sealed record AnimatedRect(RectD From, RectD To, double StartTime, IAnimationCurve? Curve)
{
    public static AnimatedRect At(RectD value) => new(value, value, 0, null);

    public RectD Value(double now) =>
        Curve is null ? To : RectD.Lerp(From, To, Curve.Progress(now - StartTime));

    public bool IsSettled(double now) => Curve is null || now - StartTime >= Curve.Duration;

    /// <summary>Head for a new frame from wherever this one is now.</summary>
    public AnimatedRect Retarget(RectD to, double now, IAnimationCurve curve) =>
        new(Value(now), to, now, curve);
}
