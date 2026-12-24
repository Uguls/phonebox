using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

public class LocalZoneTests
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromMinutes(-210), "test", "test", "test summer",
        [TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(DateTime.MinValue.Date, DateTime.MaxValue.Date, TimeSpan.FromHours(1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 4, 1),
            TimeZoneInfo.TransitionTime.CreateFixedDateRule(new DateTime(1, 1, 1, 2, 0, 0), 10, 1))]);

    private static DateTimeOffset At(string at) => DateTimeOffset.Parse(at, System.Globalization.CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("2026-01-15T12:00:00Z", -210, "2026-04-01T05:30:00Z", -150)] // half hours count; 02:00 at -3:30
    [InlineData("2026-07-15T12:00:00Z", -150, "2026-10-01T04:30:00Z", -210)] // and so does summer time; 02:00 at -2:30
    [InlineData("2026-04-01T05:29:59Z", -210, "2026-04-01T05:30:00Z", -150)]
    [InlineData("2026-04-01T05:30:00Z", -150, "2026-10-01T04:30:00Z", -210)]
    public void TheOffsetNowAndTheNextChange(string now, int minutes, string next, int then)
    {
        var offset = LocalZone.At(Zone, At(now));
        Assert.Equal(minutes, offset.Minutes);
        Assert.Equal(new LocalZone.Change(At(next).ToUnixTimeMilliseconds(), then), offset.Next);
    }

    [Fact]
    public void TheTimelineIncludesTransitionsBeforeConnectionAndBeyondTheNextOne()
    {
        var offset = LocalZone.At(Zone, At("2026-04-01T05:30:00Z"));
        Assert.Collection(offset.Changes,
            change => Assert.Equal(new(At("2025-04-01T05:30:00Z").ToUnixTimeMilliseconds(), -210, -150), change),
            change => Assert.Equal(new(At("2025-10-01T04:30:00Z").ToUnixTimeMilliseconds(), -150, -210), change),
            change => Assert.Equal(new(At("2026-04-01T05:30:00Z").ToUnixTimeMilliseconds(), -210, -150), change),
            change => Assert.Equal(new(At("2026-10-01T04:30:00Z").ToUnixTimeMilliseconds(), -150, -210), change),
            change => Assert.Equal(new(At("2027-04-01T05:30:00Z").ToUnixTimeMilliseconds(), -210, -150), change));
    }

    [Fact]
    public void AZoneThatNeverChangesHasNoNextOne()
    {
        var offset = LocalZone.At(TimeZoneInfo.Utc, At("2026-01-15T12:00:00Z"));
        Assert.Equal(0, offset.Minutes);
        Assert.Null(offset.Next);
        Assert.Empty(offset.Changes);
    }

    [Fact]
    public void ThisComputersOffsetIsAPlausibleOne() => Assert.InRange(LocalZone.Now(DateTimeOffset.UtcNow).Minutes, -14 * 60, 14 * 60);
}
