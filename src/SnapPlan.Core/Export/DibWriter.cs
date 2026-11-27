using System.Buffers.Binary;

namespace SnapPlan.Core.Export;

/// <summary>
/// Builds a packed CF_DIB (BITMAPINFOHEADER + 24-bit bottom-up pixels) from 32-bit BGRX pixels.
/// 24-bit is used on purpose: 32-bit DIBs are interpreted inconsistently (alpha) by older apps.
/// </summary>
public static class DibWriter
{
    public const int HeaderSize = 40;

    /// <summary>96 DPI expressed in pixels per metre.</summary>
    private const int PixelsPerMetre96Dpi = 3780;

    public static byte[] FromBgr32(ReadOnlySpan<byte> pixels, int width, int height, int stride)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentOutOfRangeException.ThrowIfLessThan(stride, width * 4);
        if (pixels.Length < stride * (height - 1) + width * 4)
            throw new ArgumentException("Pixel buffer is too small.", nameof(pixels));

        int rowSize = RowSize(width);
        int imageSize = rowSize * height;
        var dib = new byte[HeaderSize + imageSize];
        var header = dib.AsSpan(0, HeaderSize);

        BinaryPrimitives.WriteInt32LittleEndian(header[0..], HeaderSize);    // biSize
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], width);         // biWidth
        BinaryPrimitives.WriteInt32LittleEndian(header[8..], height);        // biHeight (> 0: bottom-up)
        BinaryPrimitives.WriteInt16LittleEndian(header[12..], 1);            // biPlanes
        BinaryPrimitives.WriteInt16LittleEndian(header[14..], 24);           // biBitCount
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 0);            // biCompression = BI_RGB
        BinaryPrimitives.WriteInt32LittleEndian(header[20..], imageSize);    // biSizeImage
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], PixelsPerMetre96Dpi);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], PixelsPerMetre96Dpi);
        // biClrUsed, biClrImportant stay 0.

        for (int y = 0; y < height; y++)
        {
            var src = pixels.Slice(y * stride, width * 4);
            var dst = dib.AsSpan(HeaderSize + (height - 1 - y) * rowSize, width * 3);
            for (int x = 0; x < width; x++)
            {
                dst[x * 3] = src[x * 4];         // B
                dst[x * 3 + 1] = src[x * 4 + 1]; // G
                dst[x * 3 + 2] = src[x * 4 + 2]; // R
            }
        }
        return dib;
    }

    /// <summary>Bytes per 24-bit row, padded to a multiple of 4.</summary>
    public static int RowSize(int width) => (width * 3 + 3) & ~3;
}
