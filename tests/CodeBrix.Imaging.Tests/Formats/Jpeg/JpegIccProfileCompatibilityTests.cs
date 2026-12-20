using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;
using CodeBrix.Imaging.Formats.Jpeg;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Formats.Png;
using CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Jpeg;

//Covers the colour space check on the ICC profile the JPEG encoder writes: a GRAY profile only for one component, an
//RGB profile only for three. The written files are inspected marker by marker (APP2 ICC_PROFILE segments and the
//SOF component count), not with the library's reader.
public class JpegIccProfileCompatibilityTests
{
    private static readonly byte[] Gray = IccColorSpaceTestProfiles.Gray;
    private static readonly byte[] WideRgb = IccColorSpaceTestProfiles.WideRgb;

    //A 2 x 2 8-bit grayscale PNG carrying a GRAY profile, built byte by byte.
    private static byte[] GrayPng()
        => PngTestFile.Build(
            PngTestFile.Ihdr(2, 2, 8, 0),
            PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(Gray)),
            PngTestFile.Idat(new byte[] { 10, 80 }, new byte[] { 160, 240 }),
            PngTestFile.Iend());

    private static byte[] Save(Image image, JpegEncoder encoder)
    {
        using var output = new MemoryStream();
        image.Save(output, encoder);
        return output.ToArray();
    }

    //Walks the markers before the first SOS: returns the SOF component count and the ICC profile reassembled from
    //its APP2 "ICC_PROFILE\0" segments (null when there are none).
    private static (int Components, byte[] Profile) Inspect(byte[] jpeg)
    {
        jpeg[0].Should().Be(0xFF);
        jpeg[1].Should().Be(0xD8);
        var parts = new SortedDictionary<int, byte[]>();
        var components = -1;
        var offset = 2;
        while (offset < jpeg.Length)
        {
            jpeg[offset].Should().Be(0xFF);
            var marker = jpeg[offset + 1];
            if (marker == 0xDA)
            {
                break;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 2));
            var segment = jpeg.AsSpan(offset + 4, length - 2);
            if (marker is 0xC0 or 0xC1 or 0xC2)
            {
                components = segment[5];
            }
            else if (marker == 0xE2 && segment.Length > 14 && Encoding.ASCII.GetString(segment.Slice(0, 12)) == "ICC_PROFILE\0")
            {
                parts[segment[12]] = segment.Slice(14).ToArray();
            }

            offset += 2 + length;
        }

        if (parts.Count == 0)
        {
            return (components, null);
        }

        using var profile = new MemoryStream();
        foreach (var part in parts.Values)
        {
            profile.Write(part);
        }

        return (components, profile.ToArray());
    }

    [Fact]
    public void A_grayscale_PNG_with_a_GRAY_profile_saved_as_a_default_JPEG_writes_no_profile()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(GrayPng());

        //Act
        var (components, profile) = Inspect(Save(image, new JpegEncoder()));

        //Assert
        components.Should().Be(3);
        profile.Should().BeNull();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
    }

    [Fact]
    public void A_GRAY_profile_is_written_for_luminance_output()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(GrayPng());

        //Act
        var (components, profile) = Inspect(Save(image, new JpegEncoder { ColorType = JpegColorType.Luminance }));

        //Assert
        components.Should().Be(1);
        profile.Should().Equal(Gray);
        IccColorSpaceTestProfiles.ColorSpaceOf(profile).Should().Be("GRAY");
    }

    [Theory]
    [InlineData(JpegColorType.YCbCrRatio420)]
    [InlineData(JpegColorType.YCbCrRatio444)]
    [InlineData(JpegColorType.Rgb)]
    public void An_RGB_profile_is_written_for_three_component_output(JpegColorType colorType)
    {
        //Arrange
        using var image = new Image<Rgba32>(8, 8, new Rgba32(200, 30, 40, 255));
        image.Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var (components, profile) = Inspect(Save(image, new JpegEncoder { ColorType = colorType }));

        //Assert
        components.Should().Be(3);
        profile.Should().Equal(WideRgb);
        IccColorSpaceTestProfiles.ColorSpaceOf(profile).Should().Be("RGB ");
    }

    [Fact]
    public void An_RGB_profile_is_not_written_for_luminance_output()
    {
        //Arrange
        using var image = new Image<Rgba32>(8, 8, new Rgba32(200, 30, 40, 255));
        image.Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var (components, profile) = Inspect(Save(image, new JpegEncoder { ColorType = JpegColorType.Luminance }));

        //Assert
        components.Should().Be(1);
        profile.Should().BeNull();
    }

    [Fact]
    public void A_CMYK_profile_is_not_written_for_three_component_output()
    {
        //Arrange: an RGB profile relabelled as CMYK
        var cmyk = (byte[])WideRgb.Clone();
        "CMYK"u8.CopyTo(cmyk.AsSpan(16));
        using var image = new Image<Rgba32>(8, 8, new Rgba32(200, 30, 40, 255));
        image.Metadata.IccProfile = new IccProfile(cmyk);

        //Act
        var (_, profile) = Inspect(Save(image, new JpegEncoder()));

        //Assert
        profile.Should().BeNull();
    }

    [Fact]
    public void The_first_frame_profile_is_written_when_the_image_has_none()
    {
        //Arrange
        using var image = new Image<Rgba32>(8, 8, new Rgba32(200, 30, 40, 255));
        image.Frames.RootFrame.Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var (_, profile) = Inspect(Save(image, new JpegEncoder()));

        //Assert
        profile.Should().Equal(WideRgb);
    }
}
