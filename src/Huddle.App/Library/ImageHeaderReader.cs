using System.Buffers.Binary;

namespace Agency.Huddle.App.Library;

/// <summary>
/// Reads the pixel size of a PNG, JPEG, GIF or WebP image from the first bytes of its file, without decoding it.
/// The format is told apart by <see cref="LibraryFileKinds.ImageContentType"/>, the one place Library files are sniffed.
/// A truncated, corrupt or unknown head gives <see langword="null"/>; nothing here throws on bad bytes.
/// </summary>
internal static class ImageHeaderReader
{
    /// <summary>The most bytes of a file that <see cref="Read"/> needs: a JPEG may carry a large EXIF segment before its frame header.</summary>
    internal const int MaxHeadBytes = 64 * 1024;

    /// <summary>The largest side accepted; anything above is treated as a corrupt header.</summary>
    private const int MaxSide = 100_000;

    /// <summary>The size of the image whose first bytes are <paramref name="head"/>, or <see langword="null"/> when it cannot be told.</summary>
    /// <param name="head">The first bytes of the file, up to <see cref="MaxHeadBytes"/>.</param>
    internal static ImageSize? Read(ReadOnlySpan<byte> head)
    {
        (int width, int height) = LibraryFileKinds.ImageContentType(head) switch
        {
            "image/png" => ImageHeaderReader.ReadPng(head),
            "image/jpeg" => ImageHeaderReader.ReadJpeg(head),
            "image/gif" => ImageHeaderReader.ReadGif(head),
            "image/webp" => ImageHeaderReader.ReadWebP(head),
            _ => (0, 0),
        };

        return width is > 0 and <= MaxSide && height is > 0 and <= MaxSide ? new ImageSize(width, height) : null;
    }

    /// <summary>The IHDR size of a PNG; the signature is already checked.</summary>
    /// <param name="head">The file head.</param>
    private static (int Width, int Height) ReadPng(ReadOnlySpan<byte> head)
    {
        // 8 signature bytes, 4 chunk length, "IHDR", then width and height as big-endian 32-bit integers.
        if (head.Length < 24 || !head.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            return (0, 0);
        }

        uint width = BinaryPrimitives.ReadUInt32BigEndian(head[16..]);
        uint height = BinaryPrimitives.ReadUInt32BigEndian(head[20..]);
        return width > MaxSide || height > MaxSide ? (0, 0) : ((int)width, (int)height);
    }

    /// <summary>The logical screen size of a GIF; the signature is already checked.</summary>
    /// <param name="head">The file head.</param>
    private static (int Width, int Height) ReadGif(ReadOnlySpan<byte> head) =>
        head.Length < 10
            ? (0, 0)
            : (BinaryPrimitives.ReadUInt16LittleEndian(head[6..]), BinaryPrimitives.ReadUInt16LittleEndian(head[8..]));

    /// <summary>
    /// The size from a JPEG's first start-of-frame segment, found by hopping segment to segment from the start of
    /// image marker. Stops at the start of scan, since no frame header follows it.
    /// </summary>
    /// <param name="head">The file head.</param>
    private static (int Width, int Height) ReadJpeg(ReadOnlySpan<byte> head)
    {
        int position = 2;
        while (position + 4 <= head.Length)
        {
            if (head[position] != 0xFF)
            {
                return (0, 0);
            }

            byte marker = head[position + 1];
            if (marker == 0xFF)
            {
                // A fill byte before the real marker.
                position++;
                continue;
            }

            if (marker is 0x01 or (>= 0xD0 and <= 0xD8))
            {
                // Markers with no length: TEM, RSTn, SOI.
                position += 2;
                continue;
            }

            if (marker is 0xD9 or 0xDA)
            {
                return (0, 0);
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(head[(position + 2)..]);
            if (ImageHeaderReader.IsStartOfFrame(marker))
            {
                // Segment: marker(2) length(2) precision(1) height(2) width(2).
                return position + 9 <= head.Length
                    ? (BinaryPrimitives.ReadUInt16BigEndian(head[(position + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(head[(position + 5)..]))
                    : (0, 0);
            }

            if (length < 2)
            {
                return (0, 0);
            }

            position += 2 + length;
        }

        return (0, 0);
    }

    /// <summary>Whether <paramref name="marker"/> starts a frame: SOF0-SOF15 without DHT (C4), JPG (C8) and DAC (CC).</summary>
    /// <param name="marker">The byte after the 0xFF.</param>
    private static bool IsStartOfFrame(byte marker) => marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC);

    /// <summary>The size of a WebP from its first chunk: lossy (<c>VP8 </c>), lossless (<c>VP8L</c>) or extended (<c>VP8X</c>).</summary>
    /// <param name="head">The file head; the RIFF and WEBP tags are already checked.</param>
    private static (int Width, int Height) ReadWebP(ReadOnlySpan<byte> head)
    {
        if (head.Length < 16)
        {
            return (0, 0);
        }

        ReadOnlySpan<byte> chunk = head.Slice(12, 4);
        if (chunk.SequenceEqual("VP8 "u8))
        {
            // Chunk header (8), frame tag (3), start code 9D 01 2A, then 14-bit width and height in 16-bit fields.
            return head.Length >= 30 && head[23] == 0x9D && head[24] == 0x01 && head[25] == 0x2A
                ? (BinaryPrimitives.ReadUInt16LittleEndian(head[26..]) & 0x3FFF, BinaryPrimitives.ReadUInt16LittleEndian(head[28..]) & 0x3FFF)
                : (0, 0);
        }

        if (chunk.SequenceEqual("VP8L"u8))
        {
            // Signature byte 0x2F, then 14 bits of width-1 and 14 bits of height-1.
            if (head.Length < 25 || head[20] != 0x2F)
            {
                return (0, 0);
            }

            uint packed = BinaryPrimitives.ReadUInt32LittleEndian(head[21..]);
            return ((int)(packed & 0x3FFF) + 1, (int)((packed >> 14) & 0x3FFF) + 1);
        }

        if (chunk.SequenceEqual("VP8X"u8) && head.Length >= 30)
        {
            // Canvas width-1 and height-1 as 24-bit little-endian integers.
            int width = (head[24] | (head[25] << 8) | (head[26] << 16)) + 1;
            int height = (head[27] | (head[28] << 8) | (head[29] << 16)) + 1;
            return (width, height);
        }

        return (0, 0);
    }
}
