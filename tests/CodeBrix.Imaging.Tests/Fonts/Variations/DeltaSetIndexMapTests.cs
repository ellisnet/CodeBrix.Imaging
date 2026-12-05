using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.Variations;

public class DeltaSetIndexMapTests
{
    [Fact]
    public void Map_unpacks_outer_and_inner_indexes_and_repeats_the_last_entry()
    {
        //Arrange: format 0, entry size 2, 2 inner bits; raw entries 0x0005, 0x0002, 0x000F.
        var data = new VariationTestData().U8(0, 0x11).U16(3).U16(0x0005, 0x0002, 0x000F).ToArray();

        //Act
        var map = DeltaSetIndexMap.Load(data, 0);

        //Assert
        map.Map(0).Should().Be((1u << 16) | 1u);
        map.Map(1).Should().Be(2u);
        map.Map(2).Should().Be((3u << 16) | 3u);
        map.Map(40).Should().Be((3u << 16) | 3u);
    }
}
