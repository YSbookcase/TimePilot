using System.Reflection;
using System.Runtime.ExceptionServices;
using TimePilot.WinForms;
using TimePilot.WinForms.KYS24;
using Xunit;

namespace TimePilot.Tests;

public sealed class AppCategoryManagementTransferTests
{
    [Fact]
    public void SuccessfulImportRevealsCategorizedAppsAndClearsTheEarlierUndo()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            using var fixture = new CategoryImportFixture();
            using var icons = new AppIconCache();
            var app = fixture.AddApp(fixture.Target, "category-test", null);
            var manual = fixture.Target.CreateCustomAppCategory("Manual", "#123456");
            var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var exportCalls = 0;
            var importCalls = 0;
            var acceptsImport = false;
            long imported = 0;
            using var form = new AppCategoryManagementForm(fixture.Target, AppSettings.Load(fixture.Settings), UiLanguage.English, icons,
                new AppExecutableMetadataCache(), async owner =>
                {
                    Assert.Equal(nameof(AppCategoryManagementForm), owner.GetType().Name);
                    importCalls++;
                    if (!acceptsImport) return false;
                    await pending.Task;
                    imported = fixture.Target.CreateCustomAppCategory("Imported", "#654321");
                    fixture.Target.SetAppPrimaryCategory(app, imported);
                    return true;
                }, _ => { exportCalls++; return Task.CompletedTask; });
            form.Shown += async (_, _) =>
            {
                try
                {
                    var importButton = Assert.IsType<Button>(Assert.Single(form.Controls.Find("importCategoriesButton", true)));
                    var exportButton = Assert.IsType<Button>(Assert.Single(form.Controls.Find("exportCategoriesButton", true)));
                    var deadline = DateTime.UtcNow.AddSeconds(8);
                    while (!importButton.Enabled && DateTime.UtcNow < deadline) await Task.Delay(10);
                    Assert.True(importButton.Enabled);
                    var controls = Controls(form).ToArray();
                    var grid = Assert.Single(controls.OfType<DataGridView>());
                    var filter = Assert.Single(controls.OfType<ComboBox>(), box => box.Items.Contains("Uncategorized only"));
                    filter.SelectedItem = "All";
                    var assign = Assert.Single(controls.OfType<ComboBox>(),
                        box => box.Items.Cast<object>().Any(item => item.ToString() == "(Uncategorized)"));
                    assign.SelectedItem = Assert.Single(assign.Items.Cast<object>(), item => item.ToString() == "Manual");
                    Assert.Single(grid.Rows.Cast<DataGridViewRow>()).Selected = true;
                    Assert.Single(controls.OfType<Button>(), button => button.Text == "Apply").PerformClick();
                    Assert.Equal(manual, AssignedCategory());

                    filter.SelectedItem = "Uncategorized only";
                    await form.ImportCategoriesAsync();
                    Assert.Equal(manual, AssignedCategory());
                    Assert.Equal("Uncategorized only", filter.SelectedItem);
                    acceptsImport = true;
                    var operation = form.ImportCategoriesAsync();
                    Assert.False(importButton.Enabled);
                    Assert.False(exportButton.Enabled);
                    await form.ExportCategoriesAsync();
                    await form.ImportCategoriesAsync();
                    Assert.Equal(0, exportCalls);
                    Assert.Equal(2, importCalls);
                    pending.SetResult();
                    await operation;

                    Assert.True(form.CategoriesChanged);
                    Assert.Equal(imported, AssignedCategory());
                    Assert.Equal("All", filter.SelectedItem);
                    Assert.Contains(assign.Items.Cast<object>(), item => item.ToString() == "Imported");
                    Assert.Equal(imported, Assert.IsType<AppCategoryManagementRow>(
                        Assert.Single(grid.Rows.Cast<DataGridViewRow>()).DataBoundItem).PrimaryCategoryId);
                    typeof(AppCategoryManagementForm).GetMethod("UndoLastCategoryChange", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, null);
                    Assert.Equal(imported, AssignedCategory());
                    await form.ExportCategoriesAsync();
                    Assert.Equal(1, exportCalls);
                }
                catch (Exception ex)
                {
                    failure = ex;
                    pending.TrySetResult();
                }
                finally { form.Close(); }
            };
            Application.Run(form);

            object? AssignedCategory() => fixture.Scalar($"SELECT primary_category_id FROM apps WHERE id={app};");
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(20)));
        if (failure is not null) ExceptionDispatchInfo.Capture(failure).Throw();
    }

    private static IEnumerable<Control> Controls(Control root)
    {
        foreach (Control child in root.Controls)
        {
            yield return child;
            foreach (var nested in Controls(child)) yield return nested;
        }
    }
}
