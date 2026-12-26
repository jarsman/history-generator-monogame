using System.Security.Cryptography;
using System.Text;
using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Package;

/// <summary>
/// SHA-256 over the uncompressed grid and every table in name order. The same
/// seed must give the same hash everywhere. Compare worlds by this, never by
/// their files: SQLite and zstd may store the same data differently.
/// Tables and columns that came after 1.0 are left out, so a world has the same hash in every 1.x.
/// </summary>
public static class ContentHash
{
    public const string Prefix = "sha256:";

    public static string Compute(ReadOnlySpan<GridCell> cells, IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> tables,
        IReadOnlyList<Table>? schema = null)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData("grid\n"u8);
        hash.AppendData(GridFile.AsBytes(cells));
        foreach (Table table in (schema ?? WorldSchema.Tables).Where(t => t.Since is null))
        {
            hash.AppendData(Encoding.UTF8.GetBytes($"\ntable {table.Name}\n"));
            AppendRows(hash, tables[table.Name], table.OriginalColumns);
        }
        return Prefix + Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>First 16 hex digits of one table's hash, to find which part of a history differs.</summary>
    public static string OfTable(string name, IReadOnlyList<DbValue[]> rows)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        AppendRows(hash, rows, WorldSchema.Tables.Single(t => t.Name == name).OriginalColumns);
        return Short(hash.GetHashAndReset());
    }

    /// <summary>First 16 hex digits of one map layer's hash, to find which world pass differs.</summary>
    public static string OfLayer(ReadOnlySpan<int> layer)
    {
        var bytes = new byte[layer.Length * sizeof(int)];
        for (int i = 0; i < layer.Length; i++)
        {
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(i * sizeof(int)), layer[i]);
        }
        return Short(SHA256.HashData(bytes));
    }

    private static void AppendRows(IncrementalHash hash, IReadOnlyList<DbValue[]> rows, int columns)
    {
        const int Portion = 1 << 14;
        var lines = new StringBuilder();
        foreach (DbValue[] row in rows)
        {
            CanonicalJson.AppendRow(lines, row.AsSpan(0, columns));
            lines.Append('\n');
            if (lines.Length >= Portion)
            {
                hash.AppendData(Encoding.UTF8.GetBytes(lines.ToString()));
                lines.Clear();
            }
        }
        hash.AppendData(Encoding.UTF8.GetBytes(lines.ToString()));
    }

    private static string Short(byte[] hash) => Convert.ToHexStringLower(hash)[..16];
}
