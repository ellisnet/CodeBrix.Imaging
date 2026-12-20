using System;
using System.IO;
using CodeBrix.Imaging.Formats.Tga;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Formats.Tiff;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tga;

public class TgaDecoderCoreTests
{
    private const int Repeats = 6;

    [Theory]
    [InlineData(TgaBitsPerPixel.Pixel24, TgaCompression.None)]
    [InlineData(TgaBitsPerPixel.Pixel32, TgaCompression.None)]
    [InlineData(TgaBitsPerPixel.Pixel24, TgaCompression.RunLength)]
    [InlineData(TgaBitsPerPixel.Pixel8, TgaCompression.None)]
    public void Decode_of_a_truncated_tga_releases_the_image_it_allocated(TgaBitsPerPixel bitsPerPixel, TgaCompression compression)
    {
        //Arrange
        var truncated = EncodePattern(bitsPerPixel, compression).AsSpan(0, 20).ToArray();
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        for (var i = 0; i < Repeats; i++)
        {
            Action act = () => Image.Load<Rgba32>(configuration, new MemoryStream(truncated, false)).Dispose();
            act.Should().Throw<ImageFormatException>();
        }

        //Assert
        allocator.TotalAllocationsOf<Rgba32>().Should().BeGreaterThanOrEqualTo(Repeats);
        allocator.Outstanding.Should().Be(0);
    }

    [Fact]
    public void Decode_of_a_complete_tga_still_succeeds_and_releases_everything_once_disposed()
    {
        //Arrange
        var tga = EncodePattern(TgaBitsPerPixel.Pixel32, TgaCompression.RunLength);
        var configuration = CountingMemoryAllocator.CreateConfiguration(out var allocator);

        //Act
        using (var image = Image.Load<Rgba32>(configuration, new MemoryStream(tga, false)))
        {
            image.Width.Should().Be(9);
            image.Height.Should().Be(6);
            image[4, 3].Should().Be(PatternPixel(4, 3));
        }

        //Assert
        allocator.Outstanding.Should().Be(0);
    }

    private static Rgba32 PatternPixel(int x, int y) => new((byte)(x * 25), (byte)(y * 40), (byte)(200 - x), 255);

    private static byte[] EncodePattern(TgaBitsPerPixel bitsPerPixel, TgaCompression compression)
    {
        using var image = new Image<Rgba32>(9, 6);
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                image[x, y] = PatternPixel(x, y);
            }
        }

        using var output = new MemoryStream();
        image.Save(output, new TgaEncoder { BitsPerPixel = bitsPerPixel, Compression = compression });
        return output.ToArray();
    }
}
