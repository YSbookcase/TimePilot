namespace TimePilot.WinForms.KYS24;

internal static class AutomaticBackupSchedule
{
    internal const int MinutesPerDay = 24 * 60;

    internal static int? NormalizeLocalMinute(int? minute) =>
        minute is >= 0 and < MinutesPerDay ? minute : null;

    internal static (bool ShouldCheck, DateTimeOffset NextCheckAt) Plan(
        DateTimeOffset now, int? localMinute, TimeZoneInfo zone,
        TimeSpan checkInterval, DateTimeOffset? lastFailureAt)
    {
        if (NormalizeLocalMinute(localMinute) is not { } minute)
            return (true, now + checkInterval);

        var today = TimeZoneInfo.ConvertTime(now, zone).Date;
        var slot = ResolveLocalSlot(today.AddMinutes(minute), zone);
        if (now < slot)
            return (false, slot);

        var nextSlot = ResolveLocalSlot(today.AddDays(1).AddMinutes(minute), zone);
        if (lastFailureAt is { } failedAt && failedAt <= now
            && TimeZoneInfo.ConvertTime(failedAt, zone).Date == today
            && failedAt + checkInterval > now)
        {
            return (false, Earlier(failedAt + checkInterval, nextSlot));
        }

        return (true, Earlier(now + checkInterval, nextSlot));
    }

    private static DateTimeOffset ResolveLocalSlot(DateTime local, TimeZoneInfo zone)
    {
        // Use the first valid minute in a spring gap and the first occurrence in a fall overlap.
        while (zone.IsInvalidTime(local))
            local = local.AddMinutes(1);

        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset);
    }

    private static DateTimeOffset Earlier(DateTimeOffset first, DateTimeOffset second) =>
        first < second ? first : second;
}
