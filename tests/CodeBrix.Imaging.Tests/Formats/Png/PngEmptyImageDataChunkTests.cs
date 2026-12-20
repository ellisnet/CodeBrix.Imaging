using System;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//The PNG specification allows zero-length IDAT chunks; they hold no data and must not end or corrupt the image data
public class PngEmptyImageDataChunkTests
{
    //2 x 2 RGB, filter type 0 on both rows
    private static readonly byte[] Raw = { 0, 255, 0, 0, 0, 255, 0, 0, 0, 0, 255, 10, 20, 30 };

    private static byte[] EmptyIdat() => PngTestFile.Chunk("IDAT", Array.Empty<byte>());

    private static void AssertPixels(Image<Rgba32> image)
    {
        image[0, 0].Should().Be(new Rgba32(255, 0, 0, 255));
        image[1, 0].Should().Be(new Rgba32(0, 255, 0, 255));
        image[0, 1].Should().Be(new Rgba32(0, 0, 255, 255));
        image[1, 1].Should().Be(new Rgba32(10, 20, 30, 255));
    }

    [Fact]
    public void Load_skips_a_zero_length_IDAT_before_the_image_data()
    {
        //Arrange
        byte[] png = PngTestFile.Build(
            PngTestFile.Ihdr(2, 2, 8, 2),
            EmptyIdat(),
            PngTestFile.Chunk("IDAT", PngTestFile.Zlib(Raw)),
            PngTestFile.Iend());

        //Act
        using var image = Image.Load<Rgba32>(png, new PngDecoder());

        //Assert
        AssertPixels(image);
    }

    [Fact]
    public void Load_skips_a_zero_length_IDAT_between_two_parts_of_the_image_data()
    {
        //Arrange
        byte[] zlib = PngTestFile.Zlib(Raw);
        int half = zlib.Length / 2;
        byte[] png = PngTestFile.Build(
            PngTestFile.Ihdr(2, 2, 8, 2),
            PngTestFile.Chunk("IDAT", zlib[..half]),
            EmptyIdat(),
            PngTestFile.Chunk("IDAT", zlib[half..]),
            PngTestFile.Iend());

        //Act
        using var image = Image.Load<Rgba32>(png, new PngDecoder());

        //Assert
        AssertPixels(image);
    }

    [Fact]
    public void Load_of_only_a_zero_length_IDAT_throws_InvalidImageContentException()
    {
        //Arrange
        byte[] png = PngTestFile.Build(PngTestFile.Ihdr(2, 2, 8, 2), EmptyIdat(), PngTestFile.Iend());

        //Act
        Action act = () => Image.Load<Rgba32>(png, new PngDecoder());

        //Assert
        act.Should().Throw<InvalidImageContentException>();
    }
}
