using System.IO;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Formats.Jpeg;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Formats.Webp;
using CodeBrix.Imaging.Metadata.Profiles.Exif;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//The 64-bit (BigTIFF) directory loop of the shared EXIF reader stops at the end of the data. Embedded EXIF blocks (JPEG,
//PNG, WebP) are read by the classic 16-bit-count path, which must keep reading exactly as before.
public class ExifReaderTests
{
    private const string Description = "Embedded EXIF description stored out of line";

    [Fact]
    public void ExifProfile_parsed_from_bytes_reads_inline_and_out_of_line_values()
    {
        //Arrange
        var bytes = CreateProfile().ToByteArray();

        //Act
        var profile = new ExifProfile(bytes);

        //Assert
        AssertProfile(profile);
    }

    public static TheoryData<string> Formats => new() { "jpeg", "png", "webp" };

    [Theory]
    [MemberData(nameof(Formats))]
    public void Embedded_exif_round_trips_through_jpeg_png_and_webp(string format)
    {
        //Arrange
        using var image = new Image<Rgba32>(8, 6, new Rgba32(90, 80, 70, 255));
        image.Metadata.ExifProfile = CreateProfile();
        IImageEncoder encoder = format switch
        {
            "jpeg" => new JpegEncoder(),
            "png" => new PngEncoder(),
            _ => new WebpEncoder(),
        };
        using var output = new MemoryStream();
        image.Save(output, encoder);
        output.Position = 0;

        //Act
        using var loaded = Image.Load<Rgba32>(output);

        //Assert
        loaded.Metadata.ExifProfile.Should().NotBeNull();
        AssertProfile(loaded.Metadata.ExifProfile);
    }

    private static ExifProfile CreateProfile()
    {
        var profile = new ExifProfile();
        profile.SetValue(ExifTag.ImageDescription, Description);
        profile.SetValue(ExifTag.Orientation, (ushort)6);
        profile.SetValue(ExifTag.FNumber, new Rational(28, 10));
        profile.SetValue(ExifTag.ExposureTime, new Rational(1, 250));
        return profile;
    }

    private static void AssertProfile(ExifProfile profile)
    {
        profile.GetValue(ExifTag.ImageDescription).Value.Should().Be(Description);
        profile.GetValue(ExifTag.Orientation).Value.Should().Be((ushort)6);
        profile.GetValue(ExifTag.FNumber).Value.Should().Be(new Rational(28, 10));
        profile.GetValue(ExifTag.ExposureTime).Value.Should().Be(new Rational(1, 250));
    }
}
