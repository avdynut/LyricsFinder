using System;

namespace Lyrixound.Core.Lyrics;

public sealed class PlaybackPositionInterpolator
{
    public TimeSpan LastKnownPosition { get; private set; }

    public DateTimeOffset LastUpdateTime { get; private set; }

    public void Seed(TimeSpan position, DateTimeOffset lastUpdatedTime, DateTimeOffset now)
    {
        LastKnownPosition = position < TimeSpan.Zero ? TimeSpan.Zero : position;
        LastUpdateTime = IsUsableTimestamp(lastUpdatedTime, now) ? lastUpdatedTime : now;
    }

    public void Reanchor(DateTimeOffset now)
    {
        LastUpdateTime = now;
    }

    public TimeSpan Interpolate(DateTimeOffset now, TimeSpan? duration, bool playing)
    {
        var position = LastKnownPosition;
        if (playing && IsUsableTimestamp(LastUpdateTime, now))
        {
            var elapsed = now - LastUpdateTime;
            if (elapsed > TimeSpan.Zero)
            {
                if (IsStale(elapsed, duration))
                    return Clamp(position, duration);

                position += elapsed;
            }
        }

        return Clamp(position, duration);
    }

    public static bool IsUsableTimestamp(DateTimeOffset lastUpdatedTime, DateTimeOffset now)
    {
        if (lastUpdatedTime == default)
            return false;

        return lastUpdatedTime <= now.AddSeconds(2);
    }

    private bool IsStale(TimeSpan elapsed, TimeSpan? duration)
    {
        if (duration is not { } length || length <= TimeSpan.Zero)
            return false;

        var remaining = length - LastKnownPosition;
        if (remaining < TimeSpan.Zero)
            remaining = TimeSpan.Zero;

        return elapsed > remaining;
    }

    private static TimeSpan Clamp(TimeSpan position, TimeSpan? duration)
    {
        if (position < TimeSpan.Zero)
            position = TimeSpan.Zero;

        if (duration is { } length && length > TimeSpan.Zero && position > length)
            return length;

        return position;
    }
}
