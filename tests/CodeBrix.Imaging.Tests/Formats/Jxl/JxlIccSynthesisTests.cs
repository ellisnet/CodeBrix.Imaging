using System;
using System.Buffers.Binary;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Jxl;

public class JxlIccSynthesisTests
{
    private static JxlColorEncoding DisplayP3() => new() { ColorSpace = 0, WhitePoint = 1, Primaries = 11, TransferFunction = 13 };

    //Reads the text of the 'desc' tag straight from the tag table (ICC.1 multiLocalizedUnicodeType, first record).
    private static string Description(byte[] profile)
    {
        uint count = BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(128));
        for (int i = 0; i < count; i++)
        {
            int entry = 132 + (12 * i);
            if (BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(entry)) != 0x64657363)
            {
                continue;
            }

            int offset = (int)BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(entry + 4));
            BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(offset)).Should().Be(0x6d6c7563U);
            int length = (int)BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(offset + 20));
            int start = (int)BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(offset + 24));
            return Encoding.BigEndianUnicode.GetString(profile, offset + start, length);
        }

        throw new InvalidOperationException("The profile has no 'desc' tag.");
    }

    [Fact]
    public void Create_without_a_description_keeps_the_bytes_of_the_unchanged_synthesizer()
    {
        //Arrange: SHA-256 of the Display P3 profile as the synthesizer wrote it before the description parameter existed.
        const string expected = "28ce5d40fd69fcd751629e5b48d789d33e1a24f0a42104160807fca54378cbc2";

        //Act
        byte[] profile = JxlIccSynthesis.Create(DisplayP3());

        //Assert
        profile.Length.Should().Be(652);
        Convert.ToHexStringLower(SHA256.HashData(profile)).Should().Be(expected);
        JxlIccSynthesis.Create(DisplayP3(), null).Should().Equal(profile);
        Description(profile).Should().Be("CodeBrix JPEG XL RGB WP1 P11 TF13");
    }

    [Theory]
    [InlineData(0U, 13U)]
    [InlineData(1U, 13U)]
    [InlineData(0U, 16U)]
    [InlineData(0U, 8U)]
    public void Create_with_a_null_description_is_the_default_output(uint colorSpace, uint transfer)
    {
        //Arrange
        JxlColorEncoding encoding = new() { ColorSpace = colorSpace, TransferFunction = transfer };

        //Act
        byte[] defaultProfile = JxlIccSynthesis.Create(encoding);
        byte[] nullDescription = JxlIccSynthesis.Create(encoding, null);

        //Assert
        nullDescription.Should().Equal(defaultProfile);
    }

    [Fact]
    public void Create_with_a_description_writes_it_to_the_desc_tag_and_the_profile_still_parses()
    {
        //Arrange
        byte[] reference = JxlIccSynthesis.Create(DisplayP3());

        //Act
        byte[] profile = JxlIccSynthesis.Create(DisplayP3(), "Display P3");

        //Assert
        Description(profile).Should().Be("Display P3");
        BinaryPrimitives.ReadUInt32BigEndian(profile).Should().Be((uint)profile.Length);
        IccProfile parsed = new(profile);
        parsed.CheckIsValid().Should().BeTrue();
        parsed.Header.DataColorSpace.Should().Be(IccColorSpaceType.Rgb);
        IccTagDataEntry[] entries = parsed.Entries;
        entries.Select(e => e.TagSignature).Should().Equal(new IccProfile(reference).Entries.Select(e => e.TagSignature));
        var description = (IccMultiLocalizedUnicodeTagDataEntry)entries.Single(e => e.TagSignature == IccProfileTag.ProfileDescription);
        description.Texts.Single().Text.Should().Be("Display P3");

        //Every tag other than the description keeps its data.
        new IccProfile(reference).Entries.Where(e => e.TagSignature != IccProfileTag.ProfileDescription)
            .Should().Equal(entries.Where(e => e.TagSignature != IccProfileTag.ProfileDescription));
    }
}
