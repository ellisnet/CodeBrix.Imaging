using System.IO;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.Variations;

public class AVarTableTests
{
    private static AVarTable HandBuilt()
        => AVarTable.Load(new VariationTestData()
            .U16(1, 0, 0, 1) // version 1.0, reserved, one axis
            .U16(4).F2Dot14(-1, -1, 0, 0, 0.5, 0.25, 1, 1)
            .ToArray());

    [Theory]
    [InlineData(-1f, -1f)]
    [InlineData(0f, 0f)]
    [InlineData(0.5f, 0.25f)]
    [InlineData(1f, 1f)]
    [InlineData(0.25f, 0.125f)]
    [InlineData(0.75f, 0.625f)]
    [InlineData(-0.5f, -0.5f)]
    public void Map_hits_the_nodes_and_interpolates_between_them(float value, float expected)
        => HandBuilt().Map(0, value).Should().BeApproximately(expected, 1e-6f);

    [Fact]
    public void Map_leaves_an_axis_without_a_segment_map_unchanged()
        => HandBuilt().Map(3, 0.3f).Should().Be(0.3f);

    [Theory]
    [InlineData(-0.66668701171875f, -0.8055419921875f)]
    [InlineData(-0.33331298828125f, -0.5f)]
    [InlineData(0.20001220703125f, 0.36737060546875f)]
    [InlineData(0.5999755859375f, 0.67755126953125f)]
    [InlineData(1f, 1f)]
    public void Map_reproduces_the_roboto_weight_nodes(float value, float expected)
    {
        //Arrange
        using var stream = new MemoryStream(VariationTestData.ReadFontBytes(VariationTestData.RobotoVariable));
        var metrics = StreamFontMetrics.LoadFont(stream);

        //Act
        var mapped = metrics.VariationTables.AVar.Map(0, value);

        //Assert
        mapped.Should().Be(expected);
    }
}
