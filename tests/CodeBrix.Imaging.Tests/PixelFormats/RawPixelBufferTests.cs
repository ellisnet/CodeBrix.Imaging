using System;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.PixelFormats;

public class RawPixelBufferTests
{
    [Fact]
    public void constructor_keeps_the_given_values_without_copying()
    {
        //Arrange
        var pixels = new byte[3 * 2 * 4];
        var icc = new byte[] { 1, 2, 3 };

        //Act
        var buffer = new RawPixelBuffer(pixels, 3, 2, 12, RawPixelLayout.Bgra8888, PixelAlphaRepresentation.Associated, icc);

        //Assert
        buffer.Pixels.Should().BeSameAs(pixels);
        buffer.Width.Should().Be(3);
        buffer.Height.Should().Be(2);
        buffer.RowBytes.Should().Be(12);
        buffer.BytesPerPixel.Should().Be(4);
        buffer.Layout.Should().Be(RawPixelLayout.Bgra8888);
        buffer.Alpha.Should().Be(PixelAlphaRepresentation.Associated);
        buffer.IccProfile.Should().BeSameAs(icc);
    }

    [Fact]
    public void constructor_accepts_padded_rows_and_a_last_row_without_padding()
    {
        //Arrange: 3 rows of 2 Rgba64 pixels (16 bytes) with 24-byte rows; the last row needs only 16 bytes
        var pixels = new byte[(24 * 2) + 16];

        //Act
        var buffer = new RawPixelBuffer(pixels, 2, 3, 24, RawPixelLayout.Rgba16161616, PixelAlphaRepresentation.Unassociated);

        //Assert
        buffer.RowBytes.Should().Be(24);
        buffer.IccProfile.Should().BeNull();
    }

    [Fact]
    public void constructor_rejects_invalid_arguments()
    {
        //Arrange
        var pixels = new byte[16];

        //Act
        Action nullPixels = () => _ = new RawPixelBuffer(null, 2, 2, 8, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);
        Action zeroWidth = () => _ = new RawPixelBuffer(pixels, 0, 2, 8, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);
        Action zeroHeight = () => _ = new RawPixelBuffer(pixels, 2, 0, 8, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);
        Action shortRow = () => _ = new RawPixelBuffer(pixels, 2, 2, 7, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);
        Action unknownLayout = () => _ = new RawPixelBuffer(pixels, 2, 2, 8, (RawPixelLayout)9, PixelAlphaRepresentation.Unassociated);
        Action unknownAlpha = () => _ = new RawPixelBuffer(pixels, 2, 2, 8, RawPixelLayout.Rgba8888, (PixelAlphaRepresentation)9);
        Action shortArray = () => _ = new RawPixelBuffer(pixels, 2, 3, 8, RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Unassociated);

        //Assert
        nullPixels.Should().Throw<ArgumentNullException>();
        zeroWidth.Should().Throw<ArgumentOutOfRangeException>();
        zeroHeight.Should().Throw<ArgumentOutOfRangeException>();
        shortRow.Should().Throw<ArgumentOutOfRangeException>();
        unknownLayout.Should().Throw<ArgumentOutOfRangeException>();
        unknownAlpha.Should().Throw<ArgumentOutOfRangeException>();
        shortArray.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(RawPixelLayout.Rgba8888, 4)]
    [InlineData(RawPixelLayout.Bgra8888, 4)]
    [InlineData(RawPixelLayout.Rgba16161616, 8)]
    [InlineData(RawPixelLayout.RgbaF32, 16)]
    public void GetBytesPerPixel_returns_the_size_of_one_pixel(RawPixelLayout layout, int expected)
        => RawPixelBuffer.GetBytesPerPixel(layout).Should().Be(expected);

    [Fact]
    public void GetBytesPerPixel_throws_on_an_undefined_layout()
    {
        //Act
        Action act = () => RawPixelBuffer.GetBytesPerPixel((RawPixelLayout)(-1));

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
