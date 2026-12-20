using System;
using System.Linq;
using System.Text;
using CodeBrix.Imaging.Formats.Pbm;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Pbm;

//Every input below is written by hand from the Netpbm format specification (http://netpbm.sourceforge.net/doc/pnm.html):
//ASCII header tokens separated by whitespace, '#' comments in the header, exactly one whitespace byte between the
//maxval (or the height, for P4) and a binary raster, binary samples one byte when maxval < 256 and two bytes
//most-significant byte first otherwise, P4 rows packed 8 pixels per byte with the leftmost pixel in the
//most-significant bit, 1 = black, each row padded to a whole byte.
public class PbmDecoderTests
{
    private static byte[] Pnm(string header, params byte[] raster)
        => Encoding.ASCII.GetBytes(header).Concat(raster).ToArray();

    private static Image<TPixel> Decode<TPixel>(byte[] data)
        where TPixel : unmanaged, IPixel<TPixel>
        => Image.Load<TPixel>(data, new PbmDecoder());

    private static byte[] Gray8Row(Image<L8> image, int y)
        => Enumerable.Range(0, image.Width).Select(x => image[x, y].PackedValue).ToArray();

    // ---- Header / raster boundary (P4, P5, P6) ----

    [Theory]
    [InlineData(0x20)]
    [InlineData(0x23)]
    [InlineData(0x0A)]
    [InlineData(0x09)]
    [InlineData(0x0D)]
    [InlineData(0x21)]
    public void Decode_P6_first_raster_byte_that_looks_like_whitespace_or_comment_is_a_sample(byte first)
    {
        //Arrange
        byte[] data = Pnm("P6\n1 1\n255\n", first, 0x42, 0x53);

        //Act
        using var image = Decode<Rgb24>(data);

        //Assert
        image[0, 0].Should().Be(new Rgb24(first, 0x42, 0x53));
    }

    [Theory]
    [InlineData(0x20)]
    [InlineData(0x23)]
    [InlineData(0x0A)]
    [InlineData(0x09)]
    public void Decode_P5_first_raster_byte_that_looks_like_whitespace_or_comment_is_a_sample(byte first)
    {
        //Arrange
        byte[] data = Pnm("P5\n2 1\n255\n", first, 0x80);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal(first, (byte)0x80);
    }

    [Theory]
    [InlineData(0x20, new byte[] { 255, 255, 0, 255, 255, 255, 255, 255 })]
    [InlineData(0x23, new byte[] { 255, 255, 0, 255, 255, 255, 0, 0 })]
    [InlineData(0x0A, new byte[] { 255, 255, 255, 255, 0, 255, 0, 255 })]
    [InlineData(0x09, new byte[] { 255, 255, 255, 255, 0, 255, 255, 0 })]
    public void Decode_P4_first_raster_byte_that_looks_like_whitespace_or_comment_is_a_sample(byte first, byte[] expectedGray)
    {
        //Arrange
        byte[] data = Pnm("P4\n8 1\n", first);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal(expectedGray);
    }

    [Fact]
    public void Decode_header_comments_and_mixed_whitespace_are_skipped()
    {
        //Arrange
        byte[] data = Pnm("P6 # magic\r\n#full line\n\t1  # width\n  1\n# before maxval\n255\n", 0x23, 0x20, 0x0A);

        //Act
        using var image = Decode<Rgb24>(data);

        //Assert
        image[0, 0].Should().Be(new Rgb24(0x23, 0x20, 0x0A));
    }

    [Fact]
    public void Decode_header_comment_ended_by_carriage_return_is_skipped()
    {
        //Arrange
        byte[] data = Pnm("P5\n#comment\r2 1\n255\n", 0x01, 0x02);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)1, (byte)2);
    }

    [Fact]
    public void Decode_binary_CR_LF_after_maxval_makes_the_LF_the_first_sample()
    {
        //Arrange: the CR is the single whitespace delimiter, so 0x0A is raster data.
        byte[] data = Pnm("P5\n2 1\n255\r\n", 0x07);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)0x0A, (byte)0x07);
    }

    [Fact]
    public void Decode_binary_comment_directly_after_maxval_ends_the_header_at_its_line_end()
    {
        //Arrange: as in the reference Netpbm library, the line feed that closes the comment is the delimiter.
        byte[] data = Pnm("P5\n2 1\n255# comment\n", 0x20, 0x23);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)0x20, (byte)0x23);
    }

    [Fact]
    public void Decode_plain_sample_directly_followed_by_a_comment_is_read()
    {
        //Arrange
        byte[] data = Pnm("P2\n3 1\n255\n12#c 99\n34 # 77\n56");

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)12, (byte)34, (byte)56);
    }

    //Lenient behaviour kept from earlier versions (stricter handling is pending a decision): a stray character where a
    //plain sample should start reads as 0, other P1 digits read as black, and a stray character directly after a number
    //is ignored.
    [Theory]
    [InlineData("P1\n2 1\n0 2\n", new byte[] { 255, 0 })]
    [InlineData("P1\n2 1\n0 x\n", new byte[] { 255, 255 })]
    [InlineData("P1\n3 1\n1x0 1\n", new byte[] { 0, 255, 0 })]
    [InlineData("P2\n2 1\n255\n1 x\n", new byte[] { 1, 0 })]
    [InlineData("P2\n3 1\n255\n12x 5 7", new byte[] { 12, 5, 7 })]
    [InlineData("P2\n2x1\n255\n1 2\n", new byte[] { 1, 2 })]
    public void Decode_plain_raster_with_a_stray_character_decodes_leniently(string file, byte[] expectedGray)
    {
        //Arrange
        byte[] data = Encoding.ASCII.GetBytes(file);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal(expectedGray);
    }

    [Fact]
    public void Decode_P3_stray_character_reads_as_a_zero_sample()
    {
        //Arrange
        byte[] data = Encoding.ASCII.GetBytes("P3\n1 1\n255\n1 - 3\n");

        //Act
        using var image = Decode<Rgb24>(data);

        //Assert
        image[0, 0].Should().Be(new Rgb24(1, 0, 3));
    }

    [Fact]
    public void Decode_P4_row_padding_bits_are_ignored_and_each_row_starts_on_a_new_byte()
    {
        //Arrange: width 9 -> 2 bytes per row. Row 0: x=0,2,4,6,8 black; row 1: x=1,3,5,7 black.
        // Padding bits are set to 1 on purpose; they must not leak into the next row.
        byte[] data = Pnm("P4\n9 2\n", 0xAA, 0xFF, 0x55, 0x7F);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)0, (byte)255, (byte)0, (byte)255, (byte)0, (byte)255, (byte)0, (byte)255, (byte)0);
        Gray8Row(image, 1).Should().Equal((byte)255, (byte)0, (byte)255, (byte)0, (byte)255, (byte)0, (byte)255, (byte)0, (byte)255);
    }

    [Fact]
    public void Decode_P6_truncated_raster_throws_InvalidImageContentException()
    {
        //Arrange: 2x2 needs 12 bytes, only 9 present.
        byte[] data = Pnm("P6\n2 2\n255\n", 1, 2, 3, 4, 5, 6, 7, 8, 9);

        //Act
        Action act = () => Decode<Rgb24>(data).Dispose();

        //Assert
        act.Should().Throw<InvalidImageContentException>();
    }

    [Fact]
    public void Decode_P5_wide_truncated_raster_throws_InvalidImageContentException()
    {
        //Arrange: 2x1 at 16 bits needs 4 bytes, only 3 present.
        byte[] data = Pnm("P5\n2 1\n65535\n", 0x12, 0x34, 0x56);

        //Act
        Action act = () => Decode<L16>(data).Dispose();

        //Assert
        act.Should().Throw<InvalidImageContentException>();
    }

    [Fact]
    public void Decode_P4_truncated_raster_throws_InvalidImageContentException()
    {
        //Arrange: 9x2 needs 4 bytes, only 3 present.
        byte[] data = Pnm("P4\n9 2\n", 0xFF, 0x80, 0xFF);

        //Act
        Action act = () => Decode<L8>(data).Dispose();

        //Assert
        act.Should().Throw<InvalidImageContentException>();
    }

    [Theory]
    [InlineData("P5\n2 1\n255X")]
    [InlineData("P5\n2 1\n255\u0010")]
    public void Decode_binary_non_whitespace_byte_after_maxval_is_consumed_as_the_single_separator(string header)
    {
        //Arrange: lenient behaviour kept from earlier versions (stricter handling is pending a decision); exactly one
        // byte is still consumed, so the raster that follows is read intact.
        byte[] data = Pnm(header, 0x20, 0x0A);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)0x20, (byte)0x0A);
    }

    [Fact]
    public void Decode_P4_non_whitespace_byte_after_height_is_consumed_as_the_single_separator()
    {
        //Arrange
        byte[] data = Pnm("P4\n8 1X", 0x23);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)255, (byte)255, (byte)0, (byte)255, (byte)255, (byte)255, (byte)0, (byte)0);
    }

    [Fact]
    public void Decode_zero_width_throws_InvalidImageContentException()
    {
        //Arrange
        byte[] data = Pnm("P5\n0 1\n255\n");

        //Act
        Action act = () => Decode<L8>(data).Dispose();

        //Assert
        act.Should().Throw<InvalidImageContentException>();
    }

    // ---- 16-bit samples are most-significant byte first ----

    [Fact]
    public void Decode_P6_maxval_65535_reads_samples_most_significant_byte_first()
    {
        //Arrange
        byte[] data = Pnm("P6\n1 1\n65535\n", 0x12, 0x34, 0x56, 0x78, 0x9A, 0xBC);

        //Act
        using var image = Decode<Rgb48>(data);

        //Assert
        image[0, 0].Should().Be(new Rgb48(0x1234, 0x5678, 0x9ABC));
        image[0, 0].R.Should().Be((ushort)4660);
        image[0, 0].G.Should().Be((ushort)22136);
        image[0, 0].B.Should().Be((ushort)39612);
    }

    [Fact]
    public void Decode_P5_maxval_65535_reads_samples_most_significant_byte_first()
    {
        //Arrange
        byte[] data = Pnm("P5\n2 1\n65535\n", 0x12, 0x34, 0xAB, 0xCD);

        //Act
        using var image = Decode<L16>(data);

        //Assert
        image[0, 0].PackedValue.Should().Be((ushort)0x1234);
        image[1, 0].PackedValue.Should().Be((ushort)0xABCD);
    }

    [Fact]
    public void Decode_P6_maxval_65535_first_raster_byte_0x20_is_a_sample()
    {
        //Arrange
        byte[] data = Pnm("P6\n1 1\n65535\n", 0x20, 0x01, 0x23, 0x02, 0x0A, 0x03);

        //Act
        using var image = Decode<Rgb48>(data);

        //Assert
        image[0, 0].Should().Be(new Rgb48(0x2001, 0x2302, 0x0A03));
    }

    // ---- maxval normalization ----

    [Fact]
    public void Decode_P2_maxval_100_scales_samples_to_the_full_8_bit_range_with_nearest_rounding()
    {
        //Arrange: (v * 255 + 50) / 100 -> 0, 3, 128, 255
        byte[] data = Pnm("P2\n4 1\n100\n0 1 50 100\n");

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)0, (byte)3, (byte)128, (byte)255);
    }

    [Fact]
    public void Decode_P2_maxval_100_single_sample_100_is_white()
    {
        //Arrange
        byte[] data = Pnm("P2\n1 1\n100\n100\n");

        //Act
        using var image = Decode<Rgb24>(data);

        //Assert
        image[0, 0].Should().Be(new Rgb24(255, 255, 255));
    }

    [Fact]
    public void Decode_P5_maxval_100_scales_like_P2()
    {
        //Arrange
        byte[] data = Pnm("P5\n4 1\n100\n", 0, 1, 50, 100);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)0, (byte)3, (byte)128, (byte)255);
    }

    [Fact]
    public void Decode_P3_and_P6_maxval_15_scale_each_channel()
    {
        //Arrange: (v * 255 + 7) / 15 -> 15 -> 255, 7 -> 119, 1 -> 17
        byte[] plain = Pnm("P3\n1 1\n15\n15 7 1\n");
        byte[] binary = Pnm("P6\n1 1\n15\n", 15, 7, 1);

        //Act
        using var fromPlain = Decode<Rgb24>(plain);
        using var fromBinary = Decode<Rgb24>(binary);

        //Assert
        fromPlain[0, 0].Should().Be(new Rgb24(255, 119, 17));
        fromBinary[0, 0].Should().Be(new Rgb24(255, 119, 17));
    }

    [Fact]
    public void Decode_maxval_1000_scales_samples_to_the_full_16_bit_range()
    {
        //Arrange: (v * 65535 + 500) / 1000 -> 0, 32768, 65535 ; 500 = 0x01F4, 1000 = 0x03E8
        byte[] plain = Pnm("P2\n3 1\n1000\n0 500 1000\n");
        byte[] binary = Pnm("P5\n3 1\n1000\n", 0x00, 0x00, 0x01, 0xF4, 0x03, 0xE8);

        //Act
        using var fromPlain = Decode<L16>(plain);
        using var fromBinary = Decode<L16>(binary);

        //Assert
        Enumerable.Range(0, 3).Select(x => fromPlain[x, 0].PackedValue).Should().Equal((ushort)0, (ushort)32768, (ushort)65535);
        Enumerable.Range(0, 3).Select(x => fromBinary[x, 0].PackedValue).Should().Equal((ushort)0, (ushort)32768, (ushort)65535);
    }

    [Fact]
    public void Decode_P5_maxval_255_is_an_identity_mapping_for_every_value()
    {
        //Arrange
        byte[] raster = Enumerable.Range(0, 256).Select(v => (byte)v).ToArray();
        byte[] data = Pnm("P5\n256 1\n255\n", raster);

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal(raster);
    }

    [Fact]
    public void Decode_P2_maxval_65535_is_an_identity_mapping()
    {
        //Arrange
        byte[] data = Pnm("P2\n4 1\n65535\n0 1 32768 65535\n");

        //Act
        using var image = Decode<L16>(data);

        //Assert
        Enumerable.Range(0, 4).Select(x => image[x, 0].PackedValue).Should().Equal((ushort)0, (ushort)1, (ushort)32768, (ushort)65535);
    }

    [Fact]
    public void Decode_sample_above_maxval_is_clamped_to_white()
    {
        //Arrange
        byte[] data = Pnm("P2\n2 1\n100\n101 300\n");

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)255, (byte)255);
    }

    [Theory]
    [InlineData("P2\n1 1\n0\n0\n")]
    [InlineData("P5\n1 1\n0\n\0")]
    [InlineData("P3\n1 1\n65536\n1 2 3\n")]
    [InlineData("P6\n1 1\n99999999999\n")]
    public void Decode_maxval_outside_1_to_65535_throws_InvalidImageContentException(string file)
    {
        //Arrange
        byte[] data = Encoding.ASCII.GetBytes(file);

        //Act
        Action act = () => Decode<Rgb24>(data).Dispose();

        //Assert
        act.Should().Throw<InvalidImageContentException>();
    }

    // ---- plain PBM (P1) ----

    [Fact]
    public void Decode_P1_bits_need_no_separating_whitespace()
    {
        //Arrange
        byte[] data = Pnm("P1\n4 2\n0101\n1 0\n 1 0");

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)255, (byte)0, (byte)255, (byte)0);
        Gray8Row(image, 1).Should().Equal((byte)0, (byte)255, (byte)0, (byte)255);
    }

    [Fact]
    public void Decode_P1_last_bit_without_trailing_whitespace_is_read()
    {
        //Arrange
        byte[] data = Pnm("P1\n2 1\n0 1");

        //Act
        using var image = Decode<L8>(data);

        //Assert
        Gray8Row(image, 0).Should().Equal((byte)255, (byte)0);
    }

    // ---- Identify ----

    [Theory]
    [InlineData("P1\n1 1\n1\n", 8)]
    [InlineData("P4\n1 1\n\x80", 8)]
    [InlineData("P2\n1 1\n255\n1\n", 8)]
    [InlineData("P5\n1 1\n100\n\x01", 8)]
    [InlineData("P2\n1 1\n65535\n1\n", 16)]
    [InlineData("P5\n1 1\n256\n\x00\x01", 16)]
    [InlineData("P3\n1 1\n255\n1 2 3\n", 24)]
    [InlineData("P6\n1 1\n255\n\x01\x02\x03", 24)]
    [InlineData("P3\n1 1\n65535\n1 2 3\n", 48)]
    [InlineData("P6\n1 1\n65535\n\x00\x01\x00\x02\x00\x03", 48)]
    public void Identify_reports_bits_for_all_components(string file, int expectedBitsPerPixel)
    {
        //Arrange
        byte[] data = Encoding.Latin1.GetBytes(file);

        //Act
        IImageInfo info = Image.Identify(data);

        //Assert
        info.Should().NotBeNull();
        info.PixelType.BitsPerPixel.Should().Be(expectedBitsPerPixel);
        info.Width.Should().Be(1);
        info.Height.Should().Be(1);
    }
}
