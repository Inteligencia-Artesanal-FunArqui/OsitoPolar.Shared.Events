using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Microsoft.Extensions.Logging;

namespace OsitoPolar.Shared.Schema;

/// <summary>SQL that runs once, right after <c>Table.Column</c> was added to an existing database (for example "mark old rows as already published").</summary>
public sealed record SchemaBackfill(string Table, string Column, string Sql);

public sealed record SchemaUpgradeResult(int TablesCreated, int ColumnsAdded, int IndexesCreated, int BackfillsRun, int Failures);

/// <summary>
/// Brings a database created by an OLDER model (EnsureCreated never alters an existing database) up to the current model:
/// creates missing tables, adds missing columns and missing indexes. Additive and idempotent: it never drops or alters anything,
/// and a failing step (for example a unique index over duplicate rows) is logged and skipped instead of crashing the service.
/// Run it right after <c>EnsureCreated()</c>; not needed on the <c>Database:UseMigrations</c> path.
/// </summary>
public static class SchemaUpgrader
{
    public static async Task<SchemaUpgradeResult> UpgradeAsync(DbContext db, ILogger logger, IReadOnlyList<SchemaBackfill>? backfills = null, CancellationToken ct = default)
    {
        var provider = db.Database.ProviderName ?? "";
        if (!provider.Contains("mysql", StringComparison.OrdinalIgnoreCase))
        {
            logger.LogDebug("Schema upgrade skipped for provider {Provider}", provider);
            return new SchemaUpgradeResult(0, 0, 0, 0, 0);
        }

        var model = db.GetService<IDesignTimeModel>().Model;
        var differ = db.GetService<IMigrationsModelDiffer>();
        var generator = db.GetService<IMigrationsSqlGenerator>();
        var ops = differ.GetDifferences(null, model.GetRelationalModel());

        var createTables = ops.OfType<CreateTableOperation>().ToDictionary(o => o.Name, StringComparer.OrdinalIgnoreCase);
        var createIndexes = ops.OfType<CreateIndexOperation>().ToList();

        var expected = new SchemaSnapshot();
        foreach (var t in createTables.Values) expected.AddTable(t.Name, t.Columns.Select(c => c.Name).ToArray());
        foreach (var i in createIndexes) expected.AddIndex(i.Table, i.Name, i.IsUnique, i.Columns);

        var actual = await new MySqlSchemaReader(db.Database.GetDbConnection()).ReadAsync(ct);
        var plan = SchemaPlanner.Plan(expected, actual);
        if (plan.IsEmpty)
        {
            logger.LogInformation("Schema is up to date");
            return new SchemaUpgradeResult(0, 0, 0, 0, 0);
        }

        int tables = 0, columns = 0, indexes = 0, backfillsRun = 0, failures = 0;
        var conn = db.Database.GetDbConnection();
        var opened = conn.State != System.Data.ConnectionState.Open;
        if (opened) await conn.OpenAsync(ct);
        try
        {
            async Task<bool> Run(MigrationOperation op, string what)
            {
                try
                {
                    foreach (var c in generator.Generate(new[] { op }, model))
                    {
                        await using var cmd = conn.CreateCommand();
                        cmd.CommandText = c.CommandText;
                        await cmd.ExecuteNonQueryAsync(ct);
                    }
                    logger.LogInformation("Schema upgrade applied: {What}", what);
                    return true;
                }
                catch (Exception ex)
                {
                    failures++;
                    logger.LogWarning(ex, "Schema upgrade skipped: {What} ({Reason})", what, ex.Message);
                    return false;
                }
            }

            foreach (var t in plan.TablesToCreate)
                if (await Run(createTables[t], $"create table {t}")) tables++;

            var added = new List<(string Table, string Column)>();
            foreach (var (table, column) in plan.ColumnsToAdd)
            {
                var add = createTables[table].Columns.First(c => string.Equals(c.Name, column, StringComparison.OrdinalIgnoreCase));
                EnsureDefault(add);
                if (await Run(add, $"add column {table}.{column}")) { columns++; added.Add((table, column)); }
            }

            foreach (var b in backfills ?? Array.Empty<SchemaBackfill>())
            {
                if (!added.Any(a => string.Equals(a.Table, b.Table, StringComparison.OrdinalIgnoreCase) && string.Equals(a.Column, b.Column, StringComparison.OrdinalIgnoreCase))) continue;
                if (await Run(new SqlOperation { Sql = b.Sql }, $"backfill after {b.Table}.{b.Column}")) backfillsRun++;
            }

            foreach (var wanted in plan.IndexesToCreate)
            {
                var op = createIndexes.First(i => string.Equals(i.Table, wanted.Table, StringComparison.OrdinalIgnoreCase) && string.Equals(i.Name, wanted.Name, StringComparison.OrdinalIgnoreCase));
                if (await Run(op, $"create {(wanted.Unique ? "unique " : "")}index {wanted.Name} on {wanted.Table}")) indexes++;
            }
        }
        finally
        {
            if (opened) await conn.CloseAsync();
        }

        logger.LogInformation("Schema upgrade finished: {Tables} tables, {Columns} columns, {Indexes} indexes, {Backfills} backfills, {Failures} skipped", tables, columns, indexes, backfillsRun, failures);
        return new SchemaUpgradeResult(tables, columns, indexes, backfillsRun, failures);
    }

    /// <summary>ADD COLUMN ... NOT NULL on a table that already has rows needs a value for them.</summary>
    private static void EnsureDefault(AddColumnOperation add)
    {
        if (add.IsNullable || add.DefaultValue != null || add.DefaultValueSql != null || add.ComputedColumnSql != null) return;
        var type = (add.ColumnType ?? "").ToLowerInvariant();
        if (type.Contains("text") || type.Contains("blob") || type.Contains("json")) return; // MySQL fills these implicitly
        var clr = Nullable.GetUnderlyingType(add.ClrType) ?? add.ClrType;
        if (clr == typeof(string)) add.DefaultValue = "";
        else if (clr == typeof(bool)) add.DefaultValue = false;
        else if (clr == typeof(DateTime)) add.DefaultValue = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        else if (clr == typeof(DateTimeOffset)) add.DefaultValue = new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
        else if (clr == typeof(Guid)) add.DefaultValue = Guid.Empty;
        else if (clr.IsEnum) add.DefaultValue = Activator.CreateInstance(clr);
        else if (clr.IsValueType) add.DefaultValue = Activator.CreateInstance(clr);
    }
}
