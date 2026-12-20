using System;
using System.Buffers.Binary;
using System.Linq;
using System.Numerics;
using CodeBrix.Imaging.ColorSpaces.Icc;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Film;
using CodeBrix.Imaging.ViewTransforms.Providers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

//Covers the ICC profile ViewTransform attaches to its output image for each DisplayEncoding, checked against
//independent Display P3 reference values (SMPTE EG 432-1 primaries, D65 white, IEC 61966-2-1 curve, Bradford to D50)
public class ViewTransformIccProfileTests
{
    //The Bradford D65 -> D50 adaptation matrix (ICC.1:2010 Annex E; the same matrix every v4 sRGB profile carries)
    private static readonly double[] BradfordD65ToD50 =
    {
        1.0478112, 0.0228866, -0.0501270,
        0.0295424, 0.9904844, -0.0170491,
        -0.0092345, 0.0150436, 0.7521316,
    };

    //Linear Display P3 -> linear sRGB (both D65), derived from the two sets of primaries
    private static readonly double[] P3ToSrgbLinear =
    {
        1.2249401, -0.2249404, 0.0,
        -0.0420569, 1.0420571, 0.0,
        -0.0196376, -0.0786361, 1.0982735,
    };

    private static float[] RandomFilm(int width, int height, int seed)
    {
        Random random = new(seed);
        float[] film = new float[width * height * 4];
        for (int i = 0; i < film.Length; i++)
        {
            film[i] = (float)(Math.Pow(2, (random.NextDouble() * 18) - 10) * random.NextDouble());
        }

        for (int i = 3; i < film.Length; i += 4)
        {
            film[i] = (float)random.NextDouble();
        }

        film[3] = 0f;
        return film;
    }

    private static Image RunAgx(DisplayEncoding display, OutputBitDepth bitDepth = OutputBitDepth.Bits8, AlphaOutput alpha = AlphaOutput.Straight)
        => ViewTransform.AgX(new SceneLinearFilm(RandomFilm(9, 7, 11), 9, 7), new AgxOptions { Display = display, BitDepth = bitDepth, Alpha = alpha });

    private static byte[] PixelBytes(Image image)
        => image.ToRawPixelBuffer(image.PixelType.BitsPerPixel == 64 ? RawPixelLayout.Rgba16161616 : RawPixelLayout.Rgba8888).Pixels;

    private static byte[] DisplayP3ProfileBytes()
    {
        using Image image = RunAgx(DisplayEncoding.DisplayP3);
        return image.Metadata.IccProfile.ToByteArray();
    }

    //Reads a tag's data straight from the ICC tag table (ICC.1:2010 7.3), independent of the library's readers
    private static ReadOnlySpan<byte> RawTag(byte[] profile, IccProfileTag tag)
    {
        int count = (int)BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(128));
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> entry = profile.AsSpan(132 + (12 * i), 12);
            if (BinaryPrimitives.ReadUInt32BigEndian(entry) == (uint)tag)
            {
                return profile.AsSpan((int)BinaryPrimitives.ReadUInt32BigEndian(entry[4..]), (int)BinaryPrimitives.ReadUInt32BigEndian(entry[8..]));
            }
        }

        throw new InvalidOperationException($"Tag {tag} is missing.");
    }

    //Reads s15Fixed16Number values that follow an 8-byte type header (type signature + reserved); checks the type when given
    private static double[] S15Fixed16Values(ReadOnlySpan<byte> data, uint typeSignature, int count)
    {
        if (typeSignature != 0)
        {
            BinaryPrimitives.ReadUInt32BigEndian(data).Should().Be(typeSignature);
        }

        double[] values = new double[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = BinaryPrimitives.ReadInt32BigEndian(data[(8 + (4 * i))..]) / 65536.0;
        }

        return values;
    }

    private static T Entry<T>(IccProfile profile, IccProfileTag tag)
        where T : IccTagDataEntry
        => profile.Entries.Single(e => e.TagSignature == tag).Should().BeOfType<T>().Subject;

    private static double[] Invert(double[] m)
    {
        double det = (m[0] * ((m[4] * m[8]) - (m[5] * m[7]))) - (m[1] * ((m[3] * m[8]) - (m[5] * m[6]))) + (m[2] * ((m[3] * m[7]) - (m[4] * m[6])));
        return new[]
        {
            ((m[4] * m[8]) - (m[5] * m[7])) / det, ((m[2] * m[7]) - (m[1] * m[8])) / det, ((m[1] * m[5]) - (m[2] * m[4])) / det,
            ((m[5] * m[6]) - (m[3] * m[8])) / det, ((m[0] * m[8]) - (m[2] * m[6])) / det, ((m[2] * m[3]) - (m[0] * m[5])) / det,
            ((m[3] * m[7]) - (m[4] * m[6])) / det, ((m[1] * m[6]) - (m[0] * m[7])) / det, ((m[0] * m[4]) - (m[1] * m[3])) / det,
        };
    }

    private static (double X, double Y, double Z) Apply(double[] m, double x, double y, double z)
        => ((m[0] * x) + (m[1] * y) + (m[2] * z), (m[3] * x) + (m[4] * y) + (m[5] * z), (m[6] * x) + (m[7] * y) + (m[8] * z));

    private static void ShouldHaveChromaticity((double X, double Y, double Z) xyz, double x, double y)
    {
        double sum = xyz.X + xyz.Y + xyz.Z;
        (xyz.X / sum).Should().BeApproximately(x, 0.0005);
        (xyz.Y / sum).Should().BeApproximately(y, 0.0005);
    }

    //Reports a different encoding than the transform it wraps, so the same pixels can be produced with and without a profile
    private sealed class ReportedAs(IColorTransform inner, DisplayEncoding encoding) : IColorTransform
    {
        public string ProviderId => inner.ProviderId;

        public string Name => inner.Name;

        public DisplayEncoding OutputEncoding => encoding;

        public void Apply(Span<float> pixels, int width, int height, int stride) => inner.Apply(pixels, width, height, stride);
    }

    [Theory]
    [InlineData(OutputBitDepth.Bits8, AlphaOutput.Straight)]
    [InlineData(OutputBitDepth.Bits8, AlphaOutput.Premultiplied)]
    [InlineData(OutputBitDepth.Bits16, AlphaOutput.Straight)]
    [InlineData(OutputBitDepth.Bits16, AlphaOutput.Premultiplied)]
    public void AgX_display_p3_output_carries_an_rgb_display_icc_profile(OutputBitDepth bitDepth, AlphaOutput alpha)
    {
        //Arrange

        //Act
        using Image image = RunAgx(DisplayEncoding.DisplayP3, bitDepth, alpha);

        //Assert
        IccProfile profile = image.Metadata.IccProfile;
        profile.Should().NotBeNull();
        profile.CheckIsValid().Should().BeTrue();
        profile.Header.Class.Should().Be(IccProfileClass.DisplayDevice);
        profile.Header.DataColorSpace.Should().Be(IccColorSpaceType.Rgb);
        profile.Header.ProfileConnectionSpace.Should().Be(IccColorSpaceType.CieXyz);
        profile.Header.Version.Major.Should().BeOneOf(2, 4);
        profile.Header.PcsIlluminant.X.Should().BeApproximately(0.9642f, 0.0001f);
        profile.Header.PcsIlluminant.Y.Should().BeApproximately(1.0f, 0.0001f);
        profile.Header.PcsIlluminant.Z.Should().BeApproximately(0.8249f, 0.0001f);
    }

    [Fact]
    public void Display_p3_profile_primaries_and_white_are_display_p3_once_the_d50_adaptation_is_undone()
    {
        //Arrange
        byte[] bytes = DisplayP3ProfileBytes();
        IccProfile profile = new(bytes);

        //Act
        double[] chad = S15Fixed16Values(RawTag(bytes, IccProfileTag.ChromaticAdaptation), 0x73663332, 9);
        Vector3 red = Entry<IccXyzTagDataEntry>(profile, IccProfileTag.RedMatrixColumn).Data[0];
        Vector3 green = Entry<IccXyzTagDataEntry>(profile, IccProfileTag.GreenMatrixColumn).Data[0];
        Vector3 blue = Entry<IccXyzTagDataEntry>(profile, IccProfileTag.BlueMatrixColumn).Data[0];
        Vector3 mediaWhite = Entry<IccXyzTagDataEntry>(profile, IccProfileTag.MediaWhitePoint).Data[0];
        double[] toD65 = Invert(chad);

        //Assert
        for (int i = 0; i < 9; i++)
        {
            chad[i].Should().BeApproximately(BradfordD65ToD50[i], 0.0005);
        }

        ShouldHaveChromaticity(Apply(toD65, red.X, red.Y, red.Z), 0.680, 0.320);
        ShouldHaveChromaticity(Apply(toD65, green.X, green.Y, green.Z), 0.265, 0.690);
        ShouldHaveChromaticity(Apply(toD65, blue.X, blue.Y, blue.Z), 0.150, 0.060);
        ShouldHaveChromaticity(Apply(toD65, red.X + green.X + blue.X, red.Y + green.Y + blue.Y, red.Z + green.Z + blue.Z), 0.3127, 0.3290);
        (red.Y + green.Y + blue.Y).Should().BeApproximately(1f, 0.001f);
        mediaWhite.X.Should().BeApproximately(0.9642f, 0.0001f);
        mediaWhite.Y.Should().BeApproximately(1f, 0.0001f);
        mediaWhite.Z.Should().BeApproximately(0.8249f, 0.0001f);
    }

    [Theory]
    [InlineData(IccProfileTag.RedTrc)]
    [InlineData(IccProfileTag.GreenTrc)]
    [InlineData(IccProfileTag.BlueTrc)]
    public void Display_p3_profile_curve_is_the_piecewise_srgb_curve(IccProfileTag tag)
    {
        //Arrange
        byte[] bytes = DisplayP3ProfileBytes();

        //Act
        ReadOnlySpan<byte> curve = RawTag(bytes, tag);
        double[] parameters = S15Fixed16Values(curve[4..], 0, 5);

        //Assert (parametricCurveType 'para', function type 3: Y = (aX + b)^g for X >= d, Y = cX below)
        BinaryPrimitives.ReadUInt32BigEndian(curve).Should().Be(0x70617261u);
        BinaryPrimitives.ReadUInt16BigEndian(curve[8..]).Should().Be((ushort)3);
        parameters[0].Should().BeApproximately(2.4, 0.0001);
        parameters[1].Should().BeApproximately(1 / 1.055, 0.0001);
        parameters[2].Should().BeApproximately(0.055 / 1.055, 0.0001);
        parameters[3].Should().BeApproximately(1 / 12.92, 0.0001);
        parameters[4].Should().BeApproximately(0.04045, 0.0001);
    }

    [Theory]
    [InlineData(1f, 0f, 0f)]
    [InlineData(0f, 1f, 0f)]
    [InlineData(0f, 0f, 1f)]
    [InlineData(0.2f, 0.7f, 0.4f)]
    public void Display_p3_profile_converts_known_display_p3_values_to_the_expected_linear_srgb(float r, float g, float b)
    {
        //Arrange
        IccColorProfile profile = IccColorProfile.Read(DisplayP3ProfileBytes());
        double Decode(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        (double X, double Y, double Z) expected = Apply(P3ToSrgbLinear, Decode(r), Decode(g), Decode(b));
        float[] linear = new float[3];

        //Act
        IccColorProfile.LinearSrgb.FromXyz(profile.ToXyz(new[] { r, g, b }), linear);

        //Assert
        ((double)linear[0]).Should().BeApproximately(expected.X, 0.002);
        ((double)linear[1]).Should().BeApproximately(expected.Y, 0.002);
        ((double)linear[2]).Should().BeApproximately(expected.Z, 0.002);
    }

    [Fact]
    public void Display_p3_profile_maps_p3_white_to_the_d50_pcs_white_and_neutrals_to_the_same_srgb_neutral()
    {
        //Arrange
        IccColorProfile profile = IccColorProfile.Read(DisplayP3ProfileBytes());
        float[] srgb = new float[3];

        //Act
        Vector3 white = profile.ToXyz(new[] { 1f, 1f, 1f });
        IccColorProfile.Srgb.FromXyz(profile.ToXyz(new[] { 0.5f, 0.5f, 0.5f }), srgb);

        //Assert
        white.X.Should().BeApproximately(0.9642f, 0.001f);
        white.Y.Should().BeApproximately(1f, 0.001f);
        white.Z.Should().BeApproximately(0.8249f, 0.001f);
        srgb[0].Should().BeApproximately(0.5f, 0.002f);
        srgb[1].Should().BeApproximately(0.5f, 0.002f);
        srgb[2].Should().BeApproximately(0.5f, 0.002f);
    }

    [Theory]
    [InlineData(OutputBitDepth.Bits8, AlphaOutput.Straight)]
    [InlineData(OutputBitDepth.Bits8, AlphaOutput.Premultiplied)]
    [InlineData(OutputBitDepth.Bits16, AlphaOutput.Straight)]
    [InlineData(OutputBitDepth.Bits16, AlphaOutput.Premultiplied)]
    public void AgX_srgb_output_has_no_icc_profile(OutputBitDepth bitDepth, AlphaOutput alpha)
    {
        //Arrange

        //Act
        using Image image = RunAgx(DisplayEncoding.Srgb, bitDepth, alpha);

        //Assert
        image.Metadata.IccProfile.Should().BeNull();
        image.ToRawPixelBuffer().IccProfile.Should().BeNull();
    }

    [Fact]
    public void Apply_with_an_other_encoding_attaches_no_icc_profile()
    {
        //Arrange
        LutChain chain = new(new LutChainStage[] { new DisplayEncodingStage() }, DisplayEncoding.Other, "custom display");

        //Act
        using Image image = ViewTransform.Apply(new SceneLinearFilm(RandomFilm(4, 3, 5), 4, 3), chain);

        //Assert
        image.Metadata.ColorTransformTag.OutputEncoding.Should().Be(DisplayEncoding.Other);
        image.Metadata.IccProfile.Should().BeNull();
    }

    [Theory]
    [InlineData(DisplayEncoding.Srgb, OutputBitDepth.Bits8, AlphaOutput.Straight)]
    [InlineData(DisplayEncoding.Srgb, OutputBitDepth.Bits16, AlphaOutput.Premultiplied)]
    [InlineData(DisplayEncoding.DisplayP3, OutputBitDepth.Bits8, AlphaOutput.Straight)]
    [InlineData(DisplayEncoding.DisplayP3, OutputBitDepth.Bits8, AlphaOutput.Premultiplied)]
    [InlineData(DisplayEncoding.DisplayP3, OutputBitDepth.Bits16, AlphaOutput.Straight)]
    [InlineData(DisplayEncoding.DisplayP3, OutputBitDepth.Bits16, AlphaOutput.Premultiplied)]
    public void Apply_pixels_do_not_depend_on_the_attached_profile(DisplayEncoding display, OutputBitDepth bitDepth, AlphaOutput alpha)
    {
        //Arrange
        SceneLinearFilm film = new(RandomFilm(33, 17, 3), 33, 17);
        AgxColorTransform agx = new(AgxParameters.Default, AgxLook.None, display);
        ViewTransformOptions options = new() { BitDepth = bitDepth, Alpha = alpha };

        //Act
        using Image tagged = ViewTransform.Apply(film, agx, options);
        using Image untagged = ViewTransform.Apply(film, new ReportedAs(agx, DisplayEncoding.Other), options);

        //Assert
        untagged.Metadata.IccProfile.Should().BeNull();
        PixelBytes(tagged).Should().Equal(PixelBytes(untagged));
    }

    [Fact]
    public void AgX_display_p3_single_sample_keeps_the_bytes_of_the_unchanged_pipeline()
    {
        //Arrange (the 2026-12-20 review's sample: premultiplied film (0.25, 0.25, 0.25, 0.5), Display P3, no dither)
        SceneLinearFilm film = new(new[] { 0.25f, 0.25f, 0.25f, 0.5f }, 1, 1);

        //Act
        using Image straight = ViewTransform.AgX(film, new AgxOptions { Display = DisplayEncoding.DisplayP3, Dither = false });
        using Image premultiplied = ViewTransform.AgX(film, new AgxOptions { Display = DisplayEncoding.DisplayP3, Dither = false, Alpha = AlphaOutput.Premultiplied });

        //Assert
        straight.ToRawPixelBuffer().Pixels.Should().Equal(new byte[] { 0xA9, 0xA9, 0xA9, 0x80 });
        premultiplied.ToRawPixelBuffer().Pixels.Should().Equal(new byte[] { 0x55, 0x55, 0x55, 0x80 });
    }

    [Fact]
    public void Apply_resolved_display_p3_request_carries_the_display_p3_profile()
    {
        //Arrange
        ColorTransformRequest request = new() { ProviderId = ColorManagement.BuiltInAgxProviderId, Display = "Display P3" };
        byte[] expected = DisplayP3ProfileBytes();

        //Act
        using Image image = ViewTransform.Apply(new SceneLinearFilm(RandomFilm(4, 3, 5), 4, 3), request, ExternalProviderPolicy.PreferExternal);

        //Assert
        image.Metadata.ColorTransformTag.OutputEncoding.Should().Be(DisplayEncoding.DisplayP3);
        image.Metadata.IccProfile.ToByteArray().Should().Equal(expected);
    }

    [Fact]
    public void AgX_display_p3_profile_travels_with_Clone_and_ToRawPixelBuffer()
    {
        //Arrange
        using Image image = RunAgx(DisplayEncoding.DisplayP3);
        byte[] expected = image.Metadata.IccProfile.ToByteArray();

        //Act
        using Image clone = image.CloneAs<Rgba32>();
        RawPixelBuffer buffer = image.ToRawPixelBuffer();

        //Assert
        clone.Metadata.IccProfile.ToByteArray().Should().Equal(expected);
        buffer.IccProfile.Should().Equal(expected);
    }

    [Fact]
    public void AgX_display_p3_images_do_not_share_one_profile_instance()
    {
        //Arrange
        using Image first = RunAgx(DisplayEncoding.DisplayP3);
        using Image second = RunAgx(DisplayEncoding.DisplayP3);

        //Act
        first.Metadata.IccProfile = null;

        //Assert
        second.Metadata.IccProfile.Should().NotBeNull();
        second.Metadata.IccProfile.ToByteArray().Should().Equal(DisplayP3ProfileBytes());
    }

    [Fact]
    public void Premultiplied_output_handed_over_as_an_Associated_RawPixelBuffer_reads_back_as_the_straight_output()
    {
        //Arrange (the documented hand-over: build the buffer yourself, labelled Associated, with the image's profile)
        SceneLinearFilm film = new(RandomFilm(9, 7, 21), 9, 7);
        AgxOptions straightOptions = new() { Display = DisplayEncoding.DisplayP3, Dither = false };
        AgxOptions premultipliedOptions = new() { Display = DisplayEncoding.DisplayP3, Dither = false, Alpha = AlphaOutput.Premultiplied };
        using Image<Rgba32> straight = (Image<Rgba32>)ViewTransform.AgX(film, straightOptions);
        using Image<Rgba32> premultiplied = (Image<Rgba32>)ViewTransform.AgX(film, premultipliedOptions);
        byte[] bytes = new byte[premultiplied.Width * premultiplied.Height * 4];
        premultiplied.CopyPixelDataTo(bytes);
        RawPixelBuffer handOver = new(bytes, premultiplied.Width, premultiplied.Height, premultiplied.Width * 4, RawPixelLayout.Rgba8888,
            PixelAlphaRepresentation.Associated, premultiplied.Metadata.IccProfile?.ToByteArray());

        //Act
        using Image<Rgba32> readBack = Image.LoadPixelData<Rgba32>(handOver);

        //Assert
        readBack.Metadata.IccProfile.ToByteArray().Should().Equal(straight.Metadata.IccProfile.ToByteArray());
        for (int y = 0; y < straight.Height; y++)
        {
            for (int x = 0; x < straight.Width; x++)
            {
                Rgba32 expected = straight[x, y];
                Rgba32 actual = readBack[x, y];
                actual.A.Should().Be(expected.A);
                if (expected.A >= 32)
                {
                    //Premultiplying to 8 bits loses up to 255 / (2 * alpha) steps of colour precision
                    int tolerance = (int)Math.Ceiling(255.0 / (2 * expected.A)) + 1;
                    Math.Abs(actual.R - expected.R).Should().BeLessThanOrEqualTo(tolerance);
                    Math.Abs(actual.G - expected.G).Should().BeLessThanOrEqualTo(tolerance);
                    Math.Abs(actual.B - expected.B).Should().BeLessThanOrEqualTo(tolerance);
                }
            }
        }
    }
}
