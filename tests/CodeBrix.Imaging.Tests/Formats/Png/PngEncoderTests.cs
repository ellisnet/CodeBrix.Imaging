using System;
using System.Buffers;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//Covers PngEncoder / PngEncoderCore: iCCP output, TransparentColorMode.Clear precision, iTXt optional fields,
//16-bit tRNS byte order and buffer release when a save fails. Chunks are checked with the independent PngTestFile parser.
public class PngEncoderTests
{
    private static byte[] SrgbProfile() => JxlIccSynthesis.Create(new JxlColorEncoding());

    private static byte[] Save(Image image, PngEncoder encoder)
    {
        using var stream = new MemoryStream();
        image.Save(stream, encoder);
        return stream.ToArray();
    }

    private static Image<Rgba32> CreateRgba32(int width, int height)
    {
        var image = new Image<Rgba32>(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                image[x, y] = new Rgba32((byte)(x * 40), (byte)(y * 60), (byte)((x + y) * 20), (byte)(x == 0 ? 0 : 255 - (y * 30)));
            }
        }

        return image;
    }

    [Fact]
    public void Save_writes_an_iCCP_chunk_holding_the_zlib_compressed_profile_before_the_image_data()
    {
        //Arrange
        byte[] profile = SrgbProfile();
        using Image<Rgba32> image = CreateRgba32(5, 4);
        image.Metadata.IccProfile = new IccProfile(profile);

        //Act
        var chunks = PngTestFile.ParseChunks(Save(image, new PngEncoder()));

        //Assert
        string[] types = chunks.Select(c => c.Type).ToArray();
        types.Count(t => t == "iCCP").Should().Be(1);
        types.Contains("sRGB").Should().BeFalse();
        types[0].Should().Be("IHDR");
        Array.IndexOf(types, "iCCP").Should().BeLessThan(Array.IndexOf(types, "IDAT"));
        byte[] data = chunks.Single(c => c.Type == "iCCP").Data;
        int zero = Array.IndexOf(data, (byte)0);
        Encoding.Latin1.GetString(data, 0, zero).Should().Be("ICC Profile");
        data[zero + 1].Should().Be(0);
        PngTestFile.Inflate(data.AsSpan(zero + 2).ToArray()).Should().Equal(profile);
    }

    [Fact]
    public void Save_then_Load_returns_identical_profile_bytes()
    {
        //Arrange
        byte[] profile = SrgbProfile();
        using Image<Rgba32> rgba32 = CreateRgba32(6, 3);
        rgba32.Metadata.IccProfile = new IccProfile(profile);
        using var rgba64 = new Image<Rgba64>(3, 7, new Rgba64(1, 2, 3, 4));
        rgba64.Metadata.IccProfile = new IccProfile(profile);

        //Act
        using var reloaded32 = Image.Load<Rgba32>(Save(rgba32, new PngEncoder()));
        using Image reloaded64 = Image.Load(Save(rgba64, new PngEncoder { InterlaceMethod = PngInterlaceMode.Adam7 }));

        //Assert
        reloaded32.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
        reloaded64.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Fact]
    public void Save_of_a_palette_image_writes_iCCP_before_PLTE()
    {
        //Arrange
        byte[] profile = SrgbProfile();
        using Image<Rgba32> image = CreateRgba32(5, 4);
        image.Metadata.IccProfile = new IccProfile(profile);

        //Act
        byte[] png = Save(image, new PngEncoder { ColorType = PngColorType.Palette });
        var chunks = PngTestFile.ParseChunks(png);
        using var reloaded = Image.Load<Rgba32>(png);

        //Assert
        string[] types = chunks.Select(c => c.Type).ToArray();
        Array.IndexOf(types, "iCCP").Should().BeGreaterThan(0);
        Array.IndexOf(types, "iCCP").Should().BeLessThan(Array.IndexOf(types, "PLTE"));
        reloaded.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Fact]
    public void Save_without_a_profile_writes_no_iCCP_chunk()
    {
        //Arrange
        using Image<Rgba32> image = CreateRgba32(5, 4);

        //Act
        var chunks = PngTestFile.ParseChunks(Save(image, new PngEncoder()));

        //Assert
        chunks.Any(c => c.Type == "iCCP").Should().BeFalse();
    }

    [Fact]
    public void Save_with_IgnoreMetadata_or_ExcludeAll_writes_no_iCCP_chunk()
    {
        //Arrange
        using Image<Rgba32> image = CreateRgba32(5, 4);
        image.Metadata.IccProfile = new IccProfile(SrgbProfile());

        //Act
        var ignored = PngTestFile.ParseChunks(Save(image, new PngEncoder { IgnoreMetadata = true }));
        var excluded = PngTestFile.ParseChunks(Save(image, new PngEncoder { ChunkFilter = PngChunkFilter.ExcludeAll }));

        //Assert
        ignored.Any(c => c.Type == "iCCP").Should().BeFalse();
        excluded.Any(c => c.Type == "iCCP").Should().BeFalse();
    }

    [Fact]
    public void Save_with_every_named_chunk_filter_still_writes_the_iCCP_chunk()
    {
        //Arrange
        using Image<Rgba32> image = CreateRgba32(5, 4);
        image.Metadata.IccProfile = new IccProfile(SrgbProfile());
        PngChunkFilter named = PngChunkFilter.ExcludePhysicalChunk | PngChunkFilter.ExcludeGammaChunk
            | PngChunkFilter.ExcludeExifChunk | PngChunkFilter.ExcludeTextChunks;

        //Act
        var chunks = PngTestFile.ParseChunks(Save(image, new PngEncoder { ChunkFilter = named }));

        //Assert
        chunks.Select(c => c.Type).Should().Equal("IHDR", "iCCP", "IDAT", "IEND");
    }

    [Fact]
    public void Save_with_an_empty_profile_writes_no_iCCP_chunk()
    {
        //Arrange
        using Image<Rgba32> image = CreateRgba32(5, 4);
        image.Metadata.IccProfile = new IccProfile(Array.Empty<byte>());

        //Act
        var chunks = PngTestFile.ParseChunks(Save(image, new PngEncoder()));

        //Assert
        chunks.Any(c => c.Type == "iCCP").Should().BeFalse();
    }

    private static readonly ushort[] AlphaValues = { 0, 1, 128, 129, 65535 };

    private static Image<Rgba64> CreateAlphaRow()
    {
        var image = new Image<Rgba64>(AlphaValues.Length, 1);
        for (int x = 0; x < AlphaValues.Length; x++)
        {
            image[x, 0] = new Rgba64(55555, 33333, 11111, AlphaValues[x]);
        }

        return image;
    }

    [Theory]
    [InlineData(PngTransparentColorMode.Preserve)]
    [InlineData(PngTransparentColorMode.Clear)]
    public void Save_16_bit_rgba_clears_only_pixels_whose_alpha_is_zero(PngTransparentColorMode mode)
    {
        //Arrange
        using Image<Rgba64> image = CreateAlphaRow();
        var encoder = new PngEncoder
        {
            ColorType = PngColorType.RgbWithAlpha,
            BitDepth = PngBitDepth.Bit16,
            TransparentColorMode = mode,
        };

        //Act
        using var reloaded = Image.Load<Rgba64>(Save(image, encoder));

        //Assert
        for (int x = 0; x < AlphaValues.Length; x++)
        {
            Rgba64 expected = mode == PngTransparentColorMode.Clear && AlphaValues[x] == 0
                ? new Rgba64(0, 0, 0, 0)
                : new Rgba64(55555, 33333, 11111, AlphaValues[x]);
            reloaded[x, 0].Should().Be(expected);
        }
    }

    [Fact]
    public void Save_16_bit_grayscale_alpha_with_Clear_keeps_alpha_one()
    {
        //Arrange
        using var image = new Image<La32>(2, 1);
        image[0, 0] = new La32(40000, 0);
        image[1, 0] = new La32(40000, 1);
        var encoder = new PngEncoder { TransparentColorMode = PngTransparentColorMode.Clear };

        //Act
        using var reloaded = Image.Load<La32>(Save(image, encoder));

        //Assert
        reloaded[0, 0].Should().Be(new La32(0, 0));
        reloaded[1, 0].Should().Be(new La32(40000, 1));
    }

    [Fact]
    public void Save_8_bit_rgba_with_Clear_clears_pixels_whose_written_alpha_is_zero()
    {
        //Arrange - with 8-bit output, alpha 128 of 65535 is written as 0 and alpha 129 as 1
        using Image<Rgba64> image = CreateAlphaRow();
        var encoder = new PngEncoder
        {
            ColorType = PngColorType.RgbWithAlpha,
            BitDepth = PngBitDepth.Bit8,
            TransparentColorMode = PngTransparentColorMode.Clear,
        };

        //Act
        using var reloaded = Image.Load<Rgba32>(Save(image, encoder));

        //Assert
        reloaded[0, 0].Should().Be(new Rgba32(0, 0, 0, 0));
        reloaded[1, 0].Should().Be(new Rgba32(0, 0, 0, 0));
        reloaded[2, 0].Should().Be(new Rgba32(0, 0, 0, 0));
        reloaded[3, 0].A.Should().Be(1);
        reloaded[3, 0].R.Should().NotBe(0);
        reloaded[4, 0].Should().Be(new Rgba32(216, 130, 43, 255));
    }

    [Theory]
    [InlineData(null, null, 1024)]
    [InlineData(null, null, 0)]
    [InlineData("", "", 1024)]
    [InlineData("", "", 0)]
    [InlineData("ja", "題名", 1024)]
    [InlineData("ja", "題名", 0)]
    [InlineData(null, "題名", 1024)]
    [InlineData("ja", null, 0)]
    public void Save_international_text_treats_missing_optional_fields_as_empty(string language, string translated, int threshold)
    {
        //Arrange
        using Image<Rgba32> image = CreateRgba32(2, 2);
        image.Metadata.GetPngMetadata().TextData.Add(new PngTextData("Title", "日本語", language, translated));

        //Act
        byte[] png = Save(image, new PngEncoder { TextCompressionThreshold = threshold });
        using var reloaded = Image.Load<Rgba32>(png);

        //Assert
        PngTestFile.ParseChunks(png).Count(c => c.Type == "iTXt").Should().Be(1);
        reloaded.Metadata.GetPngMetadata().TextData.Should().Equal(new PngTextData("Title", "日本語", language ?? string.Empty, translated ?? string.Empty));
    }

    [Fact]
    public void Save_writes_a_16_bit_grayscale_tRNS_key_in_big_endian_order()
    {
        //Arrange
        using var image = new Image<L16>(2, 1);
        image[0, 0] = new L16(0x0102);
        image[1, 0] = new L16(0x0201);
        PngMetadata meta = image.Metadata.GetPngMetadata();
        meta.ColorType = PngColorType.Grayscale;
        meta.BitDepth = PngBitDepth.Bit16;
        meta.HasTransparency = true;
        meta.TransparentL16 = new L16(0x0102);

        //Act
        byte[] png = Save(image, new PngEncoder());
        using var reloaded = Image.Load<La32>(png);

        //Assert
        PngTestFile.ParseChunks(png).Single(c => c.Type == "tRNS").Data.Should().Equal(new byte[] { 0x01, 0x02 });
        reloaded[0, 0].A.Should().Be(0);
        reloaded[1, 0].A.Should().Be(ushort.MaxValue);
    }

    [Fact]
    public void Save_writes_a_16_bit_rgb_tRNS_key_in_big_endian_order()
    {
        //Arrange
        using var image = new Image<Rgb48>(1, 1);
        PngMetadata meta = image.Metadata.GetPngMetadata();
        meta.ColorType = PngColorType.Rgb;
        meta.BitDepth = PngBitDepth.Bit16;
        meta.HasTransparency = true;
        meta.TransparentRgb48 = new Rgb48(0x0102, 0x0304, 0x0506);

        //Act
        byte[] png = Save(image, new PngEncoder());

        //Assert
        PngTestFile.ParseChunks(png).Single(c => c.Type == "tRNS").Data.Should().Equal(new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 });
    }

    [Theory]
    [InlineData(PngColorType.RgbWithAlpha)]
    [InlineData(PngColorType.Palette)]
    public void Save_that_fails_while_writing_with_Clear_releases_every_buffer(PngColorType colorType)
    {
        //Arrange
        var allocator = new TrackingAllocator();
        Configuration configuration = Configuration.Default.Clone();
        configuration.MemoryAllocator = allocator;
        using var image = new Image<Rgba32>(configuration, 9, 7, new Rgba32(10, 20, 30, 0));
        image[3, 3] = new Rgba32(200, 100, 50, 255);
        int outstandingBefore = allocator.Outstanding;
        var encoder = new PngEncoder { ColorType = colorType, TransparentColorMode = PngTransparentColorMode.Clear };

        //Act
        Action act = () => image.Save(new FailingStream(), encoder);

        //Assert
        act.Should().Throw<IOException>();
        allocator.Outstanding.Should().Be(outstandingBefore);
        allocator.Allocations.Should().BeGreaterThan(0);
    }

    //Writable, but every write fails, as a full disk or a closed network connection would
    private sealed class FailingStream : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new IOException("Write failed.");

        public override void Write(ReadOnlySpan<byte> buffer) => throw new IOException("Write failed.");
    }

    //Counts outstanding allocation owners made through this configuration only, so parallel tests cannot interfere
    private sealed class TrackingAllocator : MemoryAllocator
    {
        internal int Outstanding;
        internal int Allocations;

        protected internal override int GetBufferCapacityInBytes() => 1 << 24;

        public override IMemoryOwner<T> Allocate<T>(int length, AllocationOptions options = AllocationOptions.None)
        {
            Interlocked.Increment(ref this.Outstanding);
            Interlocked.Increment(ref this.Allocations);
            return new Owner<T>(this, new T[length]);
        }

        private sealed class Owner<T>(TrackingAllocator allocator, T[] array) : IMemoryOwner<T>
        {
            private T[] buffer = array;

            public Memory<T> Memory => this.buffer ?? throw new ObjectDisposedException(nameof(Owner<T>));

            public void Dispose()
            {
                if (Interlocked.Exchange(ref this.buffer, null) == null)
                {
                    return;
                }

                Interlocked.Decrement(ref allocator.Outstanding);
            }
        }
    }
}
