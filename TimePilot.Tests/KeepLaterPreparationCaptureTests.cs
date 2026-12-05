using System.IO.Compression;
using System.Text.Json;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class KeepLaterPreparationCaptureTests
{
    private static void Zip(CategoryImportFixture f)
    {
        f.BuildZip();
        using var zip = ZipFile.Open(f.Zip, ZipArchiveMode.Update);
        using var writer = new StreamWriter(zip.CreateEntry("metadata.json").Open());
        writer.Write(JsonSerializer.Serialize(new DataBackupMetadata(1, f.Now.AddHours(1), f.Now.AddHours(1), "synthetic")));
    }

    [Fact]
    public void FrozenCaptureSurvivesRecordingChangesAndOriginalZipRemoval()
    {
        using var f = new CategoryImportFixture();
        KeepLaterStagingBuilderTests.Populate(f);
        Zip(f);
        var original = f.Hash(f.TargetDb);
        var settings = f.Hash(f.Settings);
        var capture = KeepLaterPreparationCapture.Capture(f.Zip, f.TargetDb, f.Settings, f.Now.AddDays(1));
        using (capture)
        {
            Assert.Equal(original, f.Hash(f.TargetDb));
            Assert.Equal(settings, f.Hash(f.Settings));
            var plan = capture.Analyze().WithSettingsChoice(RestoreSettingsChoice.KeepCurrent);
            Assert.Empty(plan.Blockers);
            // Simulates resumed recording/settings changes; output must still use captured evidence.
            f.Execute(f.TargetDb, "UPDATE apps SET user_alias='after capture';");
            File.WriteAllText(f.Settings, "{}");
            File.Delete(f.Zip);
            var root = capture.BuildWorkspace(plan, f.Root, CancellationToken.None);
            Assert.Equal(new(RestoreWorkspaceState.Ready, true, true), KeepLaterRestoreWorkspace.Inspect(root));
            Assert.Equal(settings, f.Hash(Path.Combine(root, "current", "settings.json")));
            Assert.NotEqual(plan.CurrentSha256, f.Hash(f.TargetDb));
        }
        Assert.Throws<ObjectDisposedException>(capture.Analyze);
    }

    [Theory]
    [InlineData("timepilot.db")]
    [InlineData("metadata.json")]
    public void DuplicateEntriesAreRejectedBeforeCapture(string name)
    {
        using var f = new CategoryImportFixture();
        Zip(f);
        using (var zip = ZipFile.Open(f.Zip, ZipArchiveMode.Update)) zip.CreateEntry(name);
        Assert.Throws<InvalidDataException>(() => KeepLaterPreparationCapture.Capture(f.Zip, f.TargetDb, f.Settings, f.Now.AddDays(1)));
    }
}
