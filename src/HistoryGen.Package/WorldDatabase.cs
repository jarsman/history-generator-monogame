using HistoryGen.Core.Schema;
using Microsoft.Data.Sqlite;

namespace HistoryGen.Package;

/// <summary>Reads and writes world.histdb, a SQLite database with the tables of WorldSchema.</summary>
public static class WorldDatabase
{
    /// <param name="format">The format of the world. What came later is empty.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> Read(string path, string format, IReadOnlyList<Table>? schema = null)
    {
        try
        {
            using SqliteConnection db = Open(path, SqliteOpenMode.ReadOnly);
            var tables = new Dictionary<string, IReadOnlyList<DbValue[]>>();
            foreach (Table table in schema ?? WorldSchema.Tables)
            {
                tables[table.Name] = WorldVersions.Has(format, table.Since) ? ReadTable(db, table, format) : [];
            }
            return tables;
        }
        catch (SqliteException e)
        {
            throw new WorldPackageException($"world.histdb cannot be read: {e.Message}", e);
        }
    }

    /// <summary>Writes a new database. An existing file at the path is replaced.</summary>
    public static void Write(string path, IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables)
    {
        File.Delete(path);
        using SqliteConnection db = Open(path, SqliteOpenMode.ReadWriteCreate);
        Fill(db, tables);
    }

    /// <summary>Makes every table and index in an empty database, and puts the rows in.</summary>
    internal static void Fill(SqliteConnection db, IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables)
    {
        using SqliteTransaction transaction = db.BeginTransaction();
        foreach (Table table in WorldSchema.Tables)
        {
            Execute(db, transaction, WorldSchema.CreateTableSql(table));
            InsertRows(db, transaction, table, tables[table.Name]);
        }
        foreach (string index in WorldSchema.Indexes)
        {
            Execute(db, transaction, index);
        }
        transaction.Commit();
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        // Without pooling the file is free again as soon as the connection closes.
        var settings = new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false };
        var db = new SqliteConnection(settings.ToString());
        db.Open();
        return db;
    }

    private static List<DbValue[]> ReadTable(SqliteConnection db, Table table, string format)
    {
        using SqliteCommand command = db.CreateCommand();
        // rowid is the order the rows were written in, which is the order they are hashed in.
        command.CommandText = $"SELECT {string.Join(", ", table.Columns.Select(c => WorldVersions.Has(format, c.Since) ? c.Name : "NULL"))} FROM {table.Name} ORDER BY rowid";
        using SqliteDataReader reader = command.ExecuteReader();
        var rows = new List<DbValue[]>();
        while (reader.Read())
        {
            var row = new DbValue[table.Columns.Count];
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = reader.GetValue(i) switch
                {
                    DBNull => DbValue.Null,
                    long number => number,
                    string text => text,
                    var other => throw new WorldPackageException(
                        $"{table.Name}.{table.Columns[i].Name} holds a {other.GetType().Name}; worlds only hold whole numbers and text."),
                };
            }
            rows.Add(row);
        }
        return rows;
    }

    private static void InsertRows(SqliteConnection db, SqliteTransaction transaction, Table table, IReadOnlyList<DbValue[]> rows)
    {
        using SqliteCommand command = db.CreateCommand();
        command.Transaction = transaction;
        SqliteParameter[] parameters = [.. table.Columns.Select((_, i) => command.Parameters.Add($"$p{i}",
            table.Columns[i].Type == ColumnType.Text ? SqliteType.Text : SqliteType.Integer))];
        command.CommandText = $"INSERT INTO {table.Name} ({string.Join(", ", table.Columns.Select(c => c.Name))}) "
            + $"VALUES ({string.Join(", ", parameters.Select(p => p.ParameterName))})";
        foreach (DbValue[] row in rows)
        {
            if (row.Length != parameters.Length)
            {
                throw new ArgumentException($"A row of {table.Name} has {row.Length} values, expected {parameters.Length}.");
            }
            for (int i = 0; i < row.Length; i++)
            {
                parameters[i].Value = row[i].IsNull ? DBNull.Value : row[i].Text ?? (object)row[i].Number;
            }
            command.ExecuteNonQuery();
        }
    }

    private static void Execute(SqliteConnection db, SqliteTransaction transaction, string sql)
    {
        using SqliteCommand command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
