namespace TimePilot.WinForms.KYS24;

internal enum ForegroundOverlapPolicy { SkipOverlaps, KeepSameAppEdges }
internal enum ForegroundImportDecision
{
    AddWhole, AddEdges, NoEligibleEdges, SameAppOverlapSkipped, DifferentAppOverlap,
    UnresolvedApp, UnresolvedCurrentApp, InvalidInterval, OverlappingBackupRows, UnclosedBackup, AmbiguousDuration,
    CurrentIdleOverlap, PeriodBoundary, AddObservation, CurrentObservationExists
}

// AppKey is an already resolved app identity, shared by both inputs; it is not a raw DB ID or path.
internal sealed record ForegroundImportRecord(long Id, string? AppKey, DateTimeOffset Start, DateTimeOffset End);
internal sealed record ForegroundImportSegment(DateTimeOffset Start, DateTimeOffset End);
internal sealed record ForegroundImportRow(long BackupId, ForegroundImportDecision Decision,
    IReadOnlyList<ForegroundImportSegment> Segments);

internal static class CurrentFirstForegroundImport
{
    public static IReadOnlyList<ForegroundImportRow> Analyze(IEnumerable<ForegroundImportRecord> current,
        IEnumerable<ForegroundImportRecord> backup, ForegroundOverlapPolicy policy = ForegroundOverlapPolicy.SkipOverlaps)
    {
        if (!Enum.IsDefined(policy)) throw new ArgumentOutOfRangeException(nameof(policy));
        var baseline = current.ToArray();
        if (baseline.Any(row => row.End < row.Start))
            throw new InvalidDataException("Current foreground data contains an invalid interval.");
        var index = new IntervalIndex(baseline.Where(row => row.Start < row.End));
        var candidates = backup.OrderBy(row => row.Start).ThenBy(row => row.Id).ToArray();
        if (candidates.Select(row => row.Id).Distinct().Count() != candidates.Length)
            throw new InvalidDataException("Backup foreground IDs are not unique.");
        var valid = candidates.Where(row => row.Start < row.End).ToArray();
        var conflicts = FindOverlappingIds(valid).ToHashSet();

        return Array.AsReadOnly(candidates.Select(Decide).ToArray());

        ForegroundImportRow Decide(ForegroundImportRecord row)
        {
            if (row.Start >= row.End) return Skip(ForegroundImportDecision.InvalidInterval);
            if (conflicts.Contains(row.Id)) return Skip(ForegroundImportDecision.OverlappingBackupRows);
            if (string.IsNullOrWhiteSpace(row.AppKey)) return Skip(ForegroundImportDecision.UnresolvedApp);
            DateTimeOffset? firstOverlap = null;
            var lastOverlap = DateTimeOffset.MinValue;
            var unknown = false;
            foreach (var item in index.Overlap(row))
            {
                if (string.IsNullOrWhiteSpace(item.AppKey)) unknown = true;
                else if (!string.Equals(row.AppKey, item.AppKey, StringComparison.Ordinal))
                    return Skip(ForegroundImportDecision.DifferentAppOverlap);
                firstOverlap ??= item.Start;
                if (item.End > lastOverlap) lastOverlap = item.End;
            }

            if (unknown) return Skip(ForegroundImportDecision.UnresolvedCurrentApp);
            if (firstOverlap is null)
                return new(row.Id, ForegroundImportDecision.AddWhole, Array.AsReadOnly(new[] { new ForegroundImportSegment(row.Start, row.End) }));
            // A gap inside the current overlap span is not an edge, even when both neighbors are the same app.
            if (row.Start >= firstOverlap && row.End <= lastOverlap)
                return Skip(ForegroundImportDecision.NoEligibleEdges);
            if (policy == ForegroundOverlapPolicy.SkipOverlaps)
                return Skip(ForegroundImportDecision.SameAppOverlapSkipped);
            var edges = new List<ForegroundImportSegment>(2);
            if (row.Start < firstOverlap) edges.Add(new(row.Start, firstOverlap.Value));
            if (row.End > lastOverlap) edges.Add(new(lastOverlap, row.End));
            return new(row.Id, ForegroundImportDecision.AddEdges, edges.AsReadOnly());

            ForegroundImportRow Skip(ForegroundImportDecision decision) => new(row.Id, decision, Array.Empty<ForegroundImportSegment>());
        }
    }

    internal static IEnumerable<long> FindOverlappingIds(IReadOnlyList<ForegroundImportRecord> sorted)
    {
        var maxEnd = DateTimeOffset.MinValue;
        for (var i = 0; i < sorted.Count; i++)
        {
            var row = sorted[i];
            if (maxEnd > row.Start || (i + 1 < sorted.Count && sorted[i + 1].Start < row.End))
                yield return row.Id;
            if (row.End > maxEnd) maxEnd = row.End;
        }
    }

    internal sealed class IntervalIndex
    {
        private readonly ForegroundImportRecord[] rows;
        private readonly DateTimeOffset[] maxEnds;

        internal IntervalIndex(IEnumerable<ForegroundImportRecord> records)
        {
            rows = records.OrderBy(row => row.Start).ToArray();
            maxEnds = new DateTimeOffset[rows.Length];
            var max = DateTimeOffset.MinValue;
            for (var i = 0; i < rows.Length; i++)
            {
                if (rows[i].End > max) max = rows[i].End;
                maxEnds[i] = max;
            }
        }

        internal IEnumerable<ForegroundImportRecord> Overlap(ForegroundImportRecord candidate)
        {
            // Look for the first prefix that can overlap, including long intervals that start much earlier.
            var left = 0;
            var right = rows.Length;
            while (left < right)
            {
                var mid = left + (right - left) / 2;
                if (maxEnds[mid] <= candidate.Start) left = mid + 1;
                else right = mid;
            }
            for (var i = left; i < rows.Length && rows[i].Start < candidate.End; i++)
                if (rows[i].End > candidate.Start) yield return rows[i];
        }
    }
}
