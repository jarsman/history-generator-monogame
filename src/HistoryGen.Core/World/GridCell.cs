using System.Runtime.InteropServices;

namespace HistoryGen.Core.World;

/// <summary>
/// One map cell exactly as grid.bin stores it: 24 bytes, little-endian. The
/// content hash covers these bytes, so the layout is part of the world format.
/// </summary>
[StructLayout(LayoutKind.Explicit, Size = Bytes)]
public readonly struct GridCell
{
    public const int Bytes = 24;
    public const byte NoFlow = 255;

    /// <summary>Metres relative to sea level (in a lake: the lake bed).</summary>
    [field: FieldOffset(0)] public short Elevation { get; init; }

    /// <summary>Annual mean, degrees Celsius.</summary>
    [field: FieldOffset(2)] public sbyte Temperature { get; init; }

    /// <summary>Soil drainage 0..100 (low = waterlogged).</summary>
    [field: FieldOffset(3)] public byte Drainage { get; init; }

    /// <summary>Millimetres per year.</summary>
    [field: FieldOffset(4)] public ushort Rainfall { get; init; }

    /// <summary>0 = no river, else discharge in tenths of cubic metres per second.</summary>
    [field: FieldOffset(6)] public ushort RiverFlow { get; init; }

    [field: FieldOffset(8)] public ushort BiomeId { get; init; }

    [field: FieldOffset(10)] public ushort GeologyId { get; init; }

    [field: FieldOffset(12)] public uint RegionId { get; init; }

    /// <summary>Bit n = the resource with "bit": n in defs/resources.json.</summary>
    [field: FieldOffset(16)] public uint ResourceMask { get; init; }

    [field: FieldOffset(20)] public byte Savagery { get; init; }

    [field: FieldOffset(21)] public byte Strangeness { get; init; }

    [field: FieldOffset(22)] public byte Fertility { get; init; }

    /// <summary>Where water flows next: 0 = N, clockwise to 7 = NW, or NoFlow.</summary>
    [field: FieldOffset(23)] public byte FlowDirection { get; init; }
}
