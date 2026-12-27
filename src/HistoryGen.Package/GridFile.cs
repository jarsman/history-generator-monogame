using System.Buffers.Binary;
using System.Runtime.InteropServices;
using HistoryGen.Core.World;
using ZstdSharp;

namespace HistoryGen.Package;

/// <summary>
/// grid.bin: a 24-byte header, then the cells compressed with zstd.
/// Header: "HGRD", version u16, cell size u16, width u32, height u32,
/// compression u8 (1 = zstd), 3 empty bytes, uncompressed size u32.
/// </summary>
public static class GridFile
{
    public const int HeaderBytes = 24;

    private const ushort Version = 1;
    private const byte Zstd = 1;

    /// <summary>Far above the Large preset (513). A header that asks for more is damaged.</summary>
    private const uint MaxSide = 4096;

    private static ReadOnlySpan<byte> Magic => "HGRD"u8;

    public static byte[] Write(ReadOnlySpan<GridCell> cells, int width, int height)
    {
        if (cells.Length != width * height)
        {
            throw new ArgumentException($"Expected {width * height} cells, got {cells.Length}.", nameof(cells));
        }
        using var compressor = new Compressor();
        ReadOnlySpan<byte> raw = AsBytes(cells);
        ReadOnlySpan<byte> packed = compressor.Wrap(raw);

        var file = new byte[HeaderBytes + packed.Length];
        Magic.CopyTo(file);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(4), Version);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(6), GridCell.Bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(8), (uint)width);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(12), (uint)height);
        file[16] = Zstd;
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(20), (uint)raw.Length);
        packed.CopyTo(file.AsSpan(HeaderBytes));
        return file;
    }

    public static GridCell[] Read(ReadOnlySpan<byte> file, out int width, out int height)
    {
        if (file.Length < HeaderBytes || !file[..4].SequenceEqual(Magic))
        {
            throw new WorldPackageException("grid.bin is not a world grid.");
        }
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(file[4..]);
        ushort cellBytes = BinaryPrimitives.ReadUInt16LittleEndian(file[6..]);
        if (version != Version || cellBytes != GridCell.Bytes || file[16] != Zstd)
        {
            throw new WorldPackageException($"grid.bin has an unknown layout (version {version}, {cellBytes} bytes per cell).");
        }
        uint w = BinaryPrimitives.ReadUInt32LittleEndian(file[8..]);
        uint h = BinaryPrimitives.ReadUInt32LittleEndian(file[12..]);
        uint rawBytes = BinaryPrimitives.ReadUInt32LittleEndian(file[20..]);
        if (w is 0 or > MaxSide || h is 0 or > MaxSide || rawBytes != w * h * GridCell.Bytes)
        {
            throw new WorldPackageException($"grid.bin has an impossible size ({w} x {h}, {rawBytes} bytes).");
        }

        // The frame must declare the size the header asks for, so a small payload cannot make us
        // allocate a huge grid before decompressing. MaxSide bounds even a frame that truly declares much.
        ReadOnlySpan<byte> packed = file[HeaderBytes..];
        ulong declared;
        try
        {
            declared = Decompressor.GetDecompressedSize(packed);
        }
        catch (ZstdException e)
        {
            throw new WorldPackageException("grid.bin is damaged.", e);
        }
        if (declared != rawBytes)
        {
            throw new WorldPackageException($"grid.bin is damaged (its frame declares {declared} bytes, the header {rawBytes}).");
        }

        width = (int)w;
        height = (int)h;
        var cells = new GridCell[width * height];
        int written;
        try
        {
            using var decompressor = new Decompressor();
            written = decompressor.Unwrap(packed, AsBytes(cells.AsSpan()));
        }
        catch (ZstdException e)
        {
            throw new WorldPackageException("grid.bin is damaged.", e);
        }
        return written == rawBytes ? cells : throw new WorldPackageException("grid.bin is cut short.");
    }

    /// <summary>The layout of the file, for the manifest.</summary>
    internal static GridInfo Describe() => new()
    {
        File = "grid.bin",
        HeaderBytes = HeaderBytes,
        CellBytes = GridCell.Bytes,
        Order = "row-major, index = y * width + x, little-endian",
        Compression = "zstd",
        Fields =
        [
            Field("elevation", 0, "s16"), Field("temperature", 2, "s8"), Field("drainage", 3, "u8"), Field("rainfall", 4, "u16"),
            Field("river_flow", 6, "u16"), Field("biome_id", 8, "u16"), Field("geology_id", 10, "u16"), Field("region_id", 12, "u32"),
            Field("resource_mask", 16, "u32"), Field("savagery", 20, "u8"), Field("strangeness", 21, "u8"), Field("fertility", 22, "u8"),
            Field("flow_direction", 23, "u8"),
        ],
    };

    /// <summary>The cells as the bytes of the file format, without copying.</summary>
    internal static ReadOnlySpan<byte> AsBytes(ReadOnlySpan<GridCell> cells)
    {
        RequireLittleEndian();
        return MemoryMarshal.AsBytes(cells);
    }

    private static GridField Field(string name, int offset, string type) => new() { Name = name, Offset = offset, Type = type };

    private static Span<byte> AsBytes(Span<GridCell> cells)
    {
        RequireLittleEndian();
        return MemoryMarshal.AsBytes(cells);
    }

    private static void RequireLittleEndian()
    {
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException("World grids need a little-endian processor.");
        }
    }
}
