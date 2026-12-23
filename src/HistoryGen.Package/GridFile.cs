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

        width = (int)w;
        height = (int)h;
        var cells = new GridCell[width * height];
        int written;
        try
        {
            using var decompressor = new Decompressor();
            written = decompressor.Unwrap(file[HeaderBytes..], AsBytes(cells.AsSpan()));
        }
        catch (ZstdException e)
        {
            throw new WorldPackageException("grid.bin is damaged.", e);
        }
        return written == rawBytes ? cells : throw new WorldPackageException("grid.bin is cut short.");
    }

    /// <summary>The cells as the bytes of the file format, without copying.</summary>
    internal static ReadOnlySpan<byte> AsBytes(ReadOnlySpan<GridCell> cells)
    {
        RequireLittleEndian();
        return MemoryMarshal.AsBytes(cells);
    }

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
