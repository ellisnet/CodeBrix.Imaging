using System.Numerics;
using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.Variations;

public class TupleVariationTests
{
    [Theory]
    [InlineData(0f, 0f, 0f, 0.7f, 1f)] // peak 0: the axis does not take part
    [InlineData(0f, 1f, 1f, 0.5f, 0.5f)]
    [InlineData(0f, 1f, 1f, 1f, 1f)]
    [InlineData(0f, 1f, 1f, 0f, 0f)]
    [InlineData(0f, 1f, 1f, -0.5f, 0f)]
    [InlineData(-1f, -1f, 0f, -0.25f, 0.25f)]
    [InlineData(0.2f, 0.5f, 1f, 0.35f, 0.5f)] // rising side of an intermediate region
    [InlineData(0.2f, 0.5f, 1f, 0.75f, 0.5f)] // falling side
    [InlineData(0.2f, 0.5f, 1f, 0.1f, 0f)] // below start
    [InlineData(0.2f, 0.5f, 1f, 1f, 0f)] // at end
    [InlineData(0.6f, 0.5f, 1f, 0.3f, 1f)] // invalid (start > peak): neutral
    [InlineData(-0.5f, 0.5f, 1f, 0.3f, 1f)] // invalid (straddles zero): neutral
    public void AxisScalar_follows_the_region_rules(float start, float peak, float end, float coordinate, float expected)
        => TupleVariation.AxisScalar(start, peak, end, coordinate).Should().BeApproximately(expected, 1e-6f);

    [Fact]
    public void TupleScalar_multiplies_the_axes_and_uses_the_implicit_region_without_intermediates()
        => TupleVariation.TupleScalar(new[] { 1f, -1f }, null, null, new[] { 0.5f, -0.25f })
            .Should().BeApproximately(0.125f, 1e-6f);

    [Fact]
    public void TupleScalar_uses_intermediate_regions_when_given()
        => TupleVariation.TupleScalar(new[] { 0.5f }, new[] { 0.2f }, new[] { 1f }, new[] { 0.35f })
            .Should().BeApproximately(0.5f, 1e-6f);

    [Fact]
    public void DecodePointNumbers_returns_null_for_all_points()
    {
        //Arrange
        var data = new byte[] { 0x00, 0xAA };
        var offset = 0;

        //Act
        var points = TupleVariation.DecodePointNumbers(data, ref offset);

        //Assert
        points.Should().BeNull();
        offset.Should().Be(1);
    }

    [Fact]
    public void DecodePointNumbers_accumulates_byte_runs()
    {
        //Arrange
        var data = new byte[] { 0x03, 0x02, 1, 2, 3 };
        var offset = 0;

        //Act
        var points = TupleVariation.DecodePointNumbers(data, ref offset);

        //Assert
        points.Should().Equal((ushort)1, (ushort)3, (ushort)6);
        offset.Should().Be(5);
    }

    [Fact]
    public void DecodePointNumbers_reads_word_runs_mixed_runs_and_two_byte_counts()
    {
        //Arrange
        var data = new byte[] { 0x80, 0x04, 0x01, 10, 5, 0x81, 0x01, 0x00, 0x00, 0x02 };
        var offset = 0;

        //Act
        var points = TupleVariation.DecodePointNumbers(data, ref offset);

        //Assert
        points.Should().Equal((ushort)10, (ushort)15, (ushort)271, (ushort)273);
        offset.Should().Be(data.Length);
    }

    [Fact]
    public void DecodeDeltas_reads_zero_byte_and_word_runs()
    {
        //Arrange
        var data = new byte[] { 0x82, 0x01, 0xFF, 0x05, 0x41, 0xFF, 0x9C, 0x01, 0x2C };
        var offset = 0;

        //Act
        var deltas = TupleVariation.DecodeDeltas(data, ref offset, 7);

        //Assert
        deltas.Should().Equal(0, 0, 0, -1, 5, -100, 300);
        offset.Should().Be(data.Length);
    }

    [Fact]
    public void DecodeDeltas_reads_long_runs()
    {
        //Arrange
        var data = new VariationTestData().U8(0xC1).U32(65536, -2 & 0xFFFFFFFF).ToArray();
        var offset = 0;

        //Act
        var deltas = TupleVariation.DecodeDeltas(data, ref offset, 2);

        //Assert
        deltas.Should().Equal(65536, -2);
    }

    [Fact]
    public void InterpolateUntouched_takes_the_nearer_reference_outside_the_range()
    {
        //Arrange: a square, corners 0 and 2 touched.
        var original = new[] { new Vector2(0, 0), new Vector2(100, 0), new Vector2(100, 100), new Vector2(0, 100) };
        var deltas = new[] { new Vector2(10, 0), Vector2.Zero, new Vector2(20, 10), Vector2.Zero };
        var touched = new[] { true, false, true, false };

        //Act
        TupleVariation.InterpolateUntouched(original, new ushort[] { 3 }, deltas, touched);

        //Assert
        deltas[1].Should().Be(new Vector2(20, 0));
        deltas[3].Should().Be(new Vector2(10, 10));
    }

    [Fact]
    public void InterpolateUntouched_interpolates_between_references_and_zeroes_equal_references_with_different_deltas()
    {
        //Arrange
        var original = new[] { new Vector2(0, 0), new Vector2(50, 50), new Vector2(100, 0) };
        var deltas = new[] { Vector2.Zero, Vector2.Zero, new Vector2(10, 20) };
        var touched = new[] { true, false, true };

        //Act
        TupleVariation.InterpolateUntouched(original, new ushort[] { 2 }, deltas, touched);

        //Assert
        deltas[1].Should().Be(new Vector2(5, 0));
    }

    [Fact]
    public void InterpolateUntouched_moves_a_contour_with_one_touched_point_rigidly_and_leaves_phantom_points()
    {
        //Arrange: two contours (0-2 and 3-4) plus two phantom points (5, 6).
        var original = new Vector2[7];
        for (var i = 0; i < original.Length; i++) original[i] = new Vector2(i * 10, i * 3);
        var deltas = new Vector2[7];
        var touched = new bool[7];
        deltas[1] = new Vector2(4, -2);
        touched[1] = true;

        //Act
        TupleVariation.InterpolateUntouched(original, new ushort[] { 2, 4 }, deltas, touched);

        //Assert
        deltas[0].Should().Be(new Vector2(4, -2));
        deltas[2].Should().Be(new Vector2(4, -2));
        deltas[3].Should().Be(Vector2.Zero);
        deltas[4].Should().Be(Vector2.Zero);
        deltas[5].Should().Be(Vector2.Zero);
        deltas[6].Should().Be(Vector2.Zero);
    }

    [Theory]
    [InlineData(5f, 3f, 3f, 7f, 7f, 7f)]
    [InlineData(5f, 3f, 3f, 7f, 8f, 0f)]
    [InlineData(25f, 0f, 100f, 0f, 40f, 10f)]
    [InlineData(25f, 100f, 0f, 40f, 0f, 10f)]
    [InlineData(-5f, 0f, 100f, 3f, 40f, 3f)]
    public void InterpolateAxis_follows_the_iup_rule(float value, float ref1, float ref2, float delta1, float delta2,
        float expected)
        => TupleVariation.InterpolateAxis(value, ref1, ref2, delta1, delta2).Should().BeApproximately(expected, 1e-5f);
}
