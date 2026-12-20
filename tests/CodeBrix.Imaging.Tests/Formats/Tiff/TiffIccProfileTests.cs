using System.IO;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//Covers the TIFF decoder putting the first frame's embedded ICC profile on the image as well as on each frame
public class TiffIccProfileTests
{
    private static readonly byte[] Profile = JxlIccSynthesis.Create(
        new JxlColorEncoding { ColorSpace = 0, WhitePoint = 1, Primaries = 11, TransferFunction = 13 });

    private static MemoryStream TiffWithProfile()
    {
        using var image = new Image<Rgba32>(4, 3, new Rgba32(1, 2, 3, 255));
        image.Metadata.IccProfile = new IccProfile(Profile);
        var stream = new MemoryStream();
        image.Save(stream, new TiffEncoder());
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void Decode_puts_the_embedded_profile_on_the_image_and_the_frame()
    {
        //Arrange
        using var tiff = TiffWithProfile();

        //Act
        using var image = Image.Load<Rgba32>(tiff);

        //Assert
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Profile);
        image.Frames.RootFrame.Metadata.IccProfile.ToByteArray().Should().Equal(Profile);
        ReferenceEquals(image.Metadata.IccProfile, image.Frames.RootFrame.Metadata.IccProfile).Should().BeFalse();
    }

    [Fact]
    public void Identify_reports_the_embedded_profile()
    {
        //Arrange
        using var tiff = TiffWithProfile();

        //Act
        var info = Image.Identify(tiff);

        //Assert
        info.Metadata.IccProfile.ToByteArray().Should().Equal(Profile);
    }

    [Fact]
    public void IgnoreMetadata_leaves_the_profile_out()
    {
        //Arrange
        using var tiff = TiffWithProfile();

        //Act
        using var image = new TiffDecoder { IgnoreMetadata = true }.Decode<Rgba32>(Configuration.Default, tiff, TestContext.Current.CancellationToken);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
    }

    [Fact]
    public void A_TIFF_to_PNG_conversion_keeps_the_profile()
    {
        //Arrange
        using var tiff = TiffWithProfile();
        using var image = Image.Load<Rgba32>(tiff);
        using var png = new MemoryStream();

        //Act
        image.Save(png, new PngEncoder());
        png.Position = 0;
        using var reloaded = Image.Load<Rgba32>(png);

        //Assert
        reloaded.Metadata.IccProfile.ToByteArray().Should().Equal(Profile);
    }

    [Fact]
    public void A_TIFF_save_of_a_loaded_TIFF_keeps_one_profile()
    {
        //Arrange
        using var tiff = TiffWithProfile();
        using var image = Image.Load<Rgba32>(tiff);
        using var saved = new MemoryStream();

        //Act
        image.Save(saved, new TiffEncoder());
        saved.Position = 0;
        using var reloaded = Image.Load<Rgba32>(saved);

        //Assert
        reloaded.Metadata.IccProfile.ToByteArray().Should().Equal(Profile);
    }
}
