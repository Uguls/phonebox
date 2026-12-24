namespace PhoneBox.Agent;

/// <summary>This computer's time zone as it is now: .NET keeps the one from the start until it is told to look again.</summary>
internal static class LocalZone
{
    private const long LookAgainMs = 60_000;
    private const int LookAroundDays = 366;

    /// <summary>Minutes ahead of UTC now, the next change, and the computer's offset changes within a year either side.</summary>
    internal sealed record Offset(int Minutes, Change? Next, IReadOnlyList<OffsetChange> Changes);
    /// <summary>From <paramref name="At"/> (unix ms) on, the clock is <paramref name="Min"/> minutes ahead of UTC.</summary>
    internal sealed record Change(long At, int Min);
    internal sealed record OffsetChange(long At, int Before, int Min);

    private static (long Looked, DateTimeOffset Clock, Offset Value)? _last;
    private static readonly Lock Gate = new();

    internal static Offset Now(DateTimeOffset now)
    {
        lock (Gate)
        {
            var tick = Environment.TickCount64;
            if (_last is { } last && tick - last.Looked < LookAgainMs && now >= last.Clock
                && now - last.Clock < TimeSpan.FromMilliseconds(LookAgainMs)
                && (last.Value.Next is null || now.ToUnixTimeMilliseconds() < last.Value.Next.At)) return last.Value;
            TimeZoneInfo.ClearCachedData();
            var value = At(TimeZoneInfo.Local, now);
            _last = (tick, now, value);
            return value;
        }
    }

    // asked of the zone day by day, not read from its rules: those look different on each system
    internal static Offset At(TimeZoneInfo zone, DateTimeOffset now)
    {
        const long day = 86_400;
        int Min(long seconds) => (int)Math.Round(zone.GetUtcOffset(DateTimeOffset.FromUnixTimeSeconds(seconds)).TotalMinutes);
        var center = now.ToUnixTimeSeconds();
        var start = center - LookAroundDays * day;
        var end = center + LookAroundDays * day;
        var offset = Min(start);
        var changes = new List<OffsetChange>();
        Change? next = null;
        for (var sample = start + day; sample <= end; sample += day)
        {
            var then = Min(sample);
            if (then == offset) continue;
            var before = sample - day;
            var after = sample;
            while (after - before > 1)
            {
                var middle = before + (after - before) / 2;
                if (Min(middle) == offset) before = middle; else after = middle;
            }
            var at = after * 1000;
            changes.Add(new(at, offset, then));
            if (after > center && next is null) next = new(at, then);
            offset = then;
        }
        return new(Min(center), next, changes);
    }
}
