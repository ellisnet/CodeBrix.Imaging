using System.IO;
using System.Linq;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.Tests.Formats.Jxl;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;

//Covers IccReader (and IccWriter for the round trips): tags that share one data element must each keep their own
//tag signature (ICC.1 7.3.1 allows several tag-table entries to point at the same data).
public class IccReaderTests
{
    private static byte[] Synthesized(uint colorSpace, uint primaries, uint transfer)
        => JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = colorSpace, WhitePoint = 1, Primaries = primaries, TransferFunction = transfer });

    private static byte[] Fixture(string name)
        => File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(JxlHeaderTests.ResourceRoot), "JxlSynthetic", "Color", name));

    private static byte[] Profile(string name) => name switch
    {
        "hand-written" => IccTestProfiles.SharedCurveProfile(),
        "srgb" => Synthesized(0, 1, 13),
        "display-p3" => Synthesized(0, 11, 13),
        "gray" => Synthesized(1, 1, 13),
        "bt2020-pq" => Synthesized(0, 9, 16),
        _ => Fixture(name),
    };

    [Fact]
    public void Read_gives_each_tag_sharing_one_curve_its_own_signature()
    {
        //Arrange
        byte[] bytes = IccTestProfiles.SharedCurveProfile();

        //Act
        IccProfile profile = new IccReader().Read(bytes);

        //Assert
        profile.Entries.Select(e => e.TagSignature).Should().Equal(
            IccProfileTag.RedTrc, IccProfileTag.GreenTrc, IccProfileTag.BlueTrc, IccProfileTag.MediaWhitePoint, IccProfileTag.ChromaticAdaptation);
        IccTagDataEntry[] curves = profile.Entries.Take(3).ToArray();
        curves.Should().AllSatisfy(c => c.Signature.Should().Be(IccTypeSignature.Curve));
        curves[1].Should().Be(curves[0]);
        curves[2].Should().Be(curves[0]);
    }

    [Fact]
    public void Entries_of_a_synthesized_rgb_profile_follow_the_tag_table()
    {
        //Arrange: the synthesizer points rTRC, gTRC and bTRC at one shared 'para' element.
        IccProfile profile = new(Synthesized(0, 11, 13));

        //Act
        IccProfileTag[] signatures = profile.Entries.Select(e => e.TagSignature).ToArray();

        //Assert
        signatures.Should().Equal(
            IccProfileTag.ProfileDescription, IccProfileTag.Copyright, IccProfileTag.MediaWhitePoint, IccProfileTag.ChromaticAdaptation,
            IccProfileTag.RedTrc, IccProfileTag.RedMatrixColumn, IccProfileTag.GreenTrc, IccProfileTag.GreenMatrixColumn,
            IccProfileTag.BlueTrc, IccProfileTag.BlueMatrixColumn);
    }

    [Theory]
    [InlineData("hand-written")]
    [InlineData("srgb")]
    [InlineData("display-p3")]
    [InlineData("gray")]
    [InlineData("bt2020-pq")]
    [InlineData("pq.icc")]
    [InlineData("hlg.icc")]
    [InlineData("lut8.icc")]
    [InlineData("lut16.icc")]
    public void Read_write_read_keeps_the_tags_and_the_bytes(string name)
    {
        //Arrange
        byte[] original = Profile(name);
        IccProfile read = new IccReader().Read(original);

        //Act
        byte[] written = new IccWriter().Write(read);
        IccProfile reread = new IccReader().Read(written);
        byte[] rewritten = new IccWriter().Write(reread);

        //Assert
        rewritten.Should().Equal(written);
        reread.Entries.Select(e => e.TagSignature).OrderBy(s => s)
            .Should().Equal(read.Entries.Select(e => e.TagSignature).OrderBy(s => s));
        foreach (IccTagDataEntry entry in read.Entries)
        {
            reread.Entries.Single(e => e.TagSignature == entry.TagSignature).Should().Be(entry);
        }
    }
}
