namespace TimePilot.WinForms.KYS24;

internal sealed record CapturedForegroundPreview(KeepLaterPreparationCapture Capture, CurrentFirstForegroundPreview Preview);

// Scoped to one restore chooser and one selected ZIP. The chooser serializes load, refresh and disposal.
internal sealed class CurrentFirstForegroundPreviewSession(string zip, string database, string settings) : IDisposable
{
    public CapturedForegroundPreview? Cached { get; private set; }

    public CapturedForegroundPreview Analyze(bool refresh = false)
    {
        if (!refresh && Cached is { } cached) return cached;
        var capture = KeepLaterPreparationCapture.Capture(zip, database, settings, DateTimeOffset.UtcNow);
        try
        {
            var preview = CurrentFirstForegroundPreview.Read(capture.BackupSnapshot, capture.CurrentSnapshot, DateTimeOffset.UtcNow);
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
