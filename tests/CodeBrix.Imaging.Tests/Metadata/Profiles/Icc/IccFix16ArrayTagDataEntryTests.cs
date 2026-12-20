using System.Linq;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;

//Covers reading (IccDataReader.ReadFix16ArrayTagDataEntry) and writing (IccDataWriter.WriteFix16ArrayTagDataEntry)
//of the ICC s15Fixed16ArrayType ('sf32'): each element is an s15Fixed16Number, value = int32 / 65536 (ICC.1 4.6, 10.22).
public class IccFix16ArrayTagDataEntryTests
{
    [Fact]
    public void Read_gives_the_s15Fixed16_values_from_the_specification()
    {
        //Arrange
        byte[] element = IccTestProfiles.Sf32Element();
        IccDataReader reader = new(element);

        //Act
        var entry = (IccFix16ArrayTagDataEntry)reader.ReadTagDataEntry(new IccTagTableEntry(IccProfileTag.ChromaticAdaptation, 0, (uint)element.Length));

        //Assert
        entry.Signature.Should().Be(IccTypeSignature.S15Fixed16Array);
        entry.Data.Should().Equal(IccTestProfiles.ChadValues);
    }

    [Fact]
    public void Write_gives_the_s15Fixed16_bytes_from_the_specification()
    {
        //Arrange
        IccFix16ArrayTagDataEntry entry = new(IccTestProfiles.ChadValues);
        using IccDataWriter writer = new();

        //Act
        writer.WriteTagDataEntry(entry);

        //Assert
        writer.GetData().Should().Equal(IccTestProfiles.Sf32Element());
    }

    [Fact]
    public void Read_then_write_keeps_the_bytes()
    {
        //Arrange
        byte[] element = IccTestProfiles.Sf32Element();
        IccTagDataEntry entry = new IccDataReader(element).ReadTagDataEntry(new IccTagTableEntry(IccProfileTag.ChromaticAdaptation, 0, (uint)element.Length));
        using IccDataWriter writer = new();

        //Act
        writer.WriteTagDataEntry(entry);

        //Assert
        writer.GetData().Should().Equal(element);
    }

    [Fact]
    public void Profile_entries_give_the_chad_values_of_a_hand_written_profile()
    {
        //Arrange
        IccProfile profile = new(IccTestProfiles.SharedCurveProfile());

        //Act
        var chad = (IccFix16ArrayTagDataEntry)profile.Entries.Single(e => e.TagSignature == IccProfileTag.ChromaticAdaptation);

        //Assert
        chad.Data.Should().Equal(IccTestProfiles.ChadValues);
    }

    [Fact]
    public void Profile_entries_give_the_bradford_d65_to_d50_matrix_for_a_display_p3_profile()
    {
        //Arrange: the Bradford D65 -> D50 adaptation (ICC.1 Annex E / Lindbloom), an independent reference.
        float[] expected = [1.0478112f, .0228866f, -.0501270f, .0295424f, .9904844f, -.0170491f, -.0092345f, .0150436f, .7521316f];
        IccProfile profile = new(JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 0, WhitePoint = 1, Primaries = 11, TransferFunction = 13 }));

        //Act
        var chad = (IccFix16ArrayTagDataEntry)profile.Entries.Single(e => e.TagSignature == IccProfileTag.ChromaticAdaptation);

        //Assert
        chad.Data.Length.Should().Be(9);
        for (int i = 0; i < 9; i++)
        {
            chad.Data[i].Should().BeApproximately(expected[i], .0005f);
        }
    }
}
