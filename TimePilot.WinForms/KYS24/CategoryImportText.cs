namespace TimePilot.WinForms.KYS24;

internal sealed class CategoryImportText(UiLanguage language)
{
    private bool English => language == UiLanguage.English;
    public string Title => English ? "Import app categories..." : "앱 분류만 가져오기...";
    public string ExportTitle => English ? "Export app categories..." : "앱 분류 내보내기...";
    public string ImportFilter => English ? "Category JSON or backup ZIP (*.json;*.zip)|*.json;*.zip" : "분류 JSON 또는 백업 ZIP (*.json;*.zip)|*.json;*.zip";
    public string ExportFilter => English ? "Category JSON (*.json)|*.json" : "분류 JSON (*.json)|*.json";
    public string ExportWarning => English
        ? "Export app names and categories to JSON, including the process names of unclassified apps. Usage records, settings, executable paths and aliases are excluded. The names may reveal private information; review the file before sharing. This is not a full backup. Continue?"
        : "미분류 앱을 포함한 모든 앱의 프로세스명과 분류를 JSON으로 내보냅니다. 사용 기록·설정·실행 경로·별칭은 제외합니다. 앱과 분류 이름에 개인정보가 드러날 수 있으니 공유 전에 확인하세요. 전체 백업 파일은 아닙니다. 계속할까요?";
    public string Exporting => English ? "Exporting app categories..." : "앱 분류 내보내기 중...";
    public string ExportCompleted(string path) => English ? $"Category export completed.\n{path}" : $"분류 내보내기 완료.\n{path}";
    public string ExportFailed(string reason) => English ? $"Could not export categories.\n{reason}" : $"분류 내보내기에 실패했습니다.\n{reason}";
    public string ProcessNameOnlyWarning => English
        ? "This category-only file excludes executable paths. Apps are matched by process name only. Missing entries never clear current assignments. This is not a complete category restore."
        : "분류 전용 파일에는 실행 경로가 없어 프로세스명으로만 앱을 맞춥니다. 파일에 없는 항목은 초기화하지 않습니다. 완전한 분류 복원은 아닙니다.";
    public string Warning => English
        ? "Add missing apps without importing usage records or paths. Unclassified entries never change existing assignments. Known path conflicts are skipped. A safety backup is recommended."
        : "목록에 없는 앱은 추가하되 사용 기록이나 경로는 가져오지 않습니다. 파일에서 미분류인 앱은 기존 분류를 바꾸지 않습니다. 경로 충돌은 건너뜁니다. 안전 백업을 권장합니다.";
    public string Priority => English ? "Priority" : "적용 기준";
    public string CurrentPriority => English ? "Keep current assignments (default)" : "현재 분류 유지 (기본)";
    public string FilePriority => English ? "Use file assignments" : "파일 분류 우선";
    public string ReplaceColors => English ? "Use file colors for existing categories" : "기존 분류 색상도 파일 값으로 변경";
    public string CurrentColor => English ? "Current color" : "현재 색상";
    public string FileColor => English ? "File color" : "파일 색상";
    public string CategoryRow => English ? "Category" : "분류";
    public string ColorValue(string? value) => string.IsNullOrWhiteSpace(value) ? English ? "Default" : "기본색" : value;
    public string OverwriteConfirmation(CategoryImportPlan plan) => English
        ? $"Replace {plan.ReplacedApps} app assignments, including {plan.ReplacedUserApps} user assignments, and change {plan.ChangedColors} existing category colors? Color changes affect all apps using those categories. Approve the changes shown in the preview? Usage records and settings will not be restored."
        : $"앱 지정 {plan.ReplacedApps}개(사용자 지정 {plan.ReplacedUserApps}개 포함)를 교체하고 기존 분류 색상 {plan.ChangedColors}개를 변경할까요? 색상 변경은 해당 분류를 사용하는 모든 앱에 영향을 줍니다. 미리보기에 표시된 변경을 승인하면 적용합니다. 사용 기록과 설정은 복원하지 않습니다.";
    public string Analyzing => English ? "Reading the category or backup file..." : "분류 또는 백업 파일을 확인하는 중...";
    public string Applying => English ? "Creating safety backup and applying categories..." : "안전 백업 생성 및 분류 적용 중...";
    public string ApplyingWithoutBackup => English ? "Applying categories without a safety backup..." : "안전 백업 없이 분류 적용 중...";
    public string ApplyWithBackup => English ? "Choose backup folder and apply..." : "백업 폴더 선택 후 적용...";
    public string ApplyWithoutBackup => English ? "Apply without backup" : "백업 없이 적용";
    public string CreateBackup => English ? "Save a full backup outside app storage before applying (recommended)" : "적용 전 외부 폴더에 전체 백업 저장 (권장)";
    public string BackupFolderPrompt => English ? "Choose an external folder for the full backup ZIP" : "전체 백업 ZIP을 저장할 외부 폴더를 선택하세요";
    public string BackupFolderRejected(string reason) => English
        ? $"Choose another folder outside the app's data and installation folders. Nothing was applied.\n{reason}"
        : $"앱 데이터나 설치 폴더 밖의 다른 위치를 선택하세요. 가져오기는 적용하지 않았습니다.\n{reason}";
    public string SkipBackupConfirmation => English
        ? "Apply without creating a safety backup? Usage records and settings will remain, but there will be no new recovery backup for category changes."
        : "안전 백업을 만들지 않고 적용할까요? 사용 기록과 설정은 유지하지만, 분류 변경을 되돌릴 새 복구용 백업은 생성되지 않습니다.";
    public string NoChanges => English
        ? "There are no changes to apply. Review kept or skipped entries, then close this window. No backup or import will run."
        : "현재 데이터에 적용할 변경이 없습니다. 유지·건너뛰기 항목을 확인하고 닫으세요. 백업이나 가져오기는 실행하지 않습니다.";
    public string Cancel => English ? "Cancel" : "취소";
    public string Close => English ? "Close" : "닫기";
    public string App => English ? "App / category" : "앱 / 분류";
    public string Current => English ? "Current category" : "현재 분류";
    public string Backup => English ? "File category" : "파일 분류";
    public string Result => English ? "Action" : "처리";
    public string Unclassified => English ? "Unclassified" : "미분류";
    public string Category(string? name)
    {
        if (name is null) return "-";
        var builtin = AppCategoryDisplay.BuiltinCategories.FirstOrDefault(c =>
            string.Equals(c.CanonicalName, name, StringComparison.OrdinalIgnoreCase)
            || string.Equals(c.KoreanName, name, StringComparison.OrdinalIgnoreCase));
        return builtin is null ? name : English ? builtin.CanonicalName : builtin.KoreanName;
    }
    public string Summary(CategoryImportPlan plan) => English
        ? $"New categories: {plan.AddedCategories} | New apps: {plan.AddedApps} | New assignments: {plan.AssignedApps} | Replaced: {plan.ReplacedApps} (user: {plan.ReplacedUserApps}) | Colors: {plan.ChangedColors}"
        : $"분류 추가: {plan.AddedCategories}개 | 새 앱: {plan.AddedApps}개 | 새 지정: {plan.AssignedApps}개 | 지정 교체: {plan.ReplacedApps}개(사용자 {plan.ReplacedUserApps}개) | 색상 변경: {plan.ChangedColors}개";
    public string Completed(string? safetyPath) => safetyPath is null
        ? English ? "Category import completed. Usage records and settings were not restored.\nNo safety backup was created by your choice."
            : "분류 가져오기 완료. 사용 기록과 설정은 복원하지 않았습니다.\n사용자 선택에 따라 안전 백업을 생성하지 않았습니다."
        : English ? $"Category import completed. Usage records and settings were not restored.\nSafety backup: {safetyPath}"
            : $"분류 가져오기 완료. 사용 기록과 설정은 복원하지 않았습니다.\n안전 백업: {safetyPath}";
    public string RefreshFailed(string reason) => English
        ? $"Categories were imported, but the view could not refresh. Reopen the app.\n{reason}"
        : $"분류는 반영했지만 화면을 갱신하지 못했습니다. 앱을 다시 실행하세요.\n{reason}";
    public string Failed(string reason) => English
        ? $"Import failed. No category changes were committed. Reopen the file to try again.\n{reason}"
        : $"가져오기에 실패하여 분류 변경을 반영하지 않았습니다. 파일을 다시 열어 시도하세요.\n{reason}";
    public string Action(CategoryImportAction action) => (English, action) switch
    {
        (true, CategoryImportAction.Replace) => "Replace with file assignment",
        (false, CategoryImportAction.Replace) => "파일 분류로 교체",
        (true, CategoryImportAction.ReplaceUser) => "Replace user assignment (approval)",
        (false, CategoryImportAction.ReplaceUser) => "사용자 지정을 파일 값으로 교체 (승인)",
        (true, CategoryImportAction.UpdateColor) => "Change shared category color (approval)",
        (false, CategoryImportAction.UpdateColor) => "공유 분류 색상 변경 (승인)",
        (true, CategoryImportAction.AddCategory) => "Add category (import)",
        (false, CategoryImportAction.AddCategory) => "분류 추가 (import)",
        (true, CategoryImportAction.Assign) => "Assign (import)",
        (false, CategoryImportAction.Assign) => "분류 지정 (import)",
        (true, CategoryImportAction.KeepUser) => "Keep user assignment",
        (false, CategoryImportAction.KeepUser) => "사용자 지정 유지",
        (true, CategoryImportAction.KeepCurrent) => "Keep current assignment",
        (false, CategoryImportAction.KeepCurrent) => "현재 분류 유지",
        (true, CategoryImportAction.PathConflict) => "Skip: check different executable paths",
        (false, CategoryImportAction.PathConflict) => "건너뜀: 실행 경로 다름 (확인 필요)",
        (true, CategoryImportAction.AddApp) => "Add app with its category",
        (false, CategoryImportAction.AddApp) => "새 앱과 분류 추가",
        (true, CategoryImportAction.AddUnclassifiedApp) => "Add as unclassified",
        (false, CategoryImportAction.AddUnclassifiedApp) => "새 앱을 미분류로 추가",
        (true, CategoryImportAction.MatchCategory) => "Use existing category / color",
        (false, CategoryImportAction.MatchCategory) => "기존 분류·색상 사용",
        (true, _) => "Skip: category cannot be matched",
        _ => "건너뜀: 분류 매칭 불가"
    };
}
