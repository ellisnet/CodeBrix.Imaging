using System;
using System.IO;
using CodeBrix.Imaging.Formats.Jxl;
using CodeBrix.Imaging.Formats.Jxl.Bitstream;
using CodeBrix.Imaging.Formats.Jxl.Container;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Jxl;

//Covers an ICC profile whose colour space is neither RGB nor GRAY (CMYK, Lab, ...) in the JPEG XL encoder: it does
//not describe the samples being encoded, so the samples are written as they are and the profile is left out.
public class JxlMismatchedIccColorSpaceTests
{
    //A valid RGB profile relabelled with another data colour space signature.
    private static byte[] Relabelled(string colorSpace)
    {
        var profile = (byte[])IccColorSpaceTestProfiles.Srgb.Clone();
        System.Text.Encoding.ASCII.GetBytes(colorSpace).CopyTo(profile, 16);
        return profile;
    }

    private static byte[] Encode(Image image, JxlEncoder encoder)
    {
        using var output = new MemoryStream();
        image.Save(output, encoder);
        return output.ToArray();
    }

    private static JxlImageHeader ReadHeader(byte[] encoded)
    {
        using var input = new MemoryStream(encoded);
        using var codestream = new JxlCodestreamStream(input, 1 << 20, false, TestContext.Current.CancellationToken);
        return JxlImageHeader.Read(new JxlBitReader(codestream, TestContext.Current.CancellationToken), 1 << 20, 1 << 20);
    }

    [Theory]
    [InlineData("CMYK", true)]
    [InlineData("CMYK", false)]
    [InlineData("Lab ", true)]
    [InlineData("Lab ", false)]
    public void An_RGB_image_with_a_non_RGB_profile_is_written_without_it(string colorSpace, bool lossless)
    {
        //Arrange
        using var image = new Image<Rgba32>(5, 3, new Rgba32(200, 30, 40, 255));
        image.Metadata.IccProfile = new IccProfile(Relabelled(colorSpace));
        using var untagged = new Image<Rgba32>(5, 3, new Rgba32(200, 30, 40, 255));

        //Act
        var encoded = Encode(image, new JxlEncoder { Lossless = lossless });

        //Assert: the same bytes as the image without a profile
        ReadHeader(encoded).Color.WantIcc.Should().BeFalse();
        encoded.Should().Equal(Encode(untagged, new JxlEncoder { Lossless = lossless }));
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Relabelled(colorSpace));
    }

    [Fact]
    public void A_grayscale_image_with_a_CMYK_profile_is_written_as_grayscale_without_it()
    {
        //Arrange
        using var image = new Image<L8>(5, 3, new L8(77));
        image.Metadata.IccProfile = new IccProfile(Relabelled("CMYK"));
        using var untagged = new Image<L8>(5, 3, new L8(77));

        //Act
        var encoded = Encode(image, new JxlEncoder { Lossless = true });

        //Assert
        var header = ReadHeader(encoded);
        header.Color.WantIcc.Should().BeFalse();
        header.Color.ColorSpace.Should().Be(1U);
        encoded.Should().Equal(Encode(untagged, new JxlEncoder { Lossless = true }));
    }

    [Fact]
    public void A_truncated_CMYK_profile_is_still_refused()
    {
        //Arrange
        using var image = new Image<Rgba32>(5, 3, new Rgba32(200, 30, 40, 255));
        image.Metadata.IccProfile = new IccProfile(Relabelled("CMYK").AsSpan(0, 100).ToArray());
        using var output = new MemoryStream();

        //Act
        Action act = () => image.Save(output, new JxlEncoder { Lossless = true });

        //Assert
        act.Should().Throw<ArgumentException>();
        output.Length.Should().Be(0);
    }
}
