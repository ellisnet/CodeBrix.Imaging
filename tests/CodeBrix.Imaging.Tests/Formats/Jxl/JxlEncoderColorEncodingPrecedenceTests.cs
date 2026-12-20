using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.Imaging.Formats.Jxl;
using CodeBrix.Imaging.Formats.Jxl.Bitstream;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Container;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Jxl;

//Covers JxlEncoder.ColorEncoding when the image also carries an ICC profile (JxlEncoderCore and JxlRawEncoder):
//the explicit enumerated encoding describes the samples and wins; the profile is not written and nothing is converted.
public class JxlEncoderColorEncodingPrecedenceTests
{
    private const int Width = 13;
    private const int Height = 7;

    private static JxlColorEncoding DisplayP3Header() => new() { ColorSpace = 0, WhitePoint = 1, Primaries = 11, TransferFunction = 13 };

    private static JxlColorEncodingInfo DisplayP3Info() => new() { WhitePoint = 1, Primaries = 11, TransferFunction = 13 };

    //The profile the view transform attaches to Display P3 output (with its own description, so it can be told apart
    //from the profile the decoder synthesizes from an enumerated encoding).
    private static byte[] DisplayP3Profile() => JxlIccSynthesis.Create(DisplayP3Header(), "Display P3");

    private static Image<Rgba32> CreatePattern()
    {
        var image = new Image<Rgba32>(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                image[x, y] = new Rgba32((byte)((x * 19) + 4), (byte)((y * 37) + 9), (byte)((x * y * 11) + 2), (byte)(255 - (x * 7) - y));
            }
        }

        return image;
    }

    private static byte[] Encode(Image image, JxlEncoder encoder)
    {
        using MemoryStream output = new();
        image.Save(output, encoder);
        return output.ToArray();
    }

    private static JxlImageHeader ReadHeader(byte[] encoded)
    {
        using MemoryStream input = new(encoded);
        using JxlCodestreamStream codestream = new(input, 1 << 20, false, TestContext.Current.CancellationToken);
        return JxlImageHeader.Read(new JxlBitReader(codestream, TestContext.Current.CancellationToken), 1 << 20, 1 << 20);
    }

    private static void AssertDisplayP3Enumerated(JxlColorEncoding color)
    {
        color.WantIcc.Should().BeFalse();
        color.ColorSpace.Should().Be(0U);
        color.WhitePoint.Should().Be(1U);
        color.Primaries.Should().Be(11U);
        color.TransferFunction.Should().Be(13U);
    }

    [Fact]
    public void Encode_with_color_encoding_and_a_display_p3_profile_writes_the_enumerated_encoding_and_keeps_the_pixels()
    {
        //Arrange
        using Image<Rgba32> source = CreatePattern();
        byte[] profile = DisplayP3Profile();
        source.Metadata.IccProfile = new IccProfile(profile);

        //Act
        byte[] encoded = Encode(source, new JxlEncoder { Lossless = true, ColorEncoding = DisplayP3Info() });
        using Image<Rgba32> decoded = Image.Load<Rgba32>(encoded);

        //Assert
        AssertDisplayP3Enumerated(ReadHeader(encoded).Color);
        //The decoder synthesizes its profile from the enumerated encoding: the default description, not "Display P3".
        decoded.Metadata.IccProfile.ToByteArray().Should().Equal(JxlIccSynthesis.Create(DisplayP3Header()));
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                decoded[x, y].Should().Be(source[x, y]);
            }
        }

        //The image's own profile is left alone.
        source.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Encode_with_color_encoding_writes_the_same_bytes_as_the_image_without_its_profile(bool lossless)
    {
        //Arrange
        using Image<Rgba32> withProfile = CreatePattern();
        withProfile.Metadata.IccProfile = new IccProfile(DisplayP3Profile());
        using Image<Rgba32> withoutProfile = CreatePattern();

        //Act
        byte[] actual = Encode(withProfile, new JxlEncoder { Lossless = lossless, ColorEncoding = DisplayP3Info() });
        byte[] expected = Encode(withoutProfile, new JxlEncoder { Lossless = lossless, ColorEncoding = DisplayP3Info() });

        //Assert
        actual.Should().Equal(expected);
        AssertDisplayP3Enumerated(ReadHeader(actual).Color);
    }

    [Fact]
    public async Task EncodeAsync_with_color_encoding_and_an_icc_profile_writes_the_enumerated_encoding()
    {
        //Arrange
        using Image<Rgba32> withProfile = CreatePattern();
        withProfile.Metadata.IccProfile = new IccProfile(DisplayP3Profile());
        using Image<Rgba32> withoutProfile = CreatePattern();
        JxlEncoder encoder = new() { Lossless = true, ColorEncoding = DisplayP3Info() };
        using MemoryStream output = new();

        //Act
        await encoder.EncodeAsync(withProfile, output, TestContext.Current.CancellationToken);

        //Assert
        output.ToArray().Should().Equal(Encode(withoutProfile, encoder));
    }

    [Fact]
    public void Encode_with_color_encoding_ignores_a_grayscale_profile_on_rgb_samples()
    {
        //Arrange: a GRAY profile on colourful RGB samples is left out without ColorEncoding; with it, the profile is not used either.
        using Image<Rgba32> withProfile = CreatePattern();
        withProfile.Metadata.IccProfile = new IccProfile(JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 1 }));
        using Image<Rgba32> withoutProfile = CreatePattern();

        //Act
        byte[] actual = Encode(withProfile, new JxlEncoder { Lossless = true, ColorEncoding = DisplayP3Info() });

        //Assert
        actual.Should().Equal(Encode(withoutProfile, new JxlEncoder { Lossless = true, ColorEncoding = DisplayP3Info() }));
    }

    [Fact]
    public void Encode_without_color_encoding_still_embeds_the_icc_profile()
    {
        //Arrange
        using Image<Rgba32> source = CreatePattern();
        byte[] profile = DisplayP3Profile();
        source.Metadata.IccProfile = new IccProfile(profile);

        //Act
        byte[] encoded = Encode(source, new JxlEncoder { Lossless = true });
        using Image<Rgba32> decoded = Image.Load<Rgba32>(encoded);

        //Assert
        ReadHeader(encoded).Color.WantIcc.Should().BeTrue();
        decoded.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }

    [Fact]
    public void Encode_with_color_encoding_still_refuses_an_invalid_encoding_when_a_profile_is_present()
    {
        //Arrange
        using Image<Rgba32> source = CreatePattern();
        source.Metadata.IccProfile = new IccProfile(DisplayP3Profile());
        using MemoryStream output = new();

        //Act
        Action act = () => source.Save(output, new JxlEncoder { ColorEncoding = new JxlColorEncodingInfo { TransferFunction = 99 } });

        //Assert
        act.Should().Throw<ArgumentException>();
        output.Length.Should().Be(0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EncodeRaw_with_color_encoding_writes_the_same_bytes_as_the_raw_image_without_its_profile(bool lossless)
    {
        //Arrange
        using JxlRawImage withProfile = CreateRaw();
        withProfile.Metadata.IccProfile = new IccProfile(DisplayP3Profile());
        withProfile.Encoding.ColorEncoding = DisplayP3Info();
        using JxlRawImage withoutProfile = CreateRaw();
        withoutProfile.Encoding.ColorEncoding = DisplayP3Info();

        //Act
        byte[] actual = EncodeRaw(withProfile, lossless);
        byte[] expected = EncodeRaw(withoutProfile, lossless);

        //Assert
        actual.Should().Equal(expected);
        AssertDisplayP3Enumerated(ReadHeader(actual).Color);
    }

    private static JxlRawImage CreateRaw()
    {
        JxlRawPlane[] planes = new JxlRawPlane[3];
        for (int c = 0; c < 3; c++)
        {
            float[] samples = new float[Width * Height];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    samples[(y * Width) + x] = .15f + (c * .1f) + (x / 1000f) + (y / 400f);
                }
            }

            planes[c] = JxlRawPlane.FromFloats(Width, Height, samples, c);
        }

        return new JxlRawImage(Width, Height, [new JxlRawFrame(planes)]);
    }

    private static byte[] EncodeRaw(JxlRawImage image, bool lossless)
    {
        using MemoryStream output = new();
        new JxlEncoder { Lossless = lossless }.EncodeRaw(image, output, cancellationToken: TestContext.Current.CancellationToken);
        return output.ToArray();
    }
}
