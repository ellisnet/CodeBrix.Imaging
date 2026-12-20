using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Tiff;

//A BigTIFF directory starts with a 64-bit entry count. A count far larger than the entries the file can hold must not
//make the reader loop over the impossible remainder: reading stops at the end of the data.
public class BigTiffDirectoryTests
{
    [Theory]
    [InlineData(0x7FFF_FFFF_FFFF_FFFFUL)]
    [InlineData(ulong.MaxValue)]
    public async Task Load_of_a_bigtiff_with_an_impossible_entry_count_finishes_and_reads_the_entries_present(ulong entryCount)
    {
        //Arrange
        var valid = TiffStreamOriginTests.CreateVariant("bigtiff");
        var patched = valid.ToArray();
        var directoryOffset = (int)BinaryPrimitives.ReadUInt64LittleEndian(patched.AsSpan(8));
        BinaryPrimitives.WriteUInt64LittleEndian(patched.AsSpan(directoryOffset), entryCount);
        var cancellationToken = TestContext.Current.CancellationToken;

        //Act
        var load = Task.Run(() => Image.Load<Rgba32>(new MemoryStream(patched, false)), cancellationToken);
        var first = await Task.WhenAny(load, Task.Delay(TimeSpan.FromSeconds(30), cancellationToken));

        //Assert
        first.Should().BeSameAs(load);
        using var expected = Image.Load<Rgba32>(valid);
        using var actual = await load;
        actual.Metadata.GetTiffMetadata().FormatType.Should().Be(TiffFormatType.BigTIFF);
        TiffStreamOriginTests.AssertSameImage(expected, actual);
    }
}
