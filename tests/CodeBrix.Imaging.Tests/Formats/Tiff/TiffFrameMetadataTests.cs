using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

public class TiffFrameMetadataTests
{
    [Fact]
    public void DeepClone_copies_every_property_including_BitsPerSample()
    {
        //Arrange
        var metadata = new TiffFrameMetadata
        {
            BitsPerPixel = TiffBitsPerPixel.Bit24,
            BitsPerSample = new TiffBitsPerSample(8, 8, 8),
            Compression = TiffCompression.Lzw,
            PhotometricInterpretation = TiffPhotometricInterpretation.Rgb,
            Predictor = TiffPredictor.Horizontal,
        };

        //Act
        var clone = (TiffFrameMetadata)metadata.DeepClone();

        //Assert
        clone.Should().NotBeSameAs(metadata);
        clone.BitsPerPixel.Should().Be(TiffBitsPerPixel.Bit24);
        clone.BitsPerSample.Should().Be(new TiffBitsPerSample(8, 8, 8));
        clone.Compression.Should().Be(TiffCompression.Lzw);
        clone.PhotometricInterpretation.Should().Be(TiffPhotometricInterpretation.Rgb);
        clone.Predictor.Should().Be(TiffPredictor.Horizontal);
    }

    [Fact]
    public void Image_Clone_and_CloneAs_keep_the_frame_BitsPerSample()
    {
        //Arrange
        using var image = new Image<Rgba32>(3, 2);
        image.Frames.RootFrame.Metadata.GetTiffMetadata().BitsPerSample = new TiffBitsPerSample(8, 8, 8);

        //Act
        using var clone = image.Clone();
        using var converted = image.CloneAs<Rgb24>();

        //Assert
        clone.Frames.RootFrame.Metadata.GetTiffMetadata().BitsPerSample.Should().Be(new TiffBitsPerSample(8, 8, 8));
        converted.Frames.RootFrame.Metadata.GetTiffMetadata().BitsPerSample.Should().Be(new TiffBitsPerSample(8, 8, 8));
    }

    [Fact]
    public void Clone_of_a_loaded_tiff_keeps_the_frame_BitsPerSample()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(TiffStreamOriginTests.CreateVariant("lzw"));

        //Act
        using var clone = image.Clone();

        //Assert
        image.Frames.RootFrame.Metadata.GetTiffMetadata().BitsPerSample.Should().Be(new TiffBitsPerSample(8, 8, 8));
        clone.Frames.RootFrame.Metadata.GetTiffMetadata().BitsPerSample.Should().Be(new TiffBitsPerSample(8, 8, 8));
    }
}
