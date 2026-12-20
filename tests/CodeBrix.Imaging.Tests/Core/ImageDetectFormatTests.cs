using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Processing;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Core;

//Covers Image.DetectFormat and Image.DetectFormatAsync (Image.Decode.cs, Image.FromStream.cs):
//detection reads from the caller's origin, judges eligibility on the bytes actually available,
//and the asynchronous form reads only the header instead of buffering the whole stream.
public class ImageDetectFormatTests
{
    private const int PrefixLength = 16;

    //A first byte that no built-in detector accepts, followed by zeros.
    private const byte CustomMarker = 0xEE;

    private static byte[] EncodePng()
    {
        using var image = new Image<Rgba32>(4, 3, new Rgba32(1, 2, 3, 255));
        using var stream = new MemoryStream();
        image.Save(stream, new PngEncoder());
        return stream.ToArray();
    }

    private static byte[] WithPrefix(byte[] payload, int prefixLength = PrefixLength)
    {
        var bytes = new byte[prefixLength + payload.Length];
        for (int i = 0; i < prefixLength; i++)
        {
            bytes[i] = (byte)(0x40 + i);
        }

        payload.CopyTo(bytes, prefixLength);
        return bytes;
    }

    private static byte[] PaddedPng(int totalLength)
    {
        byte[] png = EncodePng();
        var bytes = new byte[totalLength];
        png.CopyTo(bytes, 0);
        return bytes;
    }

    private static byte[] CustomPayload(int length)
    {
        var bytes = new byte[length];
        bytes[0] = CustomMarker;
        return bytes;
    }

    // ---- synchronous detection ----

    [Fact]
    public void DetectFormat_judges_a_short_remainder_on_its_own_bytes()
    {
        //Arrange
        byte[] jpegStart = [0xFF, 0xD8];
        using var shortAlone = new MemoryStream(jpegStart);
        using var shortAfterPrefix = new MemoryStream(WithPrefix(jpegStart));
        shortAfterPrefix.Position = PrefixLength;

        //Act
        IImageFormat alone = Image.DetectFormat(shortAlone);
        IImageFormat afterPrefix = Image.DetectFormat(shortAfterPrefix);

        //Assert
        alone.Should().BeNull();
        afterPrefix.Should().BeNull();
        shortAfterPrefix.Position.Should().Be(PrefixLength);
    }

    [Fact]
    public void DetectFormat_reads_from_the_current_position_and_restores_it()
    {
        //Arrange
        using var stream = new MemoryStream(WithPrefix(EncodePng()));
        stream.Position = PrefixLength;

        //Act
        IImageFormat format = Image.DetectFormat(stream);

        //Assert
        format.Should().BeSameAs(PngFormat.Instance);
        stream.Position.Should().Be(PrefixLength);
    }

    [Fact]
    public void DetectFormat_works_with_a_stream_that_returns_one_byte_per_read()
    {
        //Arrange
        using var stream = new TrickleStream(WithPrefix(EncodePng()), seekable: true);
        stream.Position = PrefixLength;

        //Act
        IImageFormat format = Image.DetectFormat(stream);

        //Assert
        format.Should().BeSameAs(PngFormat.Instance);
        stream.Position.Should().Be(PrefixLength);
    }

    [Fact]
    public void DetectFormat_gives_detectors_only_the_bytes_that_were_read()
    {
        //Arrange
        Configuration configuration = Configuration.Default.Clone();
        var recorder = new RecordingDetector(headerSize: 4, matchFirstByte: 0x40);
        configuration.ImageFormatsManager.AddImageFormatDetector(recorder);
        using var tooShort = new MemoryStream([0x00, 0x00, 0x40, 0x41, 0x42]);
        tooShort.Position = 2;
        using var longEnough = new MemoryStream([0x00, 0x00, 0x40, 0x41, 0x42, 0x43, 0x44]);
        longEnough.Position = 2;

        //Act
        IImageFormat shortResult = Image.DetectFormat(configuration, tooShort);
        int callsAfterShort = recorder.HeaderLengths.Count;
        IImageFormat longResult = Image.DetectFormat(configuration, longEnough);

        //Assert
        shortResult.Should().BeNull();
        callsAfterShort.Should().Be(0);
        longResult.Should().BeSameAs(RecordingDetector.Format);
        recorder.HeaderLengths.Should().Equal(5);
    }

    [Fact]
    public void DetectFormat_honours_a_custom_detector_header_size()
    {
        //Arrange
        Configuration configuration = Configuration.Default.Clone();
        var largeHeader = new RecordingDetector(headerSize: 700, matchFirstByte: CustomMarker);
        configuration.ImageFormatsManager.AddImageFormatDetector(largeHeader);
        using var longEnough = new MemoryStream(CustomPayload(1000));
        using var tooShort = new MemoryStream(CustomPayload(600));
        using var png = new MemoryStream(EncodePng());

        //Act
        IImageFormat longFormat = Image.DetectFormat(configuration, longEnough);
        int headerLength = largeHeader.HeaderLengths[0];
        IImageFormat shortFormat = Image.DetectFormat(configuration, tooShort);
        IImageFormat pngFormat = Image.DetectFormat(configuration, png);

        //Assert
        longFormat.Should().BeSameAs(RecordingDetector.Format);
        headerLength.Should().Be(700);
        shortFormat.Should().BeNull();
        largeHeader.HeaderLengths.Count.Should().Be(1);
        pngFormat.Should().BeSameAs(PngFormat.Instance);
    }

    // ---- asynchronous detection ----

    [Fact]
    public async Task DetectFormatAsync_on_a_large_seekable_stream_reads_only_the_header()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        using var stream = new CountingStream(PaddedPng(1024 * 1024), seekable: true);

        //Act
        IImageFormat format = await Image.DetectFormatAsync(configuration, stream, TestContext.Current.CancellationToken);

        //Assert
        format.Should().BeSameAs(PngFormat.Instance);
        stream.BytesRead.Should().BeLessThanOrEqualTo(configuration.MaxHeaderSize);
        stream.Position.Should().Be(stream.Length);
        allocator.TotalAllocations.Should().Be(0);
    }

    [Fact]
    public async Task DetectFormatAsync_on_a_large_forward_only_stream_drains_without_buffering()
    {
        //Arrange
        Configuration configuration = CountingMemoryAllocator.CreateConfiguration(out CountingMemoryAllocator allocator);
        byte[] bytes = PaddedPng(1024 * 1024);
        using var stream = new CountingStream(bytes, seekable: false);

        //Act
        IImageFormat format = await Image.DetectFormatAsync(configuration, stream, TestContext.Current.CancellationToken);

        //Assert
        format.Should().BeSameAs(PngFormat.Instance);
        stream.BytesRead.Should().Be(bytes.Length);
        stream.SynchronousReads.Should().Be(0);
        allocator.TotalAllocations.Should().Be(0);
    }

    [Fact]
    public async Task DetectFormatAsync_with_read_origin_current_reads_from_the_current_position()
    {
        //Arrange
        Configuration configuration = Configuration.Default.Clone();
        configuration.ReadOrigin = ReadOrigin.Current;
        using var stream = new MemoryStream(WithPrefix(EncodePng()));
        stream.Position = PrefixLength;

        //Act
        IImageFormat format = await Image.DetectFormatAsync(configuration, stream, TestContext.Current.CancellationToken);

        //Assert
        format.Should().BeSameAs(PngFormat.Instance);
    }

    [Fact]
    public async Task DetectFormatAsync_with_read_origin_begin_reads_from_the_start()
    {
        //Arrange
        Configuration configuration = Configuration.Default.Clone();
        configuration.ReadOrigin = ReadOrigin.Begin;
        byte[] png = EncodePng();
        using var stream = new MemoryStream(png);
        stream.Position = 20;

        //Act
        IImageFormat format = await Image.DetectFormatAsync(configuration, stream, TestContext.Current.CancellationToken);

        //Assert
        format.Should().BeSameAs(PngFormat.Instance);
        stream.Position.Should().Be(png.Length);
    }

    [Fact]
    public async Task DetectFormatAsync_judges_a_short_remainder_on_its_own_bytes()
    {
        //Arrange
        using var stream = new MemoryStream(WithPrefix([0xFF, 0xD8]));
        stream.Position = PrefixLength;

        //Act
        IImageFormat format = await Image.DetectFormatAsync(stream, TestContext.Current.CancellationToken);

        //Assert
        format.Should().BeNull();
    }

    [Fact]
    public async Task DetectFormatAsync_works_with_a_forward_only_stream_that_returns_one_byte_per_read()
    {
        //Arrange
        using var stream = new TrickleStream(EncodePng(), seekable: false);

        //Act
        IImageFormat format = await Image.DetectFormatAsync(stream, TestContext.Current.CancellationToken);

        //Assert
        format.Should().BeSameAs(PngFormat.Instance);
    }

    [Fact]
    public async Task DetectFormatAsync_with_a_canceled_token_throws()
    {
        //Arrange
        using var stream = new MemoryStream(EncodePng());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        //Act
        Func<Task> act = () => Image.DetectFormatAsync(stream, cancellation.Token);

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task DetectFormatAsync_with_a_custom_detector_uses_its_header_size()
    {
        //Arrange
        Configuration configuration = Configuration.Default.Clone();
        var largeHeader = new RecordingDetector(headerSize: 700, matchFirstByte: CustomMarker);
        configuration.ImageFormatsManager.AddImageFormatDetector(largeHeader);
        using var stream = new CountingStream(CustomPayload(4096), seekable: false);

        //Act
        IImageFormat format = await Image.DetectFormatAsync(configuration, stream, TestContext.Current.CancellationToken);

        //Assert
        format.Should().BeSameAs(RecordingDetector.Format);
        largeHeader.HeaderLengths[0].Should().Be(700);
        stream.BytesRead.Should().Be(4096);
    }

    private sealed class TestFormat : IImageFormat
    {
        public string Name => "RecordingTestFormat";

        public string DefaultMimeType => "image/x-recording-test";

        public IEnumerable<string> MimeTypes => [this.DefaultMimeType];

        public IEnumerable<string> FileExtensions => ["rectest"];

        public string DefaultFileExtension => "rectest";
    }

    //A detector that matches when the first byte has a given value, recording each header length it is shown.
    private sealed class RecordingDetector : IImageFormatDetector
    {
        public static readonly IImageFormat Format = new TestFormat();

        private readonly byte matchFirstByte;

        public RecordingDetector(int headerSize, byte matchFirstByte)
        {
            this.HeaderSize = headerSize;
            this.matchFirstByte = matchFirstByte;
        }

        public int HeaderSize { get; }

        public List<int> HeaderLengths { get; } = [];

        public IImageFormat DetectFormat(ReadOnlySpan<byte> header)
        {
            this.HeaderLengths.Add(header.Length);
            return header.Length >= this.HeaderSize && header[0] == this.matchFirstByte ? Format : null;
        }
    }

    //A read-only stream over a byte array that counts the bytes it hands out.
    private class CountingStream : Stream
    {
        private readonly byte[] data;
        private readonly bool seekable;
        private long position;

        public CountingStream(byte[] data, bool seekable)
        {
            this.data = data;
            this.seekable = seekable;
        }

        public long BytesRead { get; private set; }

        public int SynchronousReads { get; private set; }

        public override bool CanRead => true;

        public override bool CanSeek => this.seekable;

        public override bool CanWrite => false;

        public override long Length => this.seekable ? this.data.Length : throw new NotSupportedException();

        public override long Position
        {
            get => this.seekable ? this.position : throw new NotSupportedException();
            set
            {
                if (!this.seekable)
                {
                    throw new NotSupportedException();
                }

                this.position = value;
            }
        }

        protected virtual int MaxPerRead => int.MaxValue;

        public override int Read(byte[] buffer, int offset, int count)
        {
            this.SynchronousReads++;
            return this.ReadCore(buffer.AsSpan(offset, count));
        }

        public override int Read(Span<byte> buffer)
        {
            this.SynchronousReads++;
            return this.ReadCore(buffer);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new ValueTask<int>(this.ReadCore(buffer.Span));
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            => this.ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override long Seek(long offset, SeekOrigin origin)
        {
            if (!this.seekable)
            {
                throw new NotSupportedException();
            }

            this.position = origin switch
            {
                SeekOrigin.Begin => offset,
                SeekOrigin.Current => this.position + offset,
                _ => this.data.Length + offset
            };
            return this.position;
        }

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private int ReadCore(Span<byte> buffer)
        {
            long available = Math.Max(0, this.data.Length - this.position);
            int n = (int)Math.Min(Math.Min(available, buffer.Length), this.MaxPerRead);
            this.data.AsSpan((int)this.position, n).CopyTo(buffer);
            this.position += n;
            this.BytesRead += n;
            return n;
        }
    }

    //Returns at most one byte per read call.
    private sealed class TrickleStream : CountingStream
    {
        public TrickleStream(byte[] data, bool seekable)
            : base(data, seekable)
        {
        }

        protected override int MaxPerRead => 1;
    }
}
