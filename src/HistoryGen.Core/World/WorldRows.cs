using HistoryGen.Core.Schema;

namespace HistoryGen.Core.World;

/// <summary>The rows a world map adds to the database.</summary>
public static class WorldRows
{
    /// <summary>Rows of the table "region".</summary>
    public static IReadOnlyList<DbValue[]> Regions(WorldMap map) =>
    [
        .. map.Regions.Select(r => new DbValue[]
        {
            r.Id,
            r.Word is null ? CanonicalJson.Row(r.NameSlots[0], r.NameSlots[1]) : CanonicalJson.Row(r.NameSlots[0], r.NameSlots[1], r.Word),
            r.BiomeId,
            r.CellCount,
            CanonicalJson.Row(r.MinX, r.MinY, r.MaxX, r.MaxY),
        }),
    ];

    /// <summary>Rows of the table "cell_resource".</summary>
    public static IReadOnlyList<DbValue[]> Deposits(WorldMap map) =>
        [.. map.Deposits.Select(d => new DbValue[] { d.X, d.Y, d.ResourceKey, d.Abundance })];
}
