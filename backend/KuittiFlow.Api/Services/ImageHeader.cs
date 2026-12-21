using System.Buffers.Binary;

namespace KuittiFlow.Api.Services;

internal static class ImageHeader
{
    // Inspect the buffered form file before sending it to the native decoder.
    // Tesseract still has to decode the image and may reject invalid content.
    public static bool IsSupported(Stream image, string mediaType)
    {
        if (image.Length < 24)
            return false;

        Span<byte> header = stackalloc byte[24];
        image.ReadExactly(header);
        if (mediaType.Equals("image/png", StringComparison.OrdinalIgnoreCase))
        {
            ReadOnlySpan<byte> prefix = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
            return header.StartsWith(prefix) && Fits(
                BinaryPrimitives.ReadUInt32BigEndian(header[16..]),
                BinaryPrimitives.ReadUInt32BigEndian(header[20..]));
        }

        if (!mediaType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
            || header[0] != 0xff || header[1] != 0xd8)
            return false;

        // Skip length-prefixed JPEG metadata until a supported frame header.
        image.Position = 2;
        while (image.Position + 4 <= image.Length && image.ReadByte() == 0xff)
        {
            int marker = image.ReadByte();
            if (marker is 0xda or 0xd9)
                return false;

            image.ReadExactly(header[..2]);
            int length = BinaryPrimitives.ReadUInt16BigEndian(header);
            if (length < 2 || image.Position + length - 2 > image.Length)
                return false;
            if (marker is 0xc0 or 0xc1 or 0xc2)
            {
                if (length < 11)
                    return false;
                image.ReadExactly(header[..5]);
                return Fits(BinaryPrimitives.ReadUInt16BigEndian(header[3..]),
                    BinaryPrimitives.ReadUInt16BigEndian(header[1..]));
            }
            image.Position += length - 2;
        }
        return false;
    }

    private static bool Fits(uint width, uint height) =>
        width > 0 && height > 0 && (ulong)width * height <= 32_000_000;
}
