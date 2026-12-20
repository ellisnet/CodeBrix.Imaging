using System;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Film;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

//Covers ViewTransformOptions.IccProfile: a caller-supplied profile replaces the automatic one; pixels never change
public class ViewTransformOptionsIccProfileTests
{
    private static float[] Film(int width, int height)
    {
        float[] film = new float[width * height * 4];
        for (int i = 0; i < film.Length; i += 4)
        {
            film[i] = (i % 97) / 40f;
            film[i + 1] = (i % 53) / 30f;
            film[i + 2] = (i % 31) / 20f;
            film[i + 3] = 1f;
        }

        return film;
    }

    private static Image Run(DisplayEncoding display, IccProfile profile)
        => ViewTransform.AgX(new SceneLinearFilm(Film(9, 7), 9, 7), new AgxOptions { Display = display, IccProfile = profile });

    private static byte[] CustomProfile()
        => JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 0, WhitePoint = 1, Primaries = 9, TransferFunction = 13 }, "Custom output");

    [Fact]
    public void IccProfile_is_null_by_default()
        => new ViewTransformOptions().IccProfile.Should().BeNull();

    [Theory]
    [InlineData(DisplayEncoding.Srgb)]
    [InlineData(DisplayEncoding.DisplayP3)]
    public void IccProfile_replaces_the_automatic_profile_with_a_copy(DisplayEncoding display)
    {
        //Arrange
        byte[] bytes = CustomProfile();
        var profile = new IccProfile(bytes);

        //Act
        using Image image = Run(display, profile);

        //Assert
        image.Metadata.IccProfile.Should().NotBeNull();
        ReferenceEquals(image.Metadata.IccProfile, profile).Should().BeFalse();
        image.Metadata.IccProfile.ToByteArray().Should().Equal(bytes);
    }

    [Theory]
    [InlineData(DisplayEncoding.Srgb)]
    [InlineData(DisplayEncoding.DisplayP3)]
    public void IccProfile_never_changes_the_pixels(DisplayEncoding display)
    {
        //Arrange
        var profile = new IccProfile(CustomProfile());

        //Act
        using Image automatic = Run(display, null);
        using Image supplied = Run(display, profile);

        //Assert
        supplied.ToRawPixelBuffer().Pixels.Should().Equal(automatic.ToRawPixelBuffer().Pixels);
    }

    [Fact]
    public void IccProfile_null_keeps_the_automatic_profiles()
    {
        //Act
        using Image srgb = Run(DisplayEncoding.Srgb, null);
        using Image p3 = Run(DisplayEncoding.DisplayP3, null);

        //Assert
        srgb.Metadata.IccProfile.Should().BeNull();
        p3.Metadata.IccProfile.Should().NotBeNull();
    }
}
