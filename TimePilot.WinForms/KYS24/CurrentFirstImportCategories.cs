using Microsoft.Data.Sqlite;

namespace TimePilot.WinForms.KYS24;

internal sealed record ImportedAppCategory(long? CurrentId, string Name, string? Color);

internal static class CurrentFirstImportCategories
{
    private sealed record Category(long Id, string Name, string? Color, bool Builtin);

    internal static IReadOnlyDictionary<long, ImportedAppCategory> Resolve(SqliteConnection backup, SqliteConnection current,
        SqliteTransaction? transaction)
    {
        var result = new Dictionary<long, ImportedAppCategory>();
        var originals = Read(backup, null);
        var existing = Read(current, transaction);
        foreach (var category in originals)
        {
            var key = Canonical(category.Name);
            if (category.Builtin && key is null || !category.Builtin && key is not null) continue;
            if (originals.Count(other => Equivalent(category, other)) != 1) continue;
            var matches = existing.Where(other => Equivalent(category, other)).ToArray();
            if (matches.Length == 1)
                result[category.Id] = new(matches[0].Id, key ?? matches[0].Name, null);
            else if (matches.Length == 0 && !category.Builtin
                && !existing.Any(other => Same(other.Name, category.Name)) && ValidColor(category.Color))
                result[category.Id] = new(null, category.Name, category.Color);
        }
        return result;
    }

    private static Category[] Read(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT id,name,color,is_builtin FROM app_categories ORDER BY id;";
        using var reader = command.ExecuteReader();
        var result = new List<Category>();
        while (reader.Read())
            if (reader.GetValue(0) is long id && id > 0 && reader.GetValue(1) is string name && !string.IsNullOrWhiteSpace(name)
                && name == name.Trim() && reader.GetValue(2) is (string or DBNull) && reader.GetValue(3) is long builtin && builtin is 0 or 1)
                result.Add(new(id, name, reader.GetValue(2) as string, builtin == 1));
        return result.ToArray();
    }

    private static bool Same(string? left, string? right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static string? Canonical(string name) => AppCategoryDisplay.BuiltinCategories
        .FirstOrDefault(category => Same(category.CanonicalName, name) || Same(category.KoreanName, name))?.CanonicalName;

    private static bool Equivalent(Category left, Category right) => left.Builtin == right.Builtin && (left.Builtin
        ? Canonical(left.Name) is { } canonical && Same(canonical, Canonical(right.Name)) : Same(left.Name, right.Name));

    private static bool ValidColor(string? color)
    {
        if (color is null) return true;
        try { _ = ColorTranslator.FromHtml(color); return true; }
        catch (ArgumentException) { return false; }
    }

    internal static long Insert(SqliteConnection connection, SqliteTransaction transaction, ImportedAppCategory category, string now)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO app_categories(name,color,sort_order,is_builtin,source,created_at,updated_at)
            VALUES($name,$color,(SELECT coalesce(max(sort_order),0)+10 FROM app_categories),0,'import',$now,$now) RETURNING id;
            """;
        command.Parameters.AddWithValue("$name", category.Name);
        command.Parameters.AddWithValue("$color", (object?)category.Color ?? DBNull.Value);
        command.Parameters.AddWithValue("$now", now);
        return (long)command.ExecuteScalar()!;
    }
}
