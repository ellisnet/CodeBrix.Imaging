using CodeBrix.Imaging.Formats.Tga;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tga;

public class TgaMetadataTests
{
    [Fact]
    public void DeepClone_copies_BitsPerPixel_and_AlphaChannelBits()
    {
        //Arrange
        var metadata = new TgaMetadata { BitsPerPixel = TgaBitsPerPixel.Pixel32, AlphaChannelBits = 8 };

        //Act
        var clone = (TgaMetadata)metadata.DeepClone();

        //Assert
        clone.Should().NotBeSameAs(metadata);
        clone.BitsPerPixel.Should().Be(TgaBitsPerPixel.Pixel32);
        clone.AlphaChannelBits.Should().Be((byte)8);
    }

    [Fact]
    public void Image_Clone_and_CloneAs_keep_the_AlphaChannelBits()
    {
        //Arrange
        using var image = new Image<Rgba32>(3, 2);
        image.Metadata.GetTgaMetadata().AlphaChannelBits = 8;
        image.Metadata.GetTgaMetadata().BitsPerPixel = TgaBitsPerPixel.Pixel32;

        //Act
        using var clone = image.Clone();
        using var converted = image.CloneAs<Bgra32>();

        //Assert
        clone.Metadata.GetTgaMetadata().AlphaChannelBits.Should().Be((byte)8);
        clone.Metadata.GetTgaMetadata().BitsPerPixel.Should().Be(TgaBitsPerPixel.Pixel32);
        converted.Metadata.GetTgaMetadata().AlphaChannelBits.Should().Be((byte)8);
        converted.Metadata.GetTgaMetadata().BitsPerPixel.Should().Be(TgaBitsPerPixel.Pixel32);
    }
}
