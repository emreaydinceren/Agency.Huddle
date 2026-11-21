using Agency.Huddle.App.Library;
using Agency.Huddle.Tests.Factories;
using Microsoft.Extensions.Time.Testing;

namespace Agency.Huddle.Tests.Library;

/// <summary>Pins the width and height read from an image file's header bytes, and the resolver filling <see cref="LibraryReference.Size"/> from them (chat images, task 3).</summary>
public sealed class ImageHeaderReaderTests
{
    /// <summary>A PNG signature followed by an IHDR chunk of the given size.</summary>
    private static byte[] Png(int width, int height)
    {
        List<byte> bytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R'];
        bytes.AddRange(ImageHeaderReaderTests.BigEndian32(width));
        bytes.AddRange(ImageHeaderReaderTests.BigEndian32(height));
        bytes.AddRange([8, 6, 0, 0, 0]);
        return [.. bytes];
    }

    /// <summary>A big-endian 32-bit integer.</summary>
    private static byte[] BigEndian32(int value) => [(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value];

    /// <summary>A JPEG with an APP0 and a comment segment before a baseline SOF0 of the given size.</summary>
    private static byte[] Jpeg(int width, int height, byte sofMarker = 0xC0)
    {
        List<byte> bytes = [0xFF, 0xD8];
        bytes.AddRange([0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1, 0, 0, 1, 0, 1, 0, 0]);
        bytes.AddRange([0xFF, 0xFE, 0x00, 0x06, (byte)'h', (byte)'i', (byte)'!', (byte)'!']);
        bytes.AddRange([0xFF, sofMarker, 0x00, 0x0B, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 1, 1, 0x11, 0]);
        bytes.AddRange([0xFF, 0xDA, 0x00, 0x02]);
        return [.. bytes];
    }

    /// <summary>A GIF89a with the given logical screen size.</summary>
    private static byte[] Gif(int width, int height) =>
        [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8), 0, 0, 0];

    /// <summary>A RIFF/WEBP container holding <paramref name="chunk"/> (four-character id then payload).</summary>
    private static byte[] WebP(byte[] chunk) =>
        [(byte)'R', (byte)'I', (byte)'F', (byte)'F', (byte)(chunk.Length + 4), 0, 0, 0, (byte)'W', (byte)'E', (byte)'B', (byte)'P', .. chunk];

    /// <summary>A lossy <c>VP8 </c> chunk of the given size.</summary>
    private static byte[] WebPLossy(int width, int height) =>
        ImageHeaderReaderTests.WebP([(byte)'V', (byte)'P', (byte)'8', (byte)' ', 20, 0, 0, 0, 0x10, 0x02, 0x00, 0x9D, 0x01, 0x2A, (byte)width, (byte)(width >> 8), (byte)height, (byte)(height >> 8)]);

    /// <summary>A lossless <c>VP8L</c> chunk of the given size.</summary>
    private static byte[] WebPLossless(int width, int height)
    {
        uint packed = (uint)(width - 1) | ((uint)(height - 1) << 14);
        return ImageHeaderReaderTests.WebP([(byte)'V', (byte)'P', (byte)'8', (byte)'L', 10, 0, 0, 0, 0x2F, (byte)packed, (byte)(packed >> 8), (byte)(packed >> 16), (byte)(packed >> 24), 0]);
    }

    /// <summary>An extended <c>VP8X</c> chunk with the given canvas size.</summary>
    private static byte[] WebPExtended(int width, int height) =>
        ImageHeaderReaderTests.WebP([(byte)'V', (byte)'P', (byte)'8', (byte)'X', 10, 0, 0, 0, 0, 0, 0, 0, (byte)(width - 1), (byte)((width - 1) >> 8), (byte)((width - 1) >> 16), (byte)(height - 1), (byte)((height - 1) >> 8), (byte)((height - 1) >> 16)]);

    /// <summary>A PNG header gives its width and height.</summary>
    [Fact]
    public void Read_Png_GivesSize() =>
        Assert.Equal(new ImageSize(1920, 1080), ImageHeaderReader.Read(ImageHeaderReaderTests.Png(1920, 1080)));

    /// <summary>A JPEG whose APP0 and comment segments come before the SOF still gives its size.</summary>
    [Fact]
    public void Read_JpegWithSegmentsBeforeSof_GivesSize() =>
        Assert.Equal(new ImageSize(640, 480), ImageHeaderReader.Read(ImageHeaderReaderTests.Jpeg(640, 480)));

    /// <summary>A progressive JPEG (SOF2) gives its size, and the DHT marker (0xC4) is not mistaken for a SOF.</summary>
    [Fact]
    public void Read_ProgressiveJpeg_GivesSize()
    {
        byte[] jpeg = ImageHeaderReaderTests.Jpeg(300, 200, sofMarker: 0xC2);

        Assert.Equal(new ImageSize(300, 200), ImageHeaderReader.Read(jpeg));
        Assert.Null(ImageHeaderReader.Read(ImageHeaderReaderTests.Jpeg(300, 200, sofMarker: 0xC4)));
    }

    /// <summary>A GIF header gives its logical screen size.</summary>
    [Fact]
    public void Read_Gif_GivesSize() =>
        Assert.Equal(new ImageSize(320, 240), ImageHeaderReader.Read(ImageHeaderReaderTests.Gif(320, 240)));

    /// <summary>A lossy WebP gives its size.</summary>
    [Fact]
    public void Read_WebPLossy_GivesSize() =>
        Assert.Equal(new ImageSize(1024, 768), ImageHeaderReader.Read(ImageHeaderReaderTests.WebPLossy(1024, 768)));

    /// <summary>A lossless WebP gives its size.</summary>
    [Fact]
    public void Read_WebPLossless_GivesSize() =>
        Assert.Equal(new ImageSize(500, 333), ImageHeaderReader.Read(ImageHeaderReaderTests.WebPLossless(500, 333)));

    /// <summary>An extended WebP gives its canvas size.</summary>
    [Fact]
    public void Read_WebPExtended_GivesSize() =>
        Assert.Equal(new ImageSize(4000, 3000), ImageHeaderReader.Read(ImageHeaderReaderTests.WebPExtended(4000, 3000)));

    /// <summary>Every format cut off at every length gives no size or the right size, and never throws.</summary>
    /// <param name="format">Which sample to truncate.</param>
    [Theory]
    [InlineData("png")]
    [InlineData("jpeg")]
    [InlineData("gif")]
    [InlineData("webp-lossy")]
    [InlineData("webp-lossless")]
    [InlineData("webp-extended")]
    public void Read_Truncated_NeverThrows(string format)
    {
        byte[] full = format switch
        {
            "png" => ImageHeaderReaderTests.Png(10, 20),
            "jpeg" => ImageHeaderReaderTests.Jpeg(10, 20),
            "gif" => ImageHeaderReaderTests.Gif(10, 20),
            "webp-lossy" => ImageHeaderReaderTests.WebPLossy(10, 20),
            "webp-lossless" => ImageHeaderReaderTests.WebPLossless(10, 20),
            _ => ImageHeaderReaderTests.WebPExtended(10, 20),
        };

        for (int length = 0; length < full.Length; length++)
        {
            ImageSize? size = ImageHeaderReader.Read(full.AsSpan(0, length));
            Assert.True(size is null || size == new ImageSize(10, 20));
        }

        Assert.Equal(new ImageSize(10, 20), ImageHeaderReader.Read(full));
        Assert.Null(ImageHeaderReader.Read(full.AsSpan(0, 8)));
    }

    /// <summary>Text, an empty span and a PNG with a zero width all give no size.</summary>
    [Fact]
    public void Read_GarbageOrZero_Null()
    {
        Assert.Null(ImageHeaderReader.Read("this is not an image at all"u8));
        Assert.Null(ImageHeaderReader.Read([]));
        Assert.Null(ImageHeaderReader.Read(ImageHeaderReaderTests.Png(0, 5)));
        Assert.Null(ImageHeaderReader.Read(ImageHeaderReaderTests.Png(int.MaxValue, 5)));
    }

    /// <summary>A resolved existing image carries its sniffed size, a corrupt one carries none, and a Markdown note carries none.</summary>
    [Fact]
    public void ResolvePath_ExistingImage_CarriesSize()
    {
        using LibraryFileServiceFixture fixture = LibraryFileServiceFixture.Build();
        LibraryPath team = fixture.ResolveTeams("Marketing");
        Directory.CreateDirectory(team.FullPath);
        string good = Path.Combine(team.FullPath, "good.png");
        string corrupt = Path.Combine(team.FullPath, "corrupt.png");
        string note = Path.Combine(team.FullPath, "plan.md");
        File.WriteAllBytes(good, ImageHeaderReaderTests.Png(800, 600));
        File.WriteAllBytes(corrupt, [0x89, 0x50, 0x4E]);
        File.WriteAllText(note, "body");
        LibraryReferenceResolver resolver = new(fixture.Resolver, fixture.Index, TestOptions.Create(opts => opts.Library = new LibraryOptions { Enabled = true }));

        Assert.Equal(new ImageSize(800, 600), resolver.ResolvePath(good)?.Size);
        LibraryReference? corruptReference = resolver.ResolvePath(corrupt);
        Assert.True(corruptReference is { Exists: true, Size: null });
        Assert.True(resolver.ResolvePath(note) is { Exists: true, Size: null });
    }

    /// <summary>A JPEG with APP1 (EXIF) segments of <paramref name="exifBytes"/> bytes in all before the frame header, so it lies beyond the first 64 bytes.</summary>
    private static byte[] JpegWithLargeExif(int width, int height, int exifBytes)
    {
        List<byte> bytes = [0xFF, 0xD8];
        for (int left = exifBytes; left > 0; left -= 30_000)
        {
            int payload = Math.Min(left, 30_000);
            int length = payload + 2;
            bytes.AddRange([0xFF, 0xE1, (byte)(length >> 8), (byte)length]);
            bytes.AddRange(new byte[payload]);
        }

        bytes.AddRange([0xFF, 0xC0, 0x00, 0x0B, 8, (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width, 1, 1, 0x11, 0]);
        bytes.AddRange([0xFF, 0xDA, 0x00, 0x02]);
        return [.. bytes];
    }

    /// <summary>Opens files for a cache and counts how many files it opened and how many bytes it asked them for.</summary>
    private sealed class Counter
    {
        /// <summary>How many files were opened.</summary>
        internal int Opens { get; private set; }

        /// <summary>How many bytes the reads returned in all: what was read of the file.</summary>
        internal int BytesRead { get; set; }

        /// <summary>Opens <paramref name="path"/> and counts the open and every read of it.</summary>
        /// <param name="path">The file to open.</param>
        internal CountingStream Open(string path)
        {
            this.Opens++;
            return new CountingStream(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), this);
        }
    }

    /// <summary>A read-only stream that adds the size of every read it is asked for to a <see cref="Counter"/>.</summary>
    /// <param name="inner">The real stream.</param>
    /// <param name="counter">Where the sizes are added.</param>
    private sealed class CountingStream(Stream inner, Counter counter) : Stream
    {
        /// <inheritdoc/>
        public override bool CanRead => true;

        /// <inheritdoc/>
        public override bool CanSeek => false;

        /// <inheritdoc/>
        public override bool CanWrite => false;

        /// <inheritdoc/>
        public override long Length => inner.Length;

        /// <inheritdoc/>
        public override long Position
        {
            get => inner.Position;
            set => throw new NotSupportedException();
        }

        /// <inheritdoc/>
        public override int Read(byte[] buffer, int offset, int count)
        {
            int read = inner.Read(buffer, offset, count);
            counter.BytesRead += read;
            return read;
        }

        /// <inheritdoc/>
        public override int Read(Span<byte> buffer)
        {
            int read = inner.Read(buffer);
            counter.BytesRead += read;
            return read;
        }

        /// <inheritdoc/>
        public override void Flush()
        {
        }

        /// <inheritdoc/>
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void SetLength(long value) => throw new NotSupportedException();

        /// <inheritdoc/>
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        /// <inheritdoc/>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    /// <summary>A PNG is sized from one read of at most 64 bytes of its file, not 64 KiB (F6).</summary>
    [Fact]
    public void SizeCache_Png_ReadsAtMost64Bytes()
    {
        using TempDataDir temp = new();
        string path = Path.Combine(temp.Path, "a.png");
        File.WriteAllBytes(path, [.. ImageHeaderReaderTests.Png(10, 20), .. new byte[100_000]]);
        Counter counter = new();
        ImageSizeCache cache = new(openRead: counter.Open);

        Assert.Equal(new ImageSize(10, 20), cache.Look(path).Size);

        Assert.Equal(1, counter.Opens);
        Assert.True(counter.BytesRead <= ImageSizeCache.FirstReadBytes, $"read {counter.BytesRead} bytes");
    }

    /// <summary>A JPEG whose frame header lies beyond the first 64 bytes is still sized, by reading on, and never past 64 KiB (F6).</summary>
    [Fact]
    public void SizeCache_JpegWithLargeExif_IsStillSized()
    {
        using TempDataDir temp = new();
        string path = Path.Combine(temp.Path, "a.jpg");
        File.WriteAllBytes(path, ImageHeaderReaderTests.JpegWithLargeExif(640, 480, 5000));
        Counter counter = new();
        ImageSizeCache cache = new(openRead: counter.Open);

        Assert.Equal(new ImageSize(640, 480), cache.Look(path).Size);

        Assert.True(counter.BytesRead > ImageSizeCache.FirstReadBytes);
        Assert.True(counter.BytesRead <= ImageHeaderReader.MaxHeadBytes);
    }

    /// <summary>A JPEG whose frame header lies beyond 64 KiB gets no size, and the file is not read past that cap (F6).</summary>
    [Fact]
    public void SizeCache_JpegWithFrameBeyondCap_HasNoSize()
    {
        using TempDataDir temp = new();
        string path = Path.Combine(temp.Path, "a.jpg");
        File.WriteAllBytes(path, ImageHeaderReaderTests.JpegWithLargeExif(640, 480, 70_000));
        Counter counter = new();
        ImageSizeCache cache = new(openRead: counter.Open);

        ImageSizeCache.Probe probe = cache.Look(path);

        Assert.True(probe.Exists);
        Assert.Null(probe.Size);
        Assert.Equal(ImageHeaderReader.MaxHeadBytes, counter.BytesRead);
    }

    /// <summary>Within the time to live the cache answers without the disk, so a file deleted meanwhile is still reported; after it, the deletion is noticed (F6).</summary>
    [Fact]
    public void SizeCache_AnswersFromMemoryWithinTtl_AndNoticesDeletionAfterIt()
    {
        using TempDataDir temp = new();
        string path = Path.Combine(temp.Path, "a.png");
        File.WriteAllBytes(path, ImageHeaderReaderTests.Png(10, 20));
        Counter counter = new();
        FakeTimeProvider clock = new();
        ImageSizeCache cache = new(clock, counter.Open);

        Assert.Equal(new ImageSize(10, 20), cache.Look(path).Size);
        File.Delete(path);
        clock.Advance(TimeSpan.FromSeconds(1));
        ImageSizeCache.Probe within = cache.Look(path);
        clock.Advance(TimeSpan.FromSeconds(2));
        ImageSizeCache.Probe after = cache.Look(path);

        Assert.True(within.Exists);
        Assert.Equal(new ImageSize(10, 20), within.Size);
        Assert.False(after.Exists);
        Assert.Null(after.Size);
        Assert.Equal(1, counter.Opens);
    }

    /// <summary>A file created after a miss is found once the time to live has passed (F6).</summary>
    [Fact]
    public void SizeCache_FileCreatedAfterMiss_FoundAfterTtl()
    {
        using TempDataDir temp = new();
        string path = Path.Combine(temp.Path, "later.png");
        FakeTimeProvider clock = new();
        ImageSizeCache cache = new(clock);

        Assert.False(cache.Look(path).Exists);
        File.WriteAllBytes(path, ImageHeaderReaderTests.Png(7, 9));
        Assert.False(cache.Look(path).Exists);
        clock.Advance(ImageSizeCache.Ttl + TimeSpan.FromMilliseconds(1));

        Assert.Equal(new ImageSize(7, 9), cache.Look(path).Size);
    }

    /// <summary>After the time to live an unchanged file is stat-ed but not read again, and a changed one is read afresh (F6).</summary>
    [Fact]
    public void SizeCache_AfterTtl_ReadsAgainOnlyWhenFileChanges()
    {
        using TempDataDir temp = new();
        string path = Path.Combine(temp.Path, "a.png");
        File.WriteAllBytes(path, ImageHeaderReaderTests.Png(10, 20));
        Counter counter = new();
        FakeTimeProvider clock = new();
        ImageSizeCache cache = new(clock, counter.Open);

        Assert.Equal(new ImageSize(10, 20), cache.Look(path).Size);
        clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(new ImageSize(10, 20), cache.Look(path).Size);
        Assert.Equal(1, counter.Opens);

        File.WriteAllBytes(path, [.. ImageHeaderReaderTests.Png(30, 40), 0, 0, 0, 0]);
        clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(new ImageSize(30, 40), cache.Look(path).Size);
        Assert.Equal(2, counter.Opens);
    }

    /// <summary>A zero-length file (which is also what a named pipe reports) and a folder named like an image are never opened (F7).</summary>
    [Fact]
    public void SizeCache_EmptyFileAndFolder_AreNeverOpened()
    {
        using TempDataDir temp = new();
        string empty = Path.Combine(temp.Path, "shot.png");
        string folder = Path.Combine(temp.Path, "x.png");
        File.WriteAllBytes(empty, []);
        Directory.CreateDirectory(folder);
        Counter counter = new();
        ImageSizeCache cache = new(openRead: counter.Open);

        ImageSizeCache.Probe emptyProbe = cache.Look(empty);
        ImageSizeCache.Probe folderProbe = cache.Look(folder);

        Assert.True(emptyProbe.Exists);
        Assert.Null(emptyProbe.Size);
        Assert.True(folderProbe.Exists);
        Assert.Null(folderProbe.Size);
        Assert.Equal(0, counter.Opens);
    }

    /// <summary>Crafted JPEG segments never throw: a segment of length 0 or 1, a run of fill bytes, and a frame header cut off all give no size or the right one.</summary>
    [Fact]
    public void Read_CraftedJpegSegments_NeverThrow()
    {
        Assert.Null(ImageHeaderReader.Read([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x0B, 8, 0, 20, 0, 10, 1, 1, 0x11, 0]));
        Assert.Null(ImageHeaderReader.Read([0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x01, 0xFF, 0xC0, 0x00, 0x0B, 8, 0, 20, 0, 10, 1, 1, 0x11, 0]));
        byte[] fill = [0xFF, 0xD8, .. Enumerable.Repeat((byte)0xFF, 500), 0xC0, 0x00, 0x0B, 8, 0, 20, 0, 10, 1, 1, 0x11, 0];
        Assert.Equal(new ImageSize(10, 20), ImageHeaderReader.Read(fill));
        Assert.Null(ImageHeaderReader.Read([0xFF, 0xD8, 0xFF, 0xC0, 0x00, 0x0B, 8, 0, 20]));
        Assert.Null(ImageHeaderReader.Read([0xFF, 0xD8, 0xFF, 0xE0, 0xFF, 0xFF]));
    }
}
