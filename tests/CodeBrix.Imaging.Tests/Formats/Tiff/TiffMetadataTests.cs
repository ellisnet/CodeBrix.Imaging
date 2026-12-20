using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

public class TiffMetadataTests
{
    [Fact]
    public void DeepClone_copies_ByteOrder_and_FormatType()
    {
        //Arrange
        var metadata = new TiffMetadata { ByteOrder = ByteOrder.BigEndian, FormatType = TiffFormatType.BigTIFF };

        //Act
        var clone = (TiffMetadata)metadata.DeepClone();

        //Assert
        clone.Should().NotBeSameAs(metadata);
        clone.ByteOrder.Should().Be(ByteOrder.BigEndian);
        clone.FormatType.Should().Be(TiffFormatType.BigTIFF);
    }

    [Fact]
    public void Image_Clone_and_CloneAs_keep_the_FormatType()
    {
        //Arrange
        using var image = new Image<Rgba32>(3, 2);
        image.Metadata.GetTiffMetadata().FormatType = TiffFormatType.BigTIFF;
        image.Metadata.GetTiffMetadata().ByteOrder = ByteOrder.BigEndian;

        //Act
        using var clone = image.Clone();
        using var converted = image.CloneAs<Rgb24>();

        //Assert
        clone.Metadata.GetTiffMetadata().FormatType.Should().Be(TiffFormatType.BigTIFF);
        clone.Metadata.GetTiffMetadata().ByteOrder.Should().Be(ByteOrder.BigEndian);
        converted.Metadata.GetTiffMetadata().FormatType.Should().Be(TiffFormatType.BigTIFF);
        converted.Metadata.GetTiffMetadata().ByteOrder.Should().Be(ByteOrder.BigEndian);
    }

    [Fact]
    public void Clone_of_a_loaded_bigtiff_keeps_the_FormatType()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(TiffStreamOriginTests.CreateVariant("bigtiff"));

        //Act
        using var clone = image.Clone();

        //Assert
        image.Metadata.GetTiffMetadata().FormatType.Should().Be(TiffFormatType.BigTIFF);
        clone.Metadata.GetTiffMetadata().FormatType.Should().Be(TiffFormatType.BigTIFF);
    }
}
