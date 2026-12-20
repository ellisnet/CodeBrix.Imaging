using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//Covers PngDecoder / PngDecoderCore: iCCP profiles, stream origin, text chunk inflation and 16-bit tRNS keys.
//Every PNG here is built byte by byte from the specification by PngTestFile, not by the library's encoder.
public class PngDecoderTests
{
    private static byte[] SrgbProfile() => JxlIccSynthesis.Create(new JxlColorEncoding());

    private static byte[] LinearProfile() => JxlIccSynthesis.Create(new JxlColorEncoding { TransferFunction = 8 });

    private static byte[] TaggedPng(byte[] profile)
        => PngTestFile.Rgb2x2(PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(profile)));

    private static IImageInfo Identify(byte[] png, PngDecoder decoder)
    {
        using var stream = new MemoryStream(png);
        return decoder.Identify(Configuration.Default, stream, TestContext.Current.CancellationToken);
    }

    private static void AssertPixelsOf2x2(Image<Rgba32> image)
    {
        image[0, 0].Should().Be(new Rgba32(255, 0, 0, 255));
        image[1, 0].Should().Be(new Rgba32(0, 255, 0, 255));
        image[0, 1].Should().Be(new Rgba32(0, 0, 255, 255));
        image[1, 1].Should().Be(new Rgba32(10, 20, 30, 255));
    }

    [Fact]
    public void synthesized_test_profiles_are_valid_icc()
    {
        //Arrange, Act and Assert
        new IccProfile(SrgbProfile()).CheckIsValid().Should().BeTrue();
        new IccProfile(LinearProfile()).CheckIsValid().Should().BeTrue();
    }

    [Fact]
    public void Load_reads_the_embedded_iCCP_profile_bytes()
    {
        //Arrange
        byte[] profile = SrgbProfile();

        //Act
        using var image = Image.Load<Rgba32>(TaggedPng(profile));

        //Assert
        image.Metadata.IccProfile.Should().NotBeNull();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_non_generic_reads_the_embedded_iCCP_profile_bytes()
    {
        //Arrange
        byte[] profile = LinearProfile();

        //Act
        using Image image = Image.Load(TaggedPng(profile));

        //Assert
        image.Metadata.IccProfile.Should().NotBeNull();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Fact]
    public void Identify_returns_the_embedded_iCCP_profile()
    {
        //Arrange
        byte[] profile = SrgbProfile();

        //Act
        IImageInfo info = Image.Identify(TaggedPng(profile));

        //Assert
        info.Metadata.IccProfile.Should().NotBeNull();
        info.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Fact]
    public void Load_and_Identify_of_an_untagged_png_have_no_profile()
    {
        //Arrange
        byte[] png = PngTestFile.Rgb2x2();

        //Act
        using var image = Image.Load<Rgba32>(png);
        IImageInfo info = Image.Identify(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void IgnoreMetadata_suppresses_the_iCCP_profile_in_decode_and_identify()
    {
        //Arrange
        byte[] png = TaggedPng(SrgbProfile());
        var decoder = new PngDecoder { IgnoreMetadata = true };

        //Act
        using var image = Image.Load<Rgba32>(png, decoder);
        IImageInfo info = Identify(png, decoder);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_skips_an_iCCP_chunk_with_an_unknown_compression_method()
    {
        //Arrange
        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Iccp("ICC Profile", 1, PngTestFile.Zlib(SrgbProfile())));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_skips_an_iCCP_chunk_with_corrupt_compressed_data()
    {
        //Arrange
        byte[] compressed = PngTestFile.Zlib(SrgbProfile());
        for (int i = 2; i < compressed.Length; i += 3)
        {
            compressed[i] ^= 0x5A;
        }

        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Iccp("ICC Profile", 0, compressed));

        //Act
        using var image = Image.Load<Rgba32>(png);
        IImageInfo info = Image.Identify(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Load_skips_an_iCCP_chunk_with_a_truncated_or_missing_zlib_stream(int keep)
    {
        //Arrange
        byte[] compressed = PngTestFile.Zlib(SrgbProfile()).AsSpan(0, keep).ToArray();
        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Iccp("ICC Profile", 0, compressed));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_skips_an_iCCP_chunk_that_is_not_an_icc_profile()
    {
        //Arrange
        var notAProfile = new byte[300];
        new Random(17).NextBytes(notAProfile);
        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(notAProfile)));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" leading space")]
    [InlineData("trailing space ")]
    [InlineData("eighty-characters-are-one-more-than-the-seventy-nine-byte-keyword-limit-allows-x")]
    public void Load_skips_an_iCCP_chunk_with_an_invalid_profile_name(string keyword)
    {
        //Arrange
        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Iccp(keyword, 0, PngTestFile.Zlib(SrgbProfile())));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_skips_an_iCCP_chunk_without_a_profile_name_terminator()
    {
        //Arrange
        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Chunk("iCCP", Encoding.ASCII.GetBytes("ICC Profile")));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_keeps_only_the_first_iCCP_chunk()
    {
        //Arrange
        byte[] first = SrgbProfile();
        byte[] png = PngTestFile.Rgb2x2(
            PngTestFile.Iccp("first", 0, PngTestFile.Zlib(first)),
            PngTestFile.Iccp("second", 0, PngTestFile.Zlib(LinearProfile())));

        //Act
        using var image = Image.Load<Rgba32>(png);
        IImageInfo info = Image.Identify(png);

        //Assert
        image.Metadata.IccProfile.ToByteArray().Should().Equal(first);
        info.Metadata.IccProfile.ToByteArray().Should().Equal(first);
    }

    [Fact]
    public void Load_ignores_an_iCCP_chunk_after_the_image_data()
    {
        //Arrange
        byte[] png = PngTestFile.Build(
            PngTestFile.Ihdr(2, 2, 8, 2),
            PngTestFile.Idat(new byte[] { 255, 0, 0, 0, 255, 0 }, new byte[] { 0, 0, 255, 10, 20, 30 }),
            PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(SrgbProfile())),
            PngTestFile.Iend());

        //Act
        using var image = Image.Load<Rgba32>(png);
        IImageInfo info = Image.Identify(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_ignores_an_iCCP_chunk_after_the_palette()
    {
        //Arrange
        byte[] png = PngTestFile.Build(
            PngTestFile.Ihdr(2, 1, 8, 3),
            PngTestFile.Chunk("PLTE", new byte[] { 255, 0, 0, 0, 0, 255 }),
            PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(SrgbProfile())),
            PngTestFile.Idat(new byte[] { 0, 1 }),
            PngTestFile.Iend());

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        image[0, 0].Should().Be(new Rgba32(255, 0, 0, 255));
        image[1, 0].Should().Be(new Rgba32(0, 0, 255, 255));
    }

    [Fact]
    public void Load_reads_an_iCCP_chunk_before_the_palette()
    {
        //Arrange
        byte[] profile = SrgbProfile();
        byte[] png = PngTestFile.Build(
            PngTestFile.Ihdr(2, 1, 8, 3),
            PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(profile)),
            PngTestFile.Chunk("PLTE", new byte[] { 255, 0, 0, 0, 0, 255 }),
            PngTestFile.Idat(new byte[] { 0, 1 }),
            PngTestFile.Iend());

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Fact]
    public void Load_skips_an_iCCP_chunk_whose_inflated_size_exceeds_the_limit()
    {
        //Arrange - a valid profile followed by zeros: 50,000,001 inflated bytes in about 50 KB of zlib data
        byte[] profile = SrgbProfile();
        byte[] compressed;
        using (var output = new MemoryStream())
        {
            using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(profile);
                var zeros = new byte[1 << 20];
                long remaining = 50_000_001L - profile.Length;
                while (remaining > 0)
                {
                    int n = (int)Math.Min(zeros.Length, remaining);
                    zlib.Write(zeros, 0, n);
                    remaining -= n;
                }
            }

            compressed = output.ToArray();
        }

        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Iccp("ICC Profile", 0, compressed));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_keeps_a_profile_with_trailing_bytes_after_the_declared_size()
    {
        //Arrange
        byte[] profile = SrgbProfile().Concat(new byte[] { 1, 2, 3, 4, 5 }).ToArray();

        //Act
        using var image = Image.Load<Rgba32>(TaggedPng(profile));

        //Assert
        image.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Fact]
    public void Load_from_a_stream_positioned_after_a_prefix_decodes_the_same_image()
    {
        //Arrange
        byte[] png;
        using (var source = new Image<Rgba64>(5, 3))
        {
            for (int y = 0; y < 3; y++)
            {
                for (int x = 0; x < 5; x++)
                {
                    source[x, y] = new Rgba64((ushort)(x * 9000), (ushort)(y * 20000), 1234, (ushort)(60000 - (x * 100)));
                }
            }

            using var encoded = new MemoryStream();
            source.Save(encoded, new PngEncoder());
            png = encoded.ToArray();
        }

        var prefixed = new byte[37 + png.Length];
        new Random(37).NextBytes(prefixed.AsSpan(0, 37));
        png.CopyTo(prefixed, 37);

        using var control = Image.Load<Rgba64>(png);
        using var untypedStream = new MemoryStream(prefixed) { Position = 37 };
        using var typedStream = new MemoryStream(prefixed) { Position = 37 };

        //Act
        using Image untyped = Image.Load(untypedStream);
        using var typed = Image.Load<Rgba64>(typedStream);

        //Assert
        untyped.Should().BeOfType<Image<Rgba64>>();
        var untypedRgba64 = (Image<Rgba64>)untyped;
        for (int y = 0; y < 3; y++)
        {
            for (int x = 0; x < 5; x++)
            {
                untypedRgba64[x, y].Should().Be(control[x, y]);
                typed[x, y].Should().Be(control[x, y]);
            }
        }
    }

    private static byte[] ZtxtChunk(string keyword, string text)
    {
        byte[] name = Encoding.Latin1.GetBytes(keyword);
        byte[] compressed = PngTestFile.Zlib(Encoding.Latin1.GetBytes(text));
        return PngTestFile.Chunk("zTXt", name.Concat(new byte[] { 0, 0 }).Concat(compressed).ToArray());
    }

    private static byte[] ItxtChunk(string keyword, string text, bool compressed, string language, string translated)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(text);
        using var data = new MemoryStream();
        data.Write(Encoding.Latin1.GetBytes(keyword));
        data.WriteByte(0);
        data.WriteByte(compressed ? (byte)1 : (byte)0);
        data.WriteByte(0);
        data.Write(Encoding.ASCII.GetBytes(language));
        data.WriteByte(0);
        data.Write(Encoding.UTF8.GetBytes(translated));
        data.WriteByte(0);
        data.Write(compressed ? PngTestFile.Zlib(utf8) : utf8);
        return PngTestFile.Chunk("iTXt", data.ToArray());
    }

    [Fact]
    public void Load_reads_a_65536_character_zTXt_title()
    {
        //Arrange
        string title = string.Concat(Enumerable.Repeat("Title-", 11000)).Substring(0, 65536);
        byte[] png = PngTestFile.Rgb2x2(ZtxtChunk("Title", title));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        PngMetadata meta = image.Metadata.GetPngMetadata();
        meta.TextData.Count.Should().Be(1);
        meta.TextData[0].Keyword.Should().Be("Title");
        meta.TextData[0].Value.Should().Be(title);
    }

    [Fact]
    public void Load_reads_a_long_compressed_iTXt_with_multibyte_utf8_across_buffer_boundaries()
    {
        //Arrange - 1, 2, 3 and 4 byte UTF-8 sequences in a repeating pattern of odd byte length
        string title = string.Concat(Enumerable.Repeat("aé日本語😀", 9000));
        byte[] png = PngTestFile.Rgb2x2(
            ItxtChunk("Title", title, compressed: true, "ja", "題名"),
            ItxtChunk("Comment", "short plain 日本語", compressed: false, string.Empty, string.Empty));

        //Act
        using var image = Image.Load<Rgba32>(png);

        //Assert
        PngMetadata meta = image.Metadata.GetPngMetadata();
        meta.TextData.Count.Should().Be(2);
        meta.TextData[0].Should().Be(new PngTextData("Title", title, "ja", "題名"));
        meta.TextData[1].Should().Be(new PngTextData("Comment", "short plain 日本語", string.Empty, string.Empty));
    }

    [Fact]
    public void Load_with_IgnoreMetadata_reads_no_text()
    {
        //Arrange
        byte[] png = PngTestFile.Rgb2x2(ZtxtChunk("Title", new string('t', 5000)), ItxtChunk("Comment", "日本語", true, "ja", string.Empty));

        //Act
        using var image = Image.Load<Rgba32>(png, new PngDecoder { IgnoreMetadata = true });

        //Assert
        image.Metadata.GetPngMetadata().TextData.Count.Should().Be(0);
        AssertPixelsOf2x2(image);
    }

    [Theory]
    [InlineData("zTXt", new byte[] { 0x54, 0x69, 0x74, 0x6C, 0x65, 0 })]
    [InlineData("iTXt", new byte[] { 0x54, 0x69, 0x74, 0x6C, 0x65, 0 })]
    [InlineData("iTXt", new byte[] { 0x54, 0x69, 0x74, 0x6C, 0x65, 0, 0 })]
    [InlineData("iTXt", new byte[] { 0x54, 0x69, 0x74, 0x6C, 0x65, 0, 0, 0, 0x6A, 0x61, 0 })]
    [InlineData("iTXt", new byte[] { 0x54, 0x69, 0x74, 0x6C, 0x65, 0, 0, 0, 0x6A, 0x61, 0, 0x54 })]
    public void Load_skips_a_text_chunk_that_ends_before_its_required_fields(string type, byte[] data)
    {
        //Arrange
        byte[] png = PngTestFile.Rgb2x2(PngTestFile.Chunk(type, data), ZtxtChunk("Comment", "kept"));

        //Act
        using var image = Image.Load<Rgba32>(png);
        IImageInfo info = Image.Identify(png);

        //Assert
        image.Metadata.GetPngMetadata().TextData.Should().Equal(new PngTextData("Comment", "kept", string.Empty, string.Empty));
        info.Metadata.GetPngMetadata().TextData.Count.Should().Be(1);
        AssertPixelsOf2x2(image);
    }

    [Fact]
    public void Load_applies_a_16_bit_grayscale_tRNS_key_in_big_endian_order()
    {
        //Arrange - tRNS gray sample 0x0102; first pixel 0x0102 (transparent), second 0x0201 (opaque)
        byte[] png = PngTestFile.Build(
            PngTestFile.Ihdr(2, 1, 16, 0),
            PngTestFile.Chunk("tRNS", new byte[] { 0x01, 0x02 }),
            PngTestFile.Idat(new byte[] { 0x01, 0x02, 0x02, 0x01 }),
            PngTestFile.Iend());

        //Act
        using var image = Image.Load<La32>(png);
        using Image untyped = Image.Load(png);

        //Assert
        image[0, 0].Should().Be(new La32(0x0102, 0));
        image[1, 0].Should().Be(new La32(0x0201, ushort.MaxValue));
        image.Metadata.GetPngMetadata().TransparentL16.Should().Be(new L16(0x0102));
        untyped.Should().BeOfType<Image<La32>>();
        ((Image<La32>)untyped)[0, 0].A.Should().Be(0);
    }

    [Fact]
    public void Load_applies_a_16_bit_rgb_tRNS_key_in_big_endian_order()
    {
        //Arrange - tRNS RGB samples 0x0102, 0x0304, 0x0506; the second pixel has every sample byte-swapped
        byte[] png = PngTestFile.Build(
            PngTestFile.Ihdr(2, 1, 16, 2),
            PngTestFile.Chunk("tRNS", new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06 }),
            PngTestFile.Idat(new byte[] { 0x01, 0x02, 0x03, 0x04, 0x05, 0x06, 0x02, 0x01, 0x04, 0x03, 0x06, 0x05 }),
            PngTestFile.Iend());

        //Act
        using var image = Image.Load<Rgba64>(png);

        //Assert
        image[0, 0].Should().Be(new Rgba64(0x0102, 0x0304, 0x0506, 0));
        image[1, 0].Should().Be(new Rgba64(0x0201, 0x0403, 0x0605, ushort.MaxValue));
        image.Metadata.GetPngMetadata().TransparentRgb48.Should().Be(new Rgb48(0x0102, 0x0304, 0x0506));
    }
}
