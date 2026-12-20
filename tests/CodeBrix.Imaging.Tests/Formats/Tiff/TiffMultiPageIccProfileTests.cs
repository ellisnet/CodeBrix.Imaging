using System;
using System.IO;
using System.Linq;
using CodeBrix.Imaging.Formats.Jxl;
using CodeBrix.Imaging.Formats.Jxl.Bitstream;
using CodeBrix.Imaging.Formats.Jxl.Container;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Formats.Png;
using CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//Covers ICC profiles in multipage TIFF files written byte by byte (TestTiffBuilder): the image-level profile is set
//only when every page carries the same profile; otherwise each page keeps its own, and raw export, CloneFrame,
//ExportFrame and the encoders use the right page's profile.
public class TiffMultiPageIccProfileTests
{
    private const ushort IccProfileTag = 34675;
    private const int Width = 4;
    private const int Height = 3;

    private static readonly byte[] Gray = IccColorSpaceTestProfiles.Gray;
    private static readonly byte[] Srgb = IccColorSpaceTestProfiles.Srgb;
    private static readonly byte[] WideRgb = IccColorSpaceTestProfiles.WideRgb;

    //An 8-bit grayscale page of one sample value, tagged with the profile when one is given.
    private static TestTiffBuilder.Directory GrayPage(byte value, byte[] profile)
    {
        var page = TestTiffBuilder.Gray8(Width, Height, Enumerable.Repeat(value, Width * Height).ToArray());
        return profile == null ? page : page.AddUndefined(IccProfileTag, profile);
    }

    //An 8-bit RGB page of one colour, tagged with the profile when one is given.
    private static TestTiffBuilder.Directory RgbPage(Rgba32 color, byte[] profile)
    {
        var samples = new byte[Width * Height * 3];
        for (var i = 0; i < samples.Length; i += 3)
        {
            samples[i] = color.R;
            samples[i + 1] = color.G;
            samples[i + 2] = color.B;
        }

        var page = new TestTiffBuilder.Directory()
            .AddLong(TestTiffBuilder.ImageWidth, Width)
            .AddLong(TestTiffBuilder.ImageLength, Height)
            .AddShort(TestTiffBuilder.BitsPerSample, 8, 8, 8)
            .AddShort(TestTiffBuilder.Compression, 1)
            .AddShort(TestTiffBuilder.PhotometricInterpretation, 2)
            .AddShort(TestTiffBuilder.SamplesPerPixel, 3)
            .AddLong(TestTiffBuilder.RowsPerStrip, Height)
            .AddStrip(samples);
        return profile == null ? page : page.AddUndefined(IccProfileTag, profile);
    }

    private static readonly Rgba32 Red = new(200, 30, 40, 255);
    private static readonly Rgba32 Blue = new(10, 20, 220, 255);

    //Two RGB pages with the given profiles (null = untagged): page one red, page two blue.
    private static MemoryStream TwoRgbPages(byte[] first, byte[] second)
        => new(TestTiffBuilder.Build(false, RgbPage(Red, first), RgbPage(Blue, second)));

    //The review's file: a grayscale page tagged GRAY and a blue page tagged with a wide gamut RGB profile, in either order.
    private static MemoryStream GrayAndBluePages(bool grayFirst)
        => new(grayFirst
            ? TestTiffBuilder.Build(false, GrayPage(128, Gray), RgbPage(Blue, WideRgb))
            : TestTiffBuilder.Build(false, RgbPage(Blue, WideRgb), GrayPage(128, Gray)));

    private static IImageInfo Identify(Stream stream, FrameDecodingMode mode = FrameDecodingMode.All)
    {
        stream.Position = 0;
        return new TiffDecoder { DecodingMode = mode }.Identify(Configuration.Default, stream, TestContext.Current.CancellationToken);
    }

    private static Image<Rgba32> Decode(Stream stream, FrameDecodingMode mode = FrameDecodingMode.All)
    {
        stream.Position = 0;
        return new TiffDecoder { DecodingMode = mode }.Decode<Rgba32>(Configuration.Default, stream, TestContext.Current.CancellationToken);
    }

    private static JxlImageHeader ReadJxlHeader(byte[] encoded)
    {
        using var input = new MemoryStream(encoded);
        using var codestream = new JxlCodestreamStream(input, 1 << 20, false, TestContext.Current.CancellationToken);
        return JxlImageHeader.Read(new JxlBitReader(codestream, TestContext.Current.CancellationToken), 1 << 20, 1 << 20);
    }

    [Fact]
    public void Decode_puts_a_profile_every_page_shares_on_the_image()
    {
        //Arrange
        using var tiff = TwoRgbPages(Srgb, Srgb);

        //Act
        using var image = Decode(tiff);
        var info = Identify(tiff);

        //Assert
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
        image.Frames[0].Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
        image.Frames[1].Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
        info.Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decode_leaves_the_image_profile_unset_when_the_pages_differ(bool srgbFirst)
    {
        //Arrange
        var first = srgbFirst ? Srgb : WideRgb;
        var second = srgbFirst ? WideRgb : Srgb;
        using var tiff = TwoRgbPages(first, second);

        //Act
        using var image = Decode(tiff);
        var info = Identify(tiff);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        image.Frames[0].Metadata.IccProfile.ToByteArray().Should().Equal(first);
        image.Frames[1].Metadata.IccProfile.ToByteArray().Should().Equal(second);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Decode_leaves_the_image_profile_unset_when_a_page_is_untagged(bool taggedFirst)
    {
        //Arrange
        using var tiff = taggedFirst ? TwoRgbPages(Srgb, null) : TwoRgbPages(null, Srgb);

        //Act
        using var image = Decode(tiff);
        var info = Identify(tiff);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        info.Metadata.IccProfile.Should().BeNull();
        image.Frames[taggedFirst ? 0 : 1].Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
        image.Frames[taggedFirst ? 1 : 0].Metadata.IccProfile.Should().BeNull();
    }

    [Fact]
    public void Decode_of_the_first_frame_only_puts_that_frame_profile_on_the_image_as_Identify_does()
    {
        //Arrange
        using var tiff = TwoRgbPages(WideRgb, Srgb);

        //Act
        using var image = Decode(tiff, FrameDecodingMode.First);
        var info = Identify(tiff, FrameDecodingMode.First);

        //Assert
        image.Frames.Count.Should().Be(1);
        image.Metadata.IccProfile.ToByteArray().Should().Equal(WideRgb);
        info.Metadata.IccProfile.ToByteArray().Should().Equal(WideRgb);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ToRawPixelBuffer_uses_each_frame_profile_when_the_pages_differ(bool grayFirst)
    {
        //Arrange
        using var tiff = GrayAndBluePages(grayFirst);
        using var image = Decode(tiff);
        var grayIndex = grayFirst ? 0 : 1;
        var blueIndex = grayFirst ? 1 : 0;

        //Act
        RawPixelBuffer grayBuffer = image.ToRawPixelBuffer(grayIndex);
        RawPixelBuffer blueBuffer = image.ToRawPixelBuffer(blueIndex);

        //Assert
        grayBuffer.IccProfile.Should().Equal(Gray);
        blueBuffer.IccProfile.Should().Equal(WideRgb);
        grayBuffer.Pixels.Take(4).ToArray().Should().Equal(new byte[] { 128, 128, 128, 255 });
        blueBuffer.Pixels.Take(4).ToArray().Should().Equal(new byte[] { Blue.R, Blue.G, Blue.B, 255 });
    }

    [Fact]
    public void An_explicit_image_profile_overrides_the_frame_profiles()
    {
        //Arrange
        using var tiff = GrayAndBluePages(grayFirst: true);
        using var image = Decode(tiff);
        image.Metadata.IccProfile = new IccProfile(Srgb);

        //Act
        RawPixelBuffer first = image.ToRawPixelBuffer(0);
        RawPixelBuffer second = image.ToRawPixelBuffer(1);
        using var cloned = image.Frames.CloneFrame(1);
        using var exported = image.Frames.ExportFrame(1);

        //Assert
        first.IccProfile.Should().Equal(Srgb);
        second.IccProfile.Should().Equal(Srgb);
        cloned.Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
        exported.Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    [InlineData(false, 1)]
    public void CloneFrame_takes_the_frame_profile(bool grayFirst, int index)
    {
        //Arrange
        using var tiff = GrayAndBluePages(grayFirst);
        using var image = Decode(tiff);
        var expected = image.Frames[index].Metadata.IccProfile.ToByteArray();

        //Act
        using Image<Rgba32> generic = image.Frames.CloneFrame(index);
        using Image nonGeneric = ((Image)image).Frames.CloneFrame(index);

        //Assert
        expected.Should().Equal(grayFirst == (index == 0) ? Gray : WideRgb);
        generic.Metadata.IccProfile.ToByteArray().Should().Equal(expected);
        nonGeneric.Metadata.IccProfile.ToByteArray().Should().Equal(expected);
        ReferenceEquals(generic.Metadata.IccProfile, image.Frames[index].Metadata.IccProfile).Should().BeFalse();
        image.Metadata.IccProfile.Should().BeNull();
    }

    [Theory]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, false)]
    [InlineData(false, 0, false)]
    [InlineData(false, 1, false)]
    [InlineData(true, 0, true)]
    [InlineData(false, 1, true)]
    public void ExportFrame_takes_the_frame_profile(bool grayFirst, int index, bool nonGeneric)
    {
        //Arrange
        using var tiff = GrayAndBluePages(grayFirst);
        using var image = Decode(tiff);
        var expected = grayFirst == (index == 0) ? Gray : WideRgb;

        //Act
        using Image exported = nonGeneric ? ((Image)image).Frames.ExportFrame(index) : image.Frames.ExportFrame(index);

        //Assert
        exported.Metadata.IccProfile.ToByteArray().Should().Equal(expected);
        image.Metadata.IccProfile.Should().BeNull();
        image.Frames.Count.Should().Be(1);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void A_whole_image_JPEG_XL_save_of_pages_with_different_profiles_writes_no_profile(bool grayFirst, bool lossless)
    {
        //Arrange
        using var tiff = GrayAndBluePages(grayFirst);
        using var image = Decode(tiff);
        using var output = new MemoryStream();

        //Act
        image.Save(output, new JxlEncoder { Lossless = lossless });
        output.Position = 0;
        using var decoded = Image.Load<Rgba32>(output);

        //Assert: no profile was written (the decoder may synthesize an RGB profile from the enumerated encoding)
        ReadJxlHeader(output.ToArray()).Color.WantIcc.Should().BeFalse();
        if (decoded.Metadata.IccProfile != null)
        {
            IccColorSpaceTestProfiles.ColorSpaceOf(decoded.Metadata.IccProfile.ToByteArray()).Should().Be("RGB ");
            decoded.Metadata.IccProfile.ToByteArray().Should().NotEqual(WideRgb);
        }

        decoded.Frames.Count.Should().Be(2);
        if (lossless)
        {
            decoded.Frames[grayFirst ? 0 : 1][0, 0].Should().Be(new Rgba32(128, 128, 128, 255));
            decoded.Frames[grayFirst ? 1 : 0][0, 0].Should().Be(Blue);
        }
    }

    [Fact]
    public void The_exported_blue_page_saves_as_JPEG_XL_with_its_own_profile()
    {
        //Arrange
        using var tiff = GrayAndBluePages(grayFirst: true);
        using var image = Decode(tiff);
        using var blue = image.Frames.ExportFrame(1);
        using var output = new MemoryStream();

        //Act
        blue.Save(output, new JxlEncoder { Lossless = true });
        output.Position = 0;
        using var decoded = Image.Load<Rgba32>(output);

        //Assert
        decoded.Metadata.IccProfile.ToByteArray().Should().Equal(WideRgb);
        decoded[0, 0].Should().Be(Blue);
    }

    [Fact]
    public void The_exported_second_page_saves_as_PNG_with_its_own_profile()
    {
        //Arrange
        using var tiff = TwoRgbPages(Srgb, WideRgb);
        using var image = Decode(tiff);
        using var second = image.Frames.ExportFrame(1);
        using var output = new MemoryStream();

        //Act
        second.Save(output, new PngEncoder());

        //Assert
        var iccp = PngTestFile.ParseChunks(output.ToArray()).Single(c => c.Type == "iCCP").Data;
        var zero = Array.IndexOf(iccp, (byte)0);
        PngTestFile.Inflate(iccp.AsSpan(zero + 2).ToArray()).Should().Equal(WideRgb);
    }
}
