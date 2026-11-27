using System.Buffers.Binary;
using SnapPlan.Core.Export;

namespace SnapPlan.Core.Tests.Export;

public class DibWriterTests
{
    [Theory]
    [InlineData(1, 4)]
    [InlineData(2, 8)]
    [InlineData(3, 12)]
    [InlineData(4, 12)]
    [InlineData(5, 16)]
    public void RowSize_is_padded_to_four_bytes(int width, int expected)
    {
        Assert.Equal(expected, DibWriter.RowSize(width));
    }

    [Fact]
    public void Writes_header()
    {
        var pixels = new byte[3 * 4 * 2];
        var dib = DibWriter.FromBgr32(pixels, 3, 2, 12);

        Assert.Equal(40, BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(0)));
        Assert.Equal(3, BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(4)));
        Assert.Equal(2, BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(8)));
        Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(dib.AsSpan(12)));
        Assert.Equal(24, BinaryPrimitives.ReadInt16LittleEndian(dib.AsSpan(14)));
        Assert.Equal(0, BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(16)));
        Assert.Equal(24, BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(20)));
        Assert.Equal(40 + 24, dib.Length);
    }

    [Fact]
    public void Writes_rows_bottom_up_and_drops_alpha()
    {
        // 2x2, stride with 4 bytes of padding. Top row: red, green. Bottom row: blue, white.
        byte[] pixels =
        [
            0, 0, 255, 99,   0, 255, 0, 99,   7, 7, 7, 7,
            255, 0, 0, 99,   255, 255, 255, 99,   7, 7, 7, 7,
        ];

        var dib = DibWriter.FromBgr32(pixels, 2, 2, 12);
        var data = dib.AsSpan(40);

        // First stored row = bottom image row: blue, white, 2 padding bytes.
        Assert.Equal(new byte[] { 255, 0, 0, 255, 255, 255, 0, 0 }, data[..8].ToArray());
        // Second stored row = top image row: red, green.
        Assert.Equal(new byte[] { 0, 0, 255, 0, 255, 0, 0, 0 }, data[8..16].ToArray());
    }

    [Fact]
    public void Rejects_short_buffer()
    {
        Assert.Throws<ArgumentException>(() => DibWriter.FromBgr32(new byte[10], 2, 2, 8));
    }
}
