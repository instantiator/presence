namespace Presence.Posting.Lib.Tests;

/// <summary>
/// Makes waiting take no time, and records how long each wait would have been.
///
/// NB. Its clock runs backwards, as nothing should depend on the time of day.
/// </summary>
internal sealed class InstantTime : TimeProvider
{
    private TimeSpan elapsed;

    public List<TimeSpan> Waits { get; } = [];

    public void Pass(TimeSpan time) => elapsed += time;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => elapsed.Ticks;
    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch - elapsed;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Waits.Add(dueTime);
        Pass(dueTime);
        return System.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
