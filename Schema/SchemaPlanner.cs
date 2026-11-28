namespace OsitoPolar.Shared.Schema;

/// <summary>One index (non-primary) of a table.</summary>
public sealed record IndexInfo(string Table, string Name, bool Unique, IReadOnlyList<string> Columns);

/// <summary>Tables, columns and indexes of a schema, names compared case-insensitively. Used for the model and for the live database.</summary>
public sealed class SchemaSnapshot
{
    private readonly List<string> _tableOrder = new();
    private readonly Dictionary<string, List<string>> _columns = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IndexInfo> _indexes = new();

    public IReadOnlyList<string> Tables => _tableOrder;
    public IReadOnlyList<IndexInfo> Indexes => _indexes;

    public bool HasTable(string table) => _columns.ContainsKey(table);
    public IReadOnlyList<string> ColumnsOf(string table) => _columns.TryGetValue(table, out var c) ? c : Array.Empty<string>();
    public bool HasColumn(string table, string column) => ColumnsOf(table).Contains(column, StringComparer.OrdinalIgnoreCase);
    public IEnumerable<IndexInfo> IndexesOf(string table) => _indexes.Where(i => string.Equals(i.Table, table, StringComparison.OrdinalIgnoreCase));

    public SchemaSnapshot AddTable(string table, params string[] columns)
    {
        if (!_columns.TryGetValue(table, out var list)) { list = new List<string>(); _columns[table] = list; _tableOrder.Add(table); }
        foreach (var c in columns) AddColumn(table, c);
        return this;
    }

    public SchemaSnapshot AddColumn(string table, string column)
    {
        AddTable(table);
        var list = _columns[table];
        if (!list.Contains(column, StringComparer.OrdinalIgnoreCase)) list.Add(column);
        return this;
    }

    public SchemaSnapshot AddIndex(string table, string name, bool unique, params string[] columns)
    {
        _indexes.Add(new IndexInfo(table, name, unique, columns));
        return this;
    }
}

/// <summary>Reads the live schema (one implementation per database engine; tests use a fake).</summary>
public interface ISchemaReader
{
    Task<SchemaSnapshot> ReadAsync(CancellationToken ct);
}

public sealed record SchemaPlan(
    IReadOnlyList<string> TablesToCreate,
    IReadOnlyList<(string Table, string Column)> ColumnsToAdd,
    IReadOnlyList<IndexInfo> IndexesToCreate)
{
    public bool IsEmpty => TablesToCreate.Count == 0 && ColumnsToAdd.Count == 0 && IndexesToCreate.Count == 0;
}

/// <summary>Pure decision: what must be applied to turn <c>actual</c> into (a superset of) <c>model</c>. Never drops or alters anything.</summary>
public static class SchemaPlanner
{
    public static SchemaPlan Plan(SchemaSnapshot model, SchemaSnapshot actual)
    {
        var tables = new List<string>();
        var columns = new List<(string, string)>();
        foreach (var table in model.Tables)
        {
            if (!actual.HasTable(table)) { tables.Add(table); continue; }
            foreach (var column in model.ColumnsOf(table))
                if (!actual.HasColumn(table, column)) columns.Add((table, column));
        }

        var indexes = new List<IndexInfo>();
        foreach (var wanted in model.Indexes)
        {
            var present = actual.IndexesOf(wanted.Table).ToList();
            var covered = present.Any(p => string.Equals(p.Name, wanted.Name, StringComparison.OrdinalIgnoreCase))
                || present.Any(p => p.Columns.SequenceEqual(wanted.Columns, StringComparer.OrdinalIgnoreCase) && (p.Unique || !wanted.Unique));
            if (!covered) indexes.Add(wanted);
        }
        return new SchemaPlan(tables, columns, indexes);
    }
}
