using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class CurrentFirstForegroundImportTests
{
    private static readonly DateTimeOffset Day = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static ForegroundImportRecord Row(long id, string? key, int start, int end) => new(id, key, Day.AddMinutes(start), Day.AddMinutes(end));
    private static ForegroundImportSegment Segment(int start, int end) => new(Day.AddMinutes(start), Day.AddMinutes(end));

    [Fact]
    public void DisjointOrTouchingIntervalsCanBeAddedWhole()
    {
        var plan = CurrentFirstForegroundImport.Analyze([Row(1, "browser", 20, 40)],
            [Row(13, "editor", 40, 50), Row(12, "editor", 0, 20)]);
        Assert.All(plan, row => Assert.Equal(ForegroundImportDecision.AddWhole, row.Decision));
        Assert.Equal(Segment(0, 20), Assert.Single(plan[0].Segments));
        Assert.Equal(Segment(40, 50), Assert.Single(plan[1].Segments));
    }

    [Fact]
    public void SameAppEdgesRequireOptInAndNeverFillInteriorGaps()
    {
        var current = new[] { Row(1, "editor", 40, 50), Row(2, "editor", 15, 25) };
        var backup = new[] { Row(12, "editor", 0, 60) };
        var skipped = Assert.Single(CurrentFirstForegroundImport.Analyze(current, backup));
        Assert.Equal(ForegroundImportDecision.SameAppOverlapSkipped, skipped.Decision);
        Assert.Empty(skipped.Segments);
        var edges = Assert.Single(CurrentFirstForegroundImport.Analyze(current, backup, ForegroundOverlapPolicy.KeepSameAppEdges));
        Assert.Equal(ForegroundImportDecision.AddEdges, edges.Decision);
        Assert.Equal(new[] { Segment(0, 15), Segment(50, 60) }, edges.Segments);
    }

    [Fact]
    public void AContainedDifferentAppBlocksBothOtherwiseAvailableEdges()
    {
        var current = new[] { Row(1, "editor", 10, 25), Row(2, "browser", 35, 50), Row(3, "editor", 53, 58) };
        var row = Assert.Single(CurrentFirstForegroundImport.Analyze(current, [Row(12, "editor", 0, 60)], ForegroundOverlapPolicy.KeepSameAppEdges));
        Assert.Equal(ForegroundImportDecision.DifferentAppOverlap, row.Decision);
        Assert.Empty(row.Segments);
    }

    [Fact]
    public void EarlierLongIntervalStillBlocksEvenWhenLaterIntervalsEndBeforeTheCandidate()
    {
        var current = new[] { Row(1, "browser", -60, 50), Row(2, "editor", -20, -10) };
        var row = Assert.Single(CurrentFirstForegroundImport.Analyze(current, [Row(12, "editor", 0, 60)], ForegroundOverlapPolicy.KeepSameAppEdges));
        Assert.Equal(ForegroundImportDecision.DifferentAppOverlap, row.Decision);
    }

    [Theory]
    [InlineData(0, 30, 0, 10)]
    [InlineData(20, 50, 40, 50)]
    public void OnlyTheUnoccupiedBoundaryEdgeIsAdded(int start, int end, int keptStart, int keptEnd)
    {
        var row = Assert.Single(CurrentFirstForegroundImport.Analyze([Row(1, "editor", 10, 40)],
            [Row(12, "editor", start, end)], ForegroundOverlapPolicy.KeepSameAppEdges));
        Assert.Equal(Segment(keptStart, keptEnd), Assert.Single(row.Segments));
    }

    [Fact]
    public void ReanalysisAfterAnEdgeImportDoesNotProposeTheSameSegmentsAgain()
    {
        var current = new[] { Row(1, "editor", 15, 25), Row(2, "editor", 40, 50) };
        var backup = new[] { Row(12, "editor", 0, 60) };
        var first = Assert.Single(CurrentFirstForegroundImport.Analyze(current, backup, ForegroundOverlapPolicy.KeepSameAppEdges));
        var after = current.Concat(first.Segments.Select((s, i) => new ForegroundImportRecord(i + 10, "editor", s.Start, s.End)));
        var second = Assert.Single(CurrentFirstForegroundImport.Analyze(after, backup, ForegroundOverlapPolicy.KeepSameAppEdges));
        Assert.Equal(ForegroundImportDecision.NoEligibleEdges, second.Decision);
        Assert.Empty(second.Segments);
    }

    [Fact]
    public void UnknownAppIdentityDoesNotBecomeAnInferredMatch()
    {
        var current = new[] { Row(1, null, 15, 25) };
        var plan = CurrentFirstForegroundImport.Analyze(current, [Row(12, "editor", 0, 40), Row(13, null, 40, 50)], ForegroundOverlapPolicy.KeepSameAppEdges);
        Assert.Equal(ForegroundImportDecision.UnresolvedCurrentApp, plan[0].Decision);
        Assert.Equal(ForegroundImportDecision.UnresolvedApp, plan[1].Decision);
        Assert.All(plan, row => Assert.Empty(row.Segments));
    }

    [Fact]
    public void OverlappingBackupRowsDoNotSilentlyWinAgainstOneAnother()
    {
        var plan = CurrentFirstForegroundImport.Analyze([], [Row(1, "editor", 0, 20), Row(2, "browser", 2, 4), Row(3, "editor", 6, 8), Row(4, "editor", 20, 30)]);
        Assert.All(plan.Take(3), row => Assert.Equal(ForegroundImportDecision.OverlappingBackupRows, row.Decision));
        Assert.Equal(ForegroundImportDecision.AddWhole, plan[3].Decision);
    }

    [Fact]
    public void InvalidOrZeroLengthRecordsAreNotImportedAndAreNotSilent()
    {
        Assert.Throws<InvalidDataException>(() => CurrentFirstForegroundImport.Analyze([Row(1, "editor", 20, 10)], []));
        var row = Assert.Single(CurrentFirstForegroundImport.Analyze([], [Row(2, "editor", 10, 10)]));
        Assert.Equal(ForegroundImportDecision.InvalidInterval, row.Decision);
    }
}
