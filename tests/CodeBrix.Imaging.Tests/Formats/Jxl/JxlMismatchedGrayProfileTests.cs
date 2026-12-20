using System;
using System.IO;
using CodeBrix.Imaging.Formats.Jxl;
using CodeBrix.Imaging.Formats.Jxl.Bitstream;
using CodeBrix.Imaging.Formats.Jxl.Container;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Formats.Png;
using CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Jxl;

//Covers a GRAY ICC profile on colour samples in the JPEG XL encoder: the samples are written as colour, unconverted,
//and the profile is left out of the file. Neutral samples keep the profile and are written as grayscale.
public class JxlMismatchedGrayProfileTests
{
    private static readonly byte[] Gray = IccColorSpaceTestProfiles.Gray;

    //A 3 x 2 8-bit grayscale PNG carrying a GRAY profile, built byte by byte.
    private static byte[] GrayPng()
        => PngTestFile.Build(
            PngTestFile.Ihdr(3, 2, 8, 0),
            PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(Gray)),
            PngTestFile.Idat(new byte[] { 10, 80, 120 }, new byte[] { 160, 200, 240 }),
            PngTestFile.Iend());

    private static byte[] Encode(Image image, JxlEncoder encoder)
    {
        using var output = new MemoryStream();
        image.Save(output, encoder);
        return output.ToArray();
    }

    //Decodes to the file's own colour space, so the decoded image carries the file's profile.
    private static Image<Rgba32> Decode(byte[] encoded)
    {
        using var input = new MemoryStream(encoded);
        return new JxlDecoder { TargetColor = JxlTargetColor.Original }.Decode<Rgba32>(Configuration.Default, input, TestContext.Current.CancellationToken);
    }

    private static JxlImageHeader ReadHeader(byte[] encoded)
    {
        using var input = new MemoryStream(encoded);
        using var codestream = new JxlCodestreamStream(input, 1 << 20, false, TestContext.Current.CancellationToken);
        return JxlImageHeader.Read(new JxlBitReader(codestream, TestContext.Current.CancellationToken), 1 << 20, 1 << 20);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_grayscale_PNG_edited_to_colour_saves_without_its_GRAY_profile(bool lossless)
    {
        //Arrange
        using var image = Image.Load<Rgba32>(GrayPng());
        image[1, 0] = new Rgba32(255, 0, 0, 255);

        //Act
        var encoded = Encode(image, new JxlEncoder { Lossless = lossless });
        using var decoded = Decode(encoded);

        //Assert: the file is tagged as enumerated RGB (the decoder may synthesize an RGB profile from that), never GRAY
        var header = ReadHeader(encoded);
        header.Color.WantIcc.Should().BeFalse();
        header.Color.ColorSpace.Should().Be(0U);
        if (decoded.Metadata.IccProfile != null)
        {
            IccColorSpaceTestProfiles.ColorSpaceOf(decoded.Metadata.IccProfile.ToByteArray()).Should().Be("RGB ");
        }

        image.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
        if (lossless)
        {
            decoded[0, 0].Should().Be(new Rgba32(10, 10, 10, 255));
            decoded[1, 0].Should().Be(new Rgba32(255, 0, 0, 255));
            decoded[2, 1].Should().Be(new Rgba32(240, 240, 240, 255));
        }
        else
        {
            decoded[1, 0].R.Should().BeGreaterThan(decoded[1, 0].G);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_unedited_grayscale_PNG_keeps_its_GRAY_profile(bool lossless)
    {
        //Arrange
        using var image = Image.Load<Rgba32>(GrayPng());

        //Act
        var encoded = Encode(image, new JxlEncoder { Lossless = lossless });
        using var decoded = Decode(encoded);

        //Assert
        var header = ReadHeader(encoded);
        header.Color.WantIcc.Should().BeTrue();
        header.Color.ColorSpace.Should().Be(1U);
        decoded.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
        if (lossless)
        {
            decoded[2, 1].Should().Be(new Rgba32(240, 240, 240, 255));
        }
    }

    [Fact]
    public void A_GRAY_profile_on_an_L8_image_is_written_as_before()
    {
        //Arrange
        using var image = new Image<L8>(3, 2, new L8(77));
        image.Metadata.IccProfile = new IccProfile(Gray);

        //Act
        var encoded = Encode(image, new JxlEncoder { Lossless = true });
        using var input = new MemoryStream(encoded);
        using var decoded = new JxlDecoder { TargetColor = JxlTargetColor.Original }.Decode<L8>(Configuration.Default, input, TestContext.Current.CancellationToken);

        //Assert
        decoded.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
        decoded[2, 1].Should().Be(new L8(77));
    }

    [Fact]
    public void A_truncated_GRAY_profile_is_still_refused()
    {
        //Arrange
        using var image = new Image<Rgba32>(3, 2, new Rgba32(255, 0, 0, 255));
        image.Metadata.IccProfile = new IccProfile(Gray.AsSpan(0, 100).ToArray());
        using var output = new MemoryStream();

        //Act
        Action act = () => image.Save(output, new JxlEncoder { Lossless = true });

        //Assert
        act.Should().Throw<ArgumentException>();
        output.Length.Should().Be(0);
    }
}
