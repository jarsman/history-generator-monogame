using HistoryGen.Core.Schema;
using HistoryGen.Core.World;

namespace HistoryGen.Package;

/// <summary>Everything in one world package folder, in memory.</summary>
public sealed class WorldPackage
{
    public required Manifest Manifest { get; init; }

    /// <summary>Row by row: index = y * width + x.</summary>
    public required GridCell[] Cells { get; init; }

    /// <summary>Rows by table name, each row in the column order of WorldSchema.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<DbValue[]>> Tables { get; init; }

    /// <summary>The definition files the world was made with: file name without ".json" to exact text.</summary>
    public required IReadOnlyDictionary<string, string> Definitions { get; init; }

    /// <summary>The content hash worked out from the data, to compare with Manifest.ContentHash.</summary>
    public string ComputeContentHash() => ContentHash.Compute(Cells, Tables);
}

/// <summary>A world package that is damaged, incomplete or of an unknown format.</summary>
public sealed class WorldPackageException(string message, Exception? inner = null) : Exception(message, inner);
