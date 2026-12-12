using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class AutomaticBackupScheduleTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);
    private static readonly TimeZoneInfo Seoul = TimeZoneInfo.FindSystemTimeZoneById("Korea Standard Time");

    [Fact]
    public void UnscheduledModeKeepsTheExistingCheckInterval()
    {
        var now = At(12, 0);
        Assert.Equal((true, now.AddHours(1)), AutomaticBackupSchedule.Plan(now, null, Seoul, Interval, now));
    }

    [Theory]
    [InlineData(8, 59, false, 9, 0)]
    [InlineData(9, 0, true, 10, 0)]
    [InlineData(12, 15, true, 13, 15)]
    public void BeforeSlotWaitsAndStartupOrResumeAfterSlotChecksImmediately(
        int hour, int minute, bool expectedCheck, int nextHour, int nextMinute)
    {
        Assert.Equal((expectedCheck, At(nextHour, nextMinute)), Plan(At(hour, minute)));
    }

    [Fact]
    public void RestartAfterFailureHonorsTheRemainingRetryDelay()
    {
        var failedAt = At(9, 8);
        Assert.Equal((false, At(10, 8)), Plan(At(9, 50), failedAt));
        Assert.Equal((true, At(11, 8)), Plan(At(10, 8), failedAt));
    }

    [Fact]
    public void APreviousDaysMissedSlotOrFailureDoesNotRunBeforeTodaysSlot()
    {
        Assert.Equal((false, At(9, 0)), Plan(At(8, 0), At(23, 50).AddDays(-1)));
    }

    [Fact]
    public void ClockRollbackDoesNotExtendTheFailureDelayFromAFutureTimestamp()
    {
        Assert.True(Plan(At(9, 10), At(10, 10)).ShouldCheck);
    }

    [Fact]
    public void NextCheckDoesNotOvershootTheNextDaysSlot()
    {
        var now = At(23, 50);
        Assert.Equal((true, At(0, 10).AddDays(1)),
            AutomaticBackupSchedule.Plan(now, 10, Seoul, Interval, null));
    }

    [Fact]
    public void ChangingTheZoneRecomputesTheSameWallClockSchedule()
    {
        var now = At(9, 30);
        Assert.True(Plan(now).ShouldCheck);
        Assert.Equal((false, new DateTimeOffset(2026, 12, 13, 9, 0, 0, TimeSpan.Zero)),
            AutomaticBackupSchedule.Plan(now, 9 * 60, TimeZoneInfo.Utc, Interval, null));
    }

    [Fact]
    public void SpringGapUsesTheFirstValidMinute()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var before = new DateTimeOffset(2026, 3, 8, 6, 59, 0, TimeSpan.Zero);
        var slot = before.AddMinutes(1);
        Assert.Equal((false, slot), AutomaticBackupSchedule.Plan(before, 150, zone, Interval, null));
        Assert.True(AutomaticBackupSchedule.Plan(slot, 150, zone, Interval, null).ShouldCheck);
    }

    [Fact]
    public void FallOverlapUsesTheFirstOccurrenceOfTheMinute()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time");
        var before = new DateTimeOffset(2026, 11, 1, 5, 29, 0, TimeSpan.Zero);
        Assert.Equal((false, before.AddMinutes(1)),
            AutomaticBackupSchedule.Plan(before, 90, zone, Interval, null));
        Assert.True(AutomaticBackupSchedule.Plan(before.AddMinutes(1), 90, zone, Interval, null).ShouldCheck);
    }

    private static (bool ShouldCheck, DateTimeOffset NextCheckAt) Plan(DateTimeOffset now, DateTimeOffset? failure = null) =>
        AutomaticBackupSchedule.Plan(now, 9 * 60, Seoul, Interval, failure);

    private static DateTimeOffset At(int hour, int minute) =>
        new(2026, 12, 13, hour, minute, 0, TimeSpan.FromHours(9));
}
