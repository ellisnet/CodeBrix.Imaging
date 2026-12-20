using System;
using System.Text;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Internal;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class DisplayEncodingIccProfilesTests
{
    [Theory]
    [InlineData(DisplayEncoding.Srgb)]
    [InlineData(DisplayEncoding.Other)]
    public void Create_returns_null_for_srgb_and_unknown_encodings(DisplayEncoding encoding)
    {
        //Arrange

        //Act
        byte[] profile = DisplayEncodingIccProfiles.Create(encoding);

        //Assert
        profile.Should().BeNull();
    }

    [Fact]
    public void Create_returns_a_fresh_copy_of_the_display_p3_profile_each_time()
    {
        //Arrange
        byte[] first = DisplayEncodingIccProfiles.Create(DisplayEncoding.DisplayP3);

        //Act
        first[200] ^= 0xFF;
        byte[] second = DisplayEncodingIccProfiles.Create(DisplayEncoding.DisplayP3);
        byte[] third = DisplayEncodingIccProfiles.Create(DisplayEncoding.DisplayP3);

        //Assert
        second.Should().NotBeSameAs(third);
        second.Should().Equal(third);
        second[200].Should().NotBe(first[200]);
    }

    [Fact]
    public void AttachTo_keeps_an_explicit_profile()
    {
        //Arrange
        IccProfile explicitProfile = new(DisplayEncodingIccProfiles.Create(DisplayEncoding.DisplayP3));
        ImageMetadata metadata = new() { IccProfile = explicitProfile };

        //Act
        DisplayEncodingIccProfiles.AttachTo(metadata, DisplayEncoding.DisplayP3);

        //Assert
        metadata.IccProfile.Should().BeSameAs(explicitProfile);
    }

    [Fact]
    public void AttachTo_sets_the_display_p3_profile_when_none_is_set()
    {
        //Arrange
        ImageMetadata metadata = new();

        //Act
        DisplayEncodingIccProfiles.AttachTo(metadata, DisplayEncoding.DisplayP3);

        //Assert
        metadata.IccProfile.ToByteArray().Should().Equal(DisplayEncodingIccProfiles.Create(DisplayEncoding.DisplayP3));
    }

    [Theory]
    [InlineData(DisplayEncoding.Srgb)]
    [InlineData(DisplayEncoding.Other)]
    public void AttachTo_leaves_the_profile_null_for_srgb_and_unknown_encodings(DisplayEncoding encoding)
    {
        //Arrange
        ImageMetadata metadata = new();

        //Act
        DisplayEncodingIccProfiles.AttachTo(metadata, encoding);

        //Assert
        metadata.IccProfile.Should().BeNull();
    }

    [Fact]
    public void Create_names_the_display_p3_profile_Display_P3()
    {
        //Arrange
        byte[] name = Encoding.BigEndianUnicode.GetBytes("Display P3");

        //Act
        byte[] profile = DisplayEncodingIccProfiles.Create(DisplayEncoding.DisplayP3);

        //Assert
        profile.AsSpan().IndexOf(name).Should().BeGreaterThan(0);
        new IccProfile(profile).CheckIsValid().Should().BeTrue();
    }
}
