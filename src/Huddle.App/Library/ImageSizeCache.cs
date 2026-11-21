using System.Buffers;
using System.Collections.Concurrent;

namespace Agency.Huddle.App.Library;

/// <summary>
/// Remembers whether an image file exists and its pixel size, so that rendering a Message again (a streaming draft re-renders
/// every settled Message on each token) does not touch the disk again. An entry is keyed by the full path and answers without
/// any disk access for <see cref="Ttl"/> after it was checked; after that one stat finds out whether the file changed (length
/// and last-write time), and only a changed file is read. A file deleted or created is therefore noticed within
/// <see cref="Ttl"/>. A file is read in two steps: its first <see cref="FirstReadBytes"/> are enough for a PNG, GIF or WebP, and
/// only a JPEG whose frame header lies further in is read on, up to <see cref="ImageHeaderReader.MaxHeadBytes"/>.
/// </summary>
/// <param name="timeProvider">The clock the time to live is measured on; <see cref="TimeProvider.System"/> when <see langword="null"/>.</param>
/// <param name="openRead">Opens a file for reading its head; a plain unbuffered read-only <see cref="FileStream"/> when <see langword="null"/>.</param>
internal sealed class ImageSizeCache(TimeProvider? timeProvider = null, Func<string, Stream>? openRead = null)
{
    /// <summary>How long an answer is served without touching the disk.</summary>
    internal static readonly TimeSpan Ttl = TimeSpan.FromSeconds(2);

    /// <summary>How many bytes the first read takes: the size of a PNG, GIF or WebP is within the first 30.</summary>
    internal const int FirstReadBytes = 64;

    /// <summary>The most files remembered; the cache starts over when it is full, which keeps it small without bookkeeping.</summary>
    private const int Capacity = 2048;

    private readonly ConcurrentDictionary<string, Entry> entries = new(StringComparer.Ordinal);
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;
    private readonly Func<string, Stream> openRead = openRead ?? ImageSizeCache.OpenFile;

    /// <summary>What the cache knows about one path.</summary>
    /// <param name="Exists">Whether a file or folder is at the path.</param>
    /// <param name="Size">The size of the image, or <see langword="null"/> when the path is missing, not a file, unreadable or not a PNG, JPEG, GIF or WebP.</param>
    internal readonly record struct Probe(bool Exists, ImageSize? Size);

    /// <summary>Whether something exists at <paramref name="fullPath"/>, and the image size when it is an image file.</summary>
    /// <param name="fullPath">The absolute path of the file.</param>
    internal Probe Look(string fullPath)
    {
        long now = this.clock.GetTimestamp();
        Entry? known = this.entries.GetValueOrDefault(fullPath);
        if (known is not null && this.clock.GetElapsedTime(known.CheckedAt, now) < ImageSizeCache.Ttl)
        {
            return known.Result;
        }

        FileInfo info = new(fullPath);
        if (!info.Exists)
        {
            // A folder (or nothing) at the path: never opened, so a folder named like an image is harmless.
            return this.Remember(fullPath, new Entry(new Probe(Directory.Exists(fullPath), null), -1, 0, now));
        }

        long length = info.Length;
        long ticks = info.LastWriteTimeUtc.Ticks;
        if (known is not null && known.Length == length && known.Ticks == ticks)
        {
            return this.Remember(fullPath, known with { CheckedAt = now });
        }

        // An empty file cannot be an image, and a named pipe or a device (which can block a read forever) reports length 0 or a device
        // attribute, so neither is ever opened.
        if (length == 0 || (info.Attributes & FileAttributes.Device) != 0)
        {
            return this.Remember(fullPath, new Entry(new Probe(true, null), length, ticks, now));
        }

        return this.TryReadHeader(fullPath, out ImageSize? size)
            ? this.Remember(fullPath, new Entry(new Probe(true, size), length, ticks, now))
            : new Probe(true, null);
    }

    /// <summary>Stores <paramref name="entry"/>, starting the cache over when it is full, and returns its answer.</summary>
    /// <param name="fullPath">The absolute path of the file.</param>
    /// <param name="entry">What was found.</param>
    private Probe Remember(string fullPath, Entry entry)
    {
        if (this.entries.Count >= Capacity)
        {
            this.entries.Clear();
        }

        this.entries[fullPath] = entry;
        return entry.Result;
    }

    /// <summary>Opens <paramref name="fullPath"/> for reading without buffering, so a read of 64 bytes asks the disk for 64 bytes.</summary>
    /// <param name="fullPath">The absolute path of the file.</param>
    private static FileStream OpenFile(string fullPath) =>
        new(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);

    /// <summary>Reads the head of <paramref name="fullPath"/> and sniffs its size; <see langword="false"/> when the file could not be read at all.</summary>
    /// <param name="fullPath">The absolute path of the file.</param>
    /// <param name="size">The sniffed size, or <see langword="null"/> when the bytes are not a known image.</param>
    private bool TryReadHeader(string fullPath, out ImageSize? size)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(ImageHeaderReader.MaxHeadBytes);
        try
        {
            using Stream stream = this.openRead(fullPath);
            int total = ImageSizeCache.Fill(stream, buffer, ImageSizeCache.FirstReadBytes);
            size = ImageHeaderReader.Read(buffer.AsSpan(0, total));
            if (size is null && total == ImageSizeCache.FirstReadBytes && LibraryFileKinds.ImageContentType(buffer.AsSpan(0, total)) is "image/jpeg")
            {
                // A JPEG may carry a large EXIF segment before its frame header: read on, up to the cap.
                total += ImageSizeCache.Fill(stream, buffer.AsSpan(total), ImageHeaderReader.MaxHeadBytes - total);
                size = ImageHeaderReader.Read(buffer.AsSpan(0, total));
            }

            return true;
        }
        catch (IOException)
        {
            // The file vanished or is locked: no size now, and nothing cached, so a later render tries again.
            size = null;
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            // Unreadable by this process: same as above.
            size = null;
            return false;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Reads up to <paramref name="count"/> bytes into <paramref name="buffer"/>, stopping early at the end of the stream.</summary>
    /// <param name="stream">The stream to read.</param>
    /// <param name="buffer">Where the bytes go.</param>
    /// <param name="count">The most bytes to read.</param>
    private static int Fill(Stream stream, Span<byte> buffer, int count)
    {
        int total = 0;
        int read;
        while (total < count && (read = stream.Read(buffer.Slice(total, count - total))) > 0)
        {
            total += read;
        }

        return total;
    }

    /// <summary>One remembered answer and the file state it was read at.</summary>
    /// <param name="Result">What the cache answers for the path.</param>
    /// <param name="Length">The file length when read, or -1 for a path that is not a file.</param>
    /// <param name="Ticks">The file's last-write time, in UTC ticks, when read.</param>
    /// <param name="CheckedAt">The clock's timestamp when the path was last looked at.</param>
    private sealed record Entry(Probe Result, long Length, long Ticks, long CheckedAt);
}
