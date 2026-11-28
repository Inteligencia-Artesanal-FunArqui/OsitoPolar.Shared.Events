using System.Data.Common;

namespace OsitoPolar.Shared.Schema;

/// <summary>Reads tables, columns and non-primary indexes of the current database from information_schema (MySQL 8).</summary>
public sealed class MySqlSchemaReader(DbConnection connection) : ISchemaReader
{
    public async Task<SchemaSnapshot> ReadAsync(CancellationToken ct)
    {
        var snap = new SchemaSnapshot();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened) await connection.OpenAsync(ct);
        try
        {
            await using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT table_name AS t, column_name AS c FROM information_schema.columns WHERE table_schema = DATABASE() ORDER BY table_name, ordinal_position";
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct)) snap.AddColumn(r.GetString(0), r.GetString(1));
            }

            var parts = new Dictionary<(string Table, string Index), (bool Unique, List<string> Cols)>();
            await using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT table_name AS t, index_name AS i, column_name AS c, non_unique AS nu FROM information_schema.statistics " +
                                  "WHERE table_schema = DATABASE() AND index_name <> 'PRIMARY' ORDER BY table_name, index_name, seq_in_index";
                await using var r = await cmd.ExecuteReaderAsync(ct);
                while (await r.ReadAsync(ct))
                {
                    var key = (r.GetString(0), r.GetString(1));
                    if (r.IsDBNull(2)) continue; // functional index part
                    if (!parts.TryGetValue(key, out var v)) v = (Convert.ToInt32(r.GetValue(3)) == 0, new List<string>());
                    v.Cols.Add(r.GetString(2));
                    parts[key] = v;
                }
            }
            foreach (var (key, v) in parts) snap.AddIndex(key.Table, key.Index, v.Unique, v.Cols.ToArray());
        }
        finally
        {
            if (opened) await connection.CloseAsync();
        }
        return snap;
    }
}
