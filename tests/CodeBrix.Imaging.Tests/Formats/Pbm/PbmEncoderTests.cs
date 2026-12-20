using System.IO;
using System.Linq;
using System.Text;
using CodeBrix.Imaging.Formats.Pbm;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Pbm;

//Expected bytes below are written by hand from the Netpbm format specification (http://netpbm.sourceforge.net/doc/pnm.html),
//not produced by this library: binary samples are one byte when maxval < 256 and two bytes most-significant byte first
//otherwise, P4 rows are packed 8 pixels per byte with the leftmost pixel in the most-significant bit, 1 = black, each row
//padded to a whole byte with zero bits, and no line of a plain (P1/P2/P3) file is longer than 70 characters.
public class PbmEncoderTests
{
    private static byte[] Pnm(string header, params byte[] raster)
        => Encoding.ASCII.GetBytes(header).Concat(raster).ToArray();

    private static byte[] Encode<TPixel>(Image<TPixel> image, PbmEncoding encoding, PbmColorType colorType, PbmComponentType componentType)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var encoder = new PbmEncoder { Encoding = encoding, ColorType = colorType, ComponentType = componentType };
        using var stream = new MemoryStream();
        image.Save(stream, encoder);
        return stream.ToArray();
    }

    private static Image<L8> BlackAndWhite(int width, int height, System.Func<int, int, bool> isBlack)
    {
        var image = new Image<L8>(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                image[x, y] = new L8(isBlack(x, y) ? (byte)0 : (byte)255);
            }
        }

        return image;
    }

    // ---- P4 ----

    [Fact]
    public void Encode_P4_3x2_all_black_writes_one_padded_byte_per_row()
    {
        //Arrange
        using var image = BlackAndWhite(3, 2, (x, y) => true);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.BlackAndWhite, PbmComponentType.Bit);

        //Assert
        bytes.Should().Equal(0x50, 0x34, 0x0A, 0x33, 0x20, 0x32, 0x0A, 0xE0, 0xE0);
    }

    [Theory]
    [InlineData(1, new byte[] { 0x80, 0x80 })]
    [InlineData(7, new byte[] { 0xFE, 0xFE })]
    [InlineData(8, new byte[] { 0xFF, 0xFF })]
    [InlineData(9, new byte[] { 0xFF, 0x80, 0xFF, 0x80 })]
    [InlineData(17, new byte[] { 0xFF, 0xFF, 0x80, 0xFF, 0xFF, 0x80 })]
    public void Encode_P4_all_black_rows_are_padded_with_zero_bits(int width, byte[] expectedRaster)
    {
        //Arrange
        using var image = BlackAndWhite(width, 2, (x, y) => true);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.BlackAndWhite, PbmComponentType.Bit);

        //Assert
        bytes.Should().Equal(Pnm($"P4\n{width} 2\n", expectedRaster));
    }

    [Theory]
    [InlineData(1, new byte[] { 0x80, 0x00, 0x80 })]
    [InlineData(7, new byte[] { 0xAA, 0x54, 0xAA })]
    [InlineData(8, new byte[] { 0xAA, 0x55, 0xAA })]
    [InlineData(9, new byte[] { 0xAA, 0x80, 0x55, 0x00, 0xAA, 0x80 })]
    [InlineData(17, new byte[] { 0xAA, 0xAA, 0x80, 0x55, 0x55, 0x00, 0xAA, 0xAA, 0x80 })]
    public void Encode_P4_checkerboard_rows_start_on_a_new_byte(int width, byte[] expectedRaster)
    {
        //Arrange: pixel is black where (x + y) is even.
        using var image = BlackAndWhite(width, 3, (x, y) => ((x + y) & 1) == 0);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.BlackAndWhite, PbmComponentType.Bit);

        //Assert
        bytes.Should().Equal(Pnm($"P4\n{width} 3\n", expectedRaster));
    }

    [Fact]
    public void Encode_P4_mixed_pattern_matches_reference_bytes()
    {
        //Arrange: width 10, row 0 black at x = 0, 3, 9; row 1 all white; row 2 black at x = 7, 8.
        using var image = BlackAndWhite(10, 3, (x, y) => (y == 0 && (x == 0 || x == 3 || x == 9)) || (y == 2 && (x == 7 || x == 8)));

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.BlackAndWhite, PbmComponentType.Bit);

        //Assert
        bytes.Should().Equal(Pnm("P4\n10 3\n", 0x90, 0x40, 0x00, 0x00, 0x01, 0x80));
    }

    // ---- P5 / P6 ----

    [Fact]
    public void Encode_P5_byte_writes_samples_verbatim()
    {
        //Arrange
        using var image = new Image<L8>(3, 1);
        image[0, 0] = new L8(0x00);
        image[1, 0] = new L8(0x20);
        image[2, 0] = new L8(0xFF);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.Grayscale, PbmComponentType.Byte);

        //Assert
        bytes.Should().Equal(Pnm("P5\n3 1\n255\n", 0x00, 0x20, 0xFF));
    }

    [Fact]
    public void Encode_P5_short_writes_samples_most_significant_byte_first()
    {
        //Arrange
        using var image = new Image<L16>(2, 1);
        image[0, 0] = new L16(0x1234);
        image[1, 0] = new L16(0xABCD);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.Grayscale, PbmComponentType.Short);

        //Assert
        bytes.Should().Equal(Pnm("P5\n2 1\n65535\n", 0x12, 0x34, 0xAB, 0xCD));
    }

    [Fact]
    public void Encode_P6_short_writes_samples_most_significant_byte_first()
    {
        //Arrange
        using var image = new Image<Rgb48>(1, 1);
        image[0, 0] = new Rgb48(4660, 22136, 39612);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.Rgb, PbmComponentType.Short);

        //Assert
        bytes.Should().Equal(Pnm("P6\n1 1\n65535\n", 0x12, 0x34, 0x56, 0x78, 0x9A, 0xBC));
    }

    [Fact]
    public void Encode_P6_byte_writes_samples_in_RGB_order()
    {
        //Arrange
        using var image = new Image<Rgb24>(2, 1);
        image[0, 0] = new Rgb24(1, 2, 3);
        image[1, 0] = new Rgb24(0x20, 0x23, 0x0A);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Binary, PbmColorType.Rgb, PbmComponentType.Byte);

        //Assert
        bytes.Should().Equal(Pnm("P6\n2 1\n255\n", 1, 2, 3, 0x20, 0x23, 0x0A));
    }

    // ---- plain encodings ----

    [Fact]
    public void Encode_P1_matches_reference_text()
    {
        //Arrange
        using var image = BlackAndWhite(3, 2, (x, y) => ((x + y) & 1) == 0);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Plain, PbmColorType.BlackAndWhite, PbmComponentType.Bit);

        //Assert
        bytes.Should().Equal(Pnm("P1\n3 2\n1 0 1\n0 1 0\n "));
    }

    [Fact]
    public void Encode_P2_matches_reference_text()
    {
        //Arrange
        using var image = new Image<L8>(3, 1);
        image[0, 0] = new L8(0);
        image[1, 0] = new L8(7);
        image[2, 0] = new L8(255);

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Plain, PbmColorType.Grayscale, PbmComponentType.Byte);

        //Assert
        bytes.Should().Equal(Pnm("P2\n3 1\n255\n0 7 255\n "));
    }

    [Fact]
    public void Encode_P2_wraps_lines_at_70_characters()
    {
        //Arrange: "255" tokens with single spaces: 17 tokens = 67 characters, an 18th would make 71.
        using var image = new Image<L8>(30, 1);
        for (int x = 0; x < 30; x++)
        {
            image[x, 0] = new L8(255);
        }

        string line1 = string.Join(" ", Enumerable.Repeat("255", 17));
        string line2 = string.Join(" ", Enumerable.Repeat("255", 13));

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Plain, PbmColorType.Grayscale, PbmComponentType.Byte);

        //Assert
        Encoding.ASCII.GetString(bytes).Should().Be("P2\n30 1\n255\n" + line1 + "\n" + line2 + "\n ");
    }

    [Fact]
    public void Encode_P1_wraps_lines_at_70_characters()
    {
        //Arrange: "1" tokens with single spaces: 35 tokens = 69 characters, a 36th would make 71.
        using var image = BlackAndWhite(40, 1, (x, y) => true);
        string line1 = string.Join(" ", Enumerable.Repeat("1", 35));
        string line2 = string.Join(" ", Enumerable.Repeat("1", 5));

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Plain, PbmColorType.BlackAndWhite, PbmComponentType.Bit);

        //Assert
        Encoding.ASCII.GetString(bytes).Should().Be("P1\n40 1\n" + line1 + "\n" + line2 + "\n ");
    }

    [Fact]
    public void Encode_P3_short_no_line_longer_than_70_characters()
    {
        //Arrange
        using var image = new Image<Rgb48>(20, 3);
        for (int y = 0; y < 3; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                image[x, y] = new Rgb48(65535, 1000, 7);
            }
        }

        //Act
        byte[] bytes = Encode(image, PbmEncoding.Plain, PbmColorType.Rgb, PbmComponentType.Short);

        //Assert
        string text = Encoding.ASCII.GetString(bytes);
        text.Should().StartWith("P3\n20 3\n65535\n65535 1000 7 65535 1000 7");
        text.Split('\n').Should().OnlyContain(line => line.Length <= 70);
        text.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries).Length.Should().Be(1 + 2 + 1 + (20 * 3 * 3));
    }

    // ---- independent reference in both directions ----

    [Fact]
    public void Decode_of_encoded_P6_short_reproduces_reference_samples()
    {
        //Arrange
        byte[] reference = Pnm("P6\n1 1\n65535\n", 0x12, 0x34, 0x56, 0x78, 0x9A, 0xBC);

        //Act
        using var decoded = Image.Load<Rgb48>(reference, new PbmDecoder());
        byte[] reencoded = Encode(decoded, PbmEncoding.Binary, PbmColorType.Rgb, PbmComponentType.Short);

        //Assert
        reencoded.Should().Equal(reference);
    }
}
