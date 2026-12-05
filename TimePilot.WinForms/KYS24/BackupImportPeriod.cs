namespace TimePilot.WinForms.KYS24;

internal sealed record BackupImportPeriod(DateTime StartDate, DateTime EndDate, DateTimeOffset Start, DateTimeOffset EndExclusive)
{
    internal static BackupImportPeriod FromLocalDates(DateTime start, DateTime end) => FromDates(start, end, TimeZoneInfo.Local);

    internal static BackupImportPeriod FromDates(DateTime start, DateTime end, TimeZoneInfo zone)
    {
        start = DateTime.SpecifyKind(start.Date, DateTimeKind.Unspecified);
        end = DateTime.SpecifyKind(end.Date, DateTimeKind.Unspecified);
        if (end < start) throw new ArgumentOutOfRangeException(nameof(end));
        return new(start, end, new(TimeZoneInfo.ConvertTimeToUtc(start, zone)),
            new(TimeZoneInfo.ConvertTimeToUtc(end.AddDays(1), zone)));
    }

    internal bool Includes(DateTimeOffset? start, DateTimeOffset? end) =>
        start >= Start && start < EndExclusive && end <= EndExclusive;

    internal bool IncludesEvent(DateTimeOffset? at) => at >= Start && at < EndExclusive;

    internal bool Intersects(DateTimeOffset? start, DateTimeOffset? end) =>
        start < EndExclusive && (end is null || end > Start || start == end && start >= Start);
}
