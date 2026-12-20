using System;
using System.IO;
using System.Linq;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Formats.Tiff;
using CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//Covers the colour space check on iCCP profiles: the encoder writes a profile only when it suits the colour type it
//writes (GRAY for grayscale with or without alpha, RGB for truecolour and indexed), and the decoder skips a profile
//that contradicts IHDR. The written files are inspected chunk by chunk (PngTestFile), not with the library's reader.
public class PngIccProfileCompatibilityTests
{
    private const ushort TiffIccProfileTag = 34675;

    private static readonly byte[] Gray = IccColorSpaceTestProfiles.Gray;
    private static readonly byte[] WideRgb = IccColorSpaceTestProfiles.WideRgb;

    //A 2 x 2 8-bit grayscale PNG (colour type 0) carrying the profile.
    private static byte[] GrayPng(byte[] profile, byte colorType = 0)
    {
        var rows = colorType == 4
            ? new[] { new byte[] { 10, 255, 80, 255 }, new byte[] { 160, 255, 240, 255 } }
            : new[] { new byte[] { 10, 80 }, new byte[] { 160, 240 } };
        return PngTestFile.Build(
            PngTestFile.Ihdr(2, 2, 8, colorType),
            PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(profile)),
            PngTestFile.Idat(rows),
            PngTestFile.Iend());
    }

    //A 2 x 2 8-bit RGB PNG (colour type 2) carrying the profile.
    private static byte[] RgbPng(byte[] profile)
        => PngTestFile.Rgb2x2(PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(profile)));

    //A 2 x 2 palette PNG (colour type 3) carrying the profile.
    private static byte[] PalettePng(byte[] profile)
        => PngTestFile.Build(
            PngTestFile.Ihdr(2, 2, 8, 3),
            PngTestFile.Iccp("ICC Profile", 0, PngTestFile.Zlib(profile)),
            PngTestFile.Chunk("PLTE", new byte[] { 255, 0, 0, 0, 0, 255 }),
            PngTestFile.Idat(new byte[] { 0, 1 }, new byte[] { 1, 0 }),
            PngTestFile.Iend());

    private static byte[] Save(Image image, PngEncoder encoder)
    {
        using var output = new MemoryStream();
        image.Save(output, encoder);
        return output.ToArray();
    }

    //The IHDR colour type byte of a written PNG.
    private static byte ColorTypeOf(byte[] png) => PngTestFile.ParseChunks(png).Single(c => c.Type == "IHDR").Data[9];

    //The inflated profile of a written PNG's iCCP chunk; null when there is none.
    private static byte[] ProfileOf(byte[] png)
    {
        var chunks = PngTestFile.ParseChunks(png).Where(c => c.Type == "iCCP").ToList();
        if (chunks.Count == 0)
        {
            return null;
        }

        chunks.Count.Should().Be(1);
        var data = chunks[0].Data;
        var zero = Array.IndexOf(data, (byte)0);
        data[zero + 1].Should().Be(0);
        return PngTestFile.Inflate(data.AsSpan(zero + 2).ToArray());
    }

    [Fact]
    public void A_grayscale_TIFF_with_a_GRAY_profile_saved_as_a_default_RGBA_PNG_writes_no_profile()
    {
        //Arrange
        var tiff = TestTiffBuilder.Build(false, TestTiffBuilder.Gray8(2, 2, new byte[] { 10, 80, 160, 240 }).AddUndefined(TiffIccProfileTag, Gray));
        using var image = Image.Load<Rgba32>(tiff);

        //Act
        var png = Save(image, new PngEncoder());

        //Assert
        ColorTypeOf(png).Should().Be(6);
        ProfileOf(png).Should().BeNull();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
    }

    [Fact]
    public void A_grayscale_TIFF_with_a_GRAY_profile_saved_as_a_grayscale_PNG_keeps_the_profile()
    {
        //Arrange
        var tiff = TestTiffBuilder.Build(false, TestTiffBuilder.Gray8(2, 2, new byte[] { 10, 80, 160, 240 }).AddUndefined(TiffIccProfileTag, Gray));
        using var image = Image.Load<Rgba32>(tiff);

        //Act
        var png = Save(image, new PngEncoder { ColorType = PngColorType.Grayscale });

        //Assert
        ColorTypeOf(png).Should().Be(0);
        ProfileOf(png).Should().Equal(Gray);
    }

    [Fact]
    public void A_grayscale_PNG_saved_as_RGB_writes_no_profile()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(GrayPng(Gray));

        //Act
        var png = Save(image, new PngEncoder { ColorType = PngColorType.Rgb });

        //Assert
        ColorTypeOf(png).Should().Be(2);
        ProfileOf(png).Should().BeNull();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
    }

    [Fact]
    public void A_grayscale_PNG_saved_with_default_options_keeps_its_GRAY_profile()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(GrayPng(Gray));

        //Act
        var png = Save(image, new PngEncoder());

        //Assert
        ColorTypeOf(png).Should().Be(0);
        ProfileOf(png).Should().Equal(Gray);
        IccColorSpaceTestProfiles.ColorSpaceOf(ProfileOf(png)).Should().Be("GRAY");
    }

    [Fact]
    public void An_RGB_PNG_saved_as_grayscale_writes_no_profile()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(RgbPng(WideRgb));

        //Act
        var png = Save(image, new PngEncoder { ColorType = PngColorType.Grayscale });

        //Assert
        ColorTypeOf(png).Should().Be(0);
        ProfileOf(png).Should().BeNull();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(WideRgb);
    }

    [Theory]
    [InlineData(PngColorType.Rgb, 2)]
    [InlineData(PngColorType.RgbWithAlpha, 6)]
    [InlineData(PngColorType.Palette, 3)]
    public void An_RGB_profile_is_written_for_truecolour_and_indexed_output(PngColorType colorType, byte expected)
    {
        //Arrange
        using var image = Image.Load<Rgba32>(RgbPng(WideRgb));

        //Act
        var png = Save(image, new PngEncoder { ColorType = colorType });

        //Assert
        ColorTypeOf(png).Should().Be(expected);
        ProfileOf(png).Should().Equal(WideRgb);
        IccColorSpaceTestProfiles.ColorSpaceOf(ProfileOf(png)).Should().Be("RGB ");
    }

    [Theory]
    [InlineData(PngColorType.Grayscale, 0)]
    [InlineData(PngColorType.GrayscaleWithAlpha, 4)]
    public void A_GRAY_profile_is_written_for_grayscale_output(PngColorType colorType, byte expected)
    {
        //Arrange
        using var image = new Image<Rgba32>(2, 2, new Rgba32(90, 90, 90, 255));
        image.Metadata.IccProfile = new IccProfile(Gray);

        //Act
        var png = Save(image, new PngEncoder { ColorType = colorType });

        //Assert
        ColorTypeOf(png).Should().Be(expected);
        ProfileOf(png).Should().Equal(Gray);
    }

    [Theory]
    [InlineData(PngColorType.Rgb)]
    [InlineData(PngColorType.RgbWithAlpha)]
    [InlineData(PngColorType.Palette)]
    public void A_GRAY_profile_is_not_written_for_colour_output(PngColorType colorType)
    {
        //Arrange
        using var image = new Image<Rgba32>(2, 2, new Rgba32(90, 90, 90, 255));
        image.Metadata.IccProfile = new IccProfile(Gray);

        //Act
        var png = Save(image, new PngEncoder { ColorType = colorType });

        //Assert
        ProfileOf(png).Should().BeNull();
    }

    [Fact]
    public void A_profile_of_another_colour_space_is_not_written()
    {
        //Arrange: an RGB profile relabelled as CMYK
        var cmyk = (byte[])WideRgb.Clone();
        "CMYK"u8.CopyTo(cmyk.AsSpan(16));
        using var image = new Image<Rgba32>(2, 2, new Rgba32(90, 20, 30, 255));
        image.Metadata.IccProfile = new IccProfile(cmyk);

        //Act
        var png = Save(image, new PngEncoder { ColorType = PngColorType.Rgb });

        //Assert
        ProfileOf(png).Should().BeNull();
    }

    [Fact]
    public void The_first_frame_profile_is_written_when_the_image_has_none()
    {
        //Arrange
        using var image = new Image<Rgba32>(2, 2, new Rgba32(90, 20, 30, 255));
        image.Frames.RootFrame.Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var png = Save(image, new PngEncoder { ColorType = PngColorType.Rgb });

        //Assert
        ProfileOf(png).Should().Equal(WideRgb);
    }

    [Fact]
    public void The_image_profile_wins_over_the_first_frame_profile()
    {
        //Arrange
        using var image = new Image<Rgba32>(2, 2, new Rgba32(90, 20, 30, 255));
        image.Metadata.IccProfile = new IccProfile(IccColorSpaceTestProfiles.Srgb);
        image.Frames.RootFrame.Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var png = Save(image, new PngEncoder { ColorType = PngColorType.Rgb });

        //Assert
        ProfileOf(png).Should().Equal(IccColorSpaceTestProfiles.Srgb);
    }

    [Fact]
    public void ExcludeIccProfileChunk_still_leaves_out_a_compatible_profile()
    {
        //Arrange
        using var image = Image.Load<Rgba32>(RgbPng(WideRgb));

        //Act
        var png = Save(image, new PngEncoder { ColorType = PngColorType.Rgb, ChunkFilter = PngChunkFilter.ExcludeIccProfileChunk });

        //Assert
        ProfileOf(png).Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Load_keeps_a_GRAY_profile_on_a_grayscale_PNG(byte colorType)
    {
        //Arrange
        var png = GrayPng(Gray, colorType);

        //Act
        using var image = Image.Load<Rgba32>(png);
        var info = Image.Identify(png);

        //Assert
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
        info.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Load_skips_an_RGB_profile_on_a_grayscale_PNG(byte colorType)
    {
        //Arrange
        var png = GrayPng(WideRgb, colorType);

        //Act
        using var image = Image.Load<Rgba32>(png);
        var info = Image.Identify(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        image[0, 0].Should().Be(new Rgba32(10, 10, 10, 255));
        image[1, 1].Should().Be(new Rgba32(240, 240, 240, 255));
    }

    [Fact]
    public void Load_skips_a_GRAY_profile_on_an_RGB_PNG()
    {
        //Arrange
        var png = RgbPng(Gray);

        //Act
        using var image = Image.Load<Rgba32>(png);
        var info = Image.Identify(png);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        image[0, 0].Should().Be(new Rgba32(255, 0, 0, 255));
        image[1, 1].Should().Be(new Rgba32(10, 20, 30, 255));
    }

    [Fact]
    public void Load_skips_a_GRAY_profile_on_a_palette_PNG_and_keeps_an_RGB_one()
    {
        //Arrange
        var grayTagged = PalettePng(Gray);
        var rgbTagged = PalettePng(WideRgb);

        //Act
        using var gray = Image.Load<Rgba32>(grayTagged);
        using var rgb = Image.Load<Rgba32>(rgbTagged);

        //Assert
        gray.Metadata.IccProfile.Should().BeNull();
        gray[1, 0].Should().Be(new Rgba32(0, 0, 255, 255));
        rgb.Metadata.IccProfile.ToByteArray().Should().Equal(WideRgb);
    }
}
