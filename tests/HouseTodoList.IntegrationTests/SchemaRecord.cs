using Microsoft.Data.Sqlite;

namespace HouseTodoList.IntegrationTests;

/// <summary>A database's tables, columns, indexes and foreign keys as SQLite's pragmas report them, one line each, in a stable order.</summary>
internal static class SchemaRecord
{
    private const string Query = """
        SELECT 'table ' || t.name FROM sqlite_master t WHERE t.type = 'table' AND t.name NOT LIKE 'sqlite_%'
        UNION ALL
        SELECT 'column ' || t.name || '.' || c.name || ' ' || c.type || ' notnull=' || c."notnull" || ' default=' || ifnull(c.dflt_value, 'none') || ' pk=' || c.pk
        FROM sqlite_master t, pragma_table_info(t.name) c WHERE t.type = 'table' AND t.name NOT LIKE 'sqlite_%'
        UNION ALL
        SELECT 'index ' || t.name || '.' || i.name || ' unique=' || i."unique" || ' origin=' || i.origin || ' partial=' || i.partial || ' column ' || k.seqno || '=' || k.name
        FROM sqlite_master t, pragma_index_list(t.name) i, pragma_index_info(i.name) k WHERE t.type = 'table' AND t.name NOT LIKE 'sqlite_%'
        UNION ALL
        SELECT 'foreign key ' || t.name || '.' || f."from" || ' to ' || f."table" || '.' || f."to" || ' seq=' || f.seq || ' update=' || f.on_update || ' delete=' || f.on_delete || ' match=' || f."match"
        FROM sqlite_master t, pragma_foreign_key_list(t.name) f WHERE t.type = 'table' AND t.name NOT LIKE 'sqlite_%'
        """;

    internal static async Task<IReadOnlyList<string>> ReadAsync(string connectionString)
    {
        using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = Query;
        using var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        var lines = new List<string>();
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            lines.Add(reader.GetString(0));
        }

        return [.. lines.Order(StringComparer.Ordinal)];
    }
}
