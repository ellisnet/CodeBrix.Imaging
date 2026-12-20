using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//Covers the ICC profile the TIFF encoder writes on each page: the image's profile when it has one, otherwise the
//frame's own, and only when it suits the photometric interpretation written. The written files are inspected IFD by
//IFD with a reader written from the TIFF 6.0 specification (tag 34675, InterColorProfile), not the library's decoder.
public class TiffEncoderIccProfileTests
{
    private const ushort IccProfileTag = 34675;

    private static readonly byte[] Gray = IccColorSpaceTestProfiles.Gray;
    private static readonly byte[] Srgb = IccColorSpaceTestProfiles.Srgb;
    private static readonly byte[] WideRgb = IccColorSpaceTestProfiles.WideRgb;

    private static byte[] Save(Image image, TiffEncoder encoder = null)
    {
        using var output = new MemoryStream();
        image.Save(output, encoder ?? new TiffEncoder());
        return output.ToArray();
    }

    //The InterColorProfile bytes of every IFD in a classic TIFF, in page order (null for a page without the tag).
    private static List<byte[]> PageProfiles(byte[] tiff)
    {
        var little = tiff[0] == (byte)'I';
        ushort U16(int offset) => little ? BinaryPrimitives.ReadUInt16LittleEndian(tiff.AsSpan(offset)) : BinaryPrimitives.ReadUInt16BigEndian(tiff.AsSpan(offset));
        uint U32(int offset) => little ? BinaryPrimitives.ReadUInt32LittleEndian(tiff.AsSpan(offset)) : BinaryPrimitives.ReadUInt32BigEndian(tiff.AsSpan(offset));

        U16(2).Should().Be(42);
        var pages = new List<byte[]>();
        var ifd = (int)U32(4);
        while (ifd != 0)
        {
            int count = U16(ifd);
            byte[] profile = null;
            for (var i = 0; i < count; i++)
            {
                var entry = ifd + 2 + (12 * i);
                if (U16(entry) == IccProfileTag)
                {
                    U16(entry + 2).Should().Be(7);
                    var length = (int)U32(entry + 4);
                    var start = length <= 4 ? entry + 8 : (int)U32(entry + 8);
                    profile = tiff.AsSpan(start, length).ToArray();
                }
            }

            pages.Add(profile);
            ifd = (int)U32(ifd + 2 + (12 * count));
        }

        return pages;
    }

    private static Image<Rgba32> TwoFrames(Rgba32 first, Rgba32 second)
    {
        var image = new Image<Rgba32>(4, 3, first);
        using var other = new Image<Rgba32>(4, 3, second);
        image.Frames.AddFrame(other.Frames.RootFrame);
        return image;
    }

    [Fact]
    public void Each_page_gets_its_own_frame_profile_when_the_image_has_none()
    {
        //Arrange
        using var image = TwoFrames(new Rgba32(200, 30, 40, 255), new Rgba32(10, 20, 220, 255));
        image.Frames[0].Metadata.IccProfile = new IccProfile(Srgb);
        image.Frames[1].Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var tiff = Save(image);
        using var decoded = Image.Load<Rgba32>(tiff);

        //Assert
        var pages = PageProfiles(tiff);
        pages.Count.Should().Be(2);
        pages[0].Should().Equal(Srgb);
        pages[1].Should().Equal(WideRgb);
        decoded.Metadata.IccProfile.Should().BeNull();
        decoded.Frames[0].Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
        decoded.Frames[1].Metadata.IccProfile.ToByteArray().Should().Equal(WideRgb);
    }

    [Fact]
    public void A_page_without_a_profile_is_written_untagged()
    {
        //Arrange
        using var image = TwoFrames(new Rgba32(200, 30, 40, 255), new Rgba32(10, 20, 220, 255));
        image.Frames[1].Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var pages = PageProfiles(Save(image));

        //Assert
        pages[0].Should().BeNull();
        pages[1].Should().Equal(WideRgb);
    }

    [Fact]
    public void A_common_image_profile_is_written_on_every_page_and_promoted_again_on_load()
    {
        //Arrange
        using var image = TwoFrames(new Rgba32(200, 30, 40, 255), new Rgba32(10, 20, 220, 255));
        image.Metadata.IccProfile = new IccProfile(Srgb);

        //Act
        var tiff = Save(image);
        using var decoded = Image.Load<Rgba32>(tiff);

        //Assert
        var pages = PageProfiles(tiff);
        pages[0].Should().Equal(Srgb);
        pages[1].Should().Equal(Srgb);
        decoded.Metadata.IccProfile.ToByteArray().Should().Equal(Srgb);
    }

    [Fact]
    public void An_explicit_image_profile_wins_over_the_frame_profiles()
    {
        //Arrange
        using var image = TwoFrames(new Rgba32(200, 30, 40, 255), new Rgba32(10, 20, 220, 255));
        image.Frames[0].Metadata.IccProfile = new IccProfile(Srgb);
        image.Frames[1].Metadata.IccProfile = new IccProfile(WideRgb);
        image.Metadata.IccProfile = new IccProfile(Srgb);

        //Act
        var pages = PageProfiles(Save(image));

        //Assert
        pages[0].Should().Equal(Srgb);
        pages[1].Should().Equal(Srgb);
    }

    [Fact]
    public void A_decoded_TIFF_with_different_page_profiles_saves_each_page_profile_back()
    {
        //Arrange
        var source = TestTiffBuilder.Build(
            false,
            TestTiffBuilder.Gray8(4, 3, new byte[12]).AddUndefined(IccProfileTag, Gray),
            TestTiffBuilder.Gray8(4, 3, new byte[12]).AddUndefined(IccProfileTag, IccColorSpaceTestProfiles.GrayLinear));
        using var image = Image.Load<Rgba32>(source);

        //Act
        var pages = PageProfiles(Save(image, new TiffEncoder { BitsPerPixel = TiffBitsPerPixel.Bit8, PhotometricInterpretation = TiffPhotometricInterpretation.BlackIsZero }));

        //Assert
        pages[0].Should().Equal(Gray);
        pages[1].Should().Equal(IccColorSpaceTestProfiles.GrayLinear);
    }

    [Fact]
    public void A_GRAY_profile_is_not_written_on_an_RGB_page()
    {
        //Arrange
        using var image = new Image<Rgba32>(4, 3, new Rgba32(90, 90, 90, 255));
        image.Metadata.IccProfile = new IccProfile(Gray);

        //Act
        var pages = PageProfiles(Save(image, new TiffEncoder { PhotometricInterpretation = TiffPhotometricInterpretation.Rgb }));

        //Assert
        pages[0].Should().BeNull();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(Gray);
    }

    [Fact]
    public void An_RGB_profile_is_not_written_on_a_grayscale_page()
    {
        //Arrange
        using var image = new Image<L8>(4, 3, new L8(90));
        image.Metadata.IccProfile = new IccProfile(Srgb);

        //Act
        var pages = PageProfiles(Save(image));

        //Assert
        pages[0].Should().BeNull();
    }

    [Fact]
    public void A_frame_profile_of_another_colour_space_is_not_written()
    {
        //Arrange: an RGB profile relabelled as CMYK, on an RGB page
        var cmyk = (byte[])Srgb.Clone();
        "CMYK"u8.CopyTo(cmyk.AsSpan(16));
        using var image = TwoFrames(new Rgba32(200, 30, 40, 255), new Rgba32(10, 20, 220, 255));
        image.Frames[0].Metadata.IccProfile = new IccProfile(cmyk);
        image.Frames[1].Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var pages = PageProfiles(Save(image, new TiffEncoder { PhotometricInterpretation = TiffPhotometricInterpretation.Rgb }));

        //Assert
        pages[0].Should().BeNull();
        pages[1].Should().Equal(WideRgb);
    }

    [Theory]
    [InlineData(TiffPhotometricInterpretation.BlackIsZero)]
    [InlineData(TiffPhotometricInterpretation.WhiteIsZero)]
    public void A_GRAY_profile_is_written_on_a_grayscale_page(TiffPhotometricInterpretation photometric)
    {
        //Arrange
        using var image = new Image<L8>(4, 3, new L8(90));
        image.Metadata.IccProfile = new IccProfile(Gray);

        //Act
        var pages = PageProfiles(Save(image, new TiffEncoder { BitsPerPixel = TiffBitsPerPixel.Bit8, PhotometricInterpretation = photometric }));

        //Assert
        pages[0].Should().Equal(Gray);
    }

    [Theory]
    [InlineData(TiffPhotometricInterpretation.Rgb, TiffBitsPerPixel.Bit24)]
    [InlineData(TiffPhotometricInterpretation.PaletteColor, TiffBitsPerPixel.Bit8)]
    public void An_RGB_profile_is_written_on_a_colour_page(TiffPhotometricInterpretation photometric, TiffBitsPerPixel bitsPerPixel)
    {
        //Arrange
        using var image = new Image<Rgba32>(4, 3, new Rgba32(200, 30, 40, 255));
        image.Metadata.IccProfile = new IccProfile(WideRgb);

        //Act
        var pages = PageProfiles(Save(image, new TiffEncoder { BitsPerPixel = bitsPerPixel, PhotometricInterpretation = photometric }));

        //Assert
        pages[0].Should().Equal(WideRgb);
    }
}
