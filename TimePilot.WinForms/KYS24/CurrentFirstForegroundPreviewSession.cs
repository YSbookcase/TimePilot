namespace TimePilot.WinForms.KYS24;

internal sealed record CapturedForegroundPreview(KeepLaterPreparationCapture Capture, CurrentFirstForegroundPreview Preview);

// Scoped to one restore chooser and one selected ZIP. The chooser serializes load, refresh and disposal.
internal sealed class CurrentFirstForegroundPreviewSession(string zip, string database, string settings,
    bool includeIdle = false, bool includeProcess = false, bool includeRecorder = false) : IDisposable
{
    public CapturedForegroundPreview? Cached { get; private set; }

    public CapturedForegroundPreview Analyze(bool refresh = false) => AnalyzePeriod(Cached?.Preview.Binding?.Period, refresh);

    internal CapturedForegroundPreview AnalyzePeriod(BackupImportPeriod? period, bool refresh = false)
    {
        if (!refresh && Cached is { } cached && cached.Preview.Binding?.Period == period) return cached;
        var capture = KeepLaterPreparationCapture.Capture(zip, database, settings, DateTimeOffset.UtcNow, allowMissingCurrentSettings: true);
        try
        {
            var preview = CurrentFirstForegroundPreview.Read(capture.BackupSnapshot, capture.CurrentSnapshot, DateTimeOffset.UtcNow,
                includeIdle, includeProcess, includeRecorder, period);
            var previous = Cached;
            Cached = new(capture, preview);
            previous?.Capture.Dispose();
            return Cached;
        }
        catch
        {
            capture.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Cached?.Capture.Dispose();
        Cached = null;
    }
}
