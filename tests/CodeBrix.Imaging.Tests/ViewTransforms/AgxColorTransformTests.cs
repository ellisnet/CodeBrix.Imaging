using System;
using System.Numerics;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Agx;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class AgxColorTransformTests
{
    private static float[] Neutral(params float[] values)
    {
        float[] pixels = new float[values.Length * 4];
        for (int i = 0; i < values.Length; i++)
        {
            pixels[i * 4] = pixels[(i * 4) + 1] = pixels[(i * 4) + 2] = values[i];
            pixels[(i * 4) + 3] = 1f;
        }

        return pixels;
    }

    private static float[] NeutralRamp(out int count)
    {
        count = 0;
        float[] values = new float[(28 * 16) + 2];
        values[count++] = 0f;
        for (int i = 0; i <= 28 * 16; i++)
        {
            values[count++] = 0.18f * MathF.Pow(2f, (i / 16f) - 14f);
        }

        return Neutral(values);
    }

    private static float[] RandomPixels(int count, int seed)
    {
        Random random = new(seed);
        float[] pixels = new float[count * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (i % 4) == 3 ? (float)random.NextDouble() : (float)(Math.Pow(2, (random.NextDouble() * 24) - 14) * random.NextDouble());
        }

        return pixels;
    }

    [Fact]
    public void Apply_maps_a_neutral_ramp_monotonically_from_black_to_white()
    {
        //Arrange
        float[] pixels = NeutralRamp(out int count);
        AgxColorTransform transform = new();

        //Act
        transform.Apply(pixels, count, 1, count * 4);

        //Assert
        pixels[0].Should().Be(0f);
        pixels[(count - 1) * 4].Should().BeApproximately(1f, 1e-5f);
        for (int i = 1; i < count; i++)
        {
            pixels[i * 4].Should().BeGreaterThanOrEqualTo(pixels[(i - 1) * 4]);
        }
    }

    [Theory]
    [InlineData(DisplayEncoding.Srgb, false)]
    [InlineData(DisplayEncoding.DisplayP3, false)]
    [InlineData(DisplayEncoding.Srgb, true)]
    public void Apply_keeps_neutrals_neutral(DisplayEncoding display, bool punchy)
    {
        //Arrange
        float[] pixels = NeutralRamp(out int count);
        AgxColorTransform transform = new(null, punchy ? AgxLook.Punchy : AgxLook.None, display);

        //Act
        transform.Apply(pixels, count, 1, count * 4);

        //Assert
        for (int i = 0; i < count; i++)
        {
            pixels[(i * 4) + 1].Should().BeApproximately(pixels[i * 4], 1e-4f);
            pixels[(i * 4) + 2].Should().BeApproximately(pixels[i * 4], 1e-4f);
        }
    }

    [Fact]
    public void Apply_places_middle_grey_near_the_middle_of_the_display_range()
    {
        //Arrange
        float[] pixels = Neutral(0.18f);

        //Act
        new AgxColorTransform().Apply(pixels, 1, 1, 4);

        //Assert
        pixels[0].Should().BeInRange(0.42f, 0.50f);
    }

    [Fact]
    public void Apply_with_punchy_look_darkens_middle_grey()
    {
        //Arrange
        float[] none = Neutral(0.18f);
        float[] punchy = Neutral(0.18f);

        //Act
        new AgxColorTransform(null, AgxLook.None).Apply(none, 1, 1, 4);
        new AgxColorTransform(null, AgxLook.Punchy).Apply(punchy, 1, 1, 4);

        //Assert
        punchy[0].Should().BeLessThan(none[0]);
    }

    [Fact]
    public void Apply_for_display_p3_differs_only_for_colour()
    {
        //Arrange
        float[] srgb = { 0.5f, 0.02f, 0.01f, 1f, 0.18f, 0.18f, 0.18f, 1f };
        float[] p3 = (float[])srgb.Clone();

        //Act
        new AgxColorTransform(null, null, DisplayEncoding.Srgb).Apply(srgb, 2, 1, 8);
        new AgxColorTransform(null, null, DisplayEncoding.DisplayP3).Apply(p3, 2, 1, 8);

        //Assert
        p3[1].Should().BeGreaterThan(srgb[1] + 0.01f);
        p3[4].Should().BeApproximately(srgb[4], 1e-5f);
    }

    [Fact]
    public void Apply_leaves_alpha_and_row_padding_unchanged()
    {
        //Arrange
        float[] pixels = RandomPixels(10, 1);
        float[] padded = new float[(10 * 4) + 3 + (10 * 4)];
        Array.Copy(pixels, padded, 40);
        Array.Copy(pixels, 0, padded, 43, 40);
        padded[40] = padded[41] = padded[42] = -7f;

        //Act
        new AgxColorTransform().Apply(padded, 10, 2, 43);

        //Assert
        padded[40].Should().Be(-7f);
        padded[42].Should().Be(-7f);
        for (int i = 0; i < 10; i++)
        {
            padded[(i * 4) + 3].Should().Be(pixels[(i * 4) + 3]);
            padded[43 + (i * 4) + 3].Should().Be(pixels[(i * 4) + 3]);
            padded[43 + (i * 4)].Should().Be(padded[i * 4]);
        }
    }

    [Theory]
    [InlineData(DisplayEncoding.Srgb, false)]
    [InlineData(DisplayEncoding.DisplayP3, false)]
    [InlineData(DisplayEncoding.Srgb, true)]
    public void Apply_scalar_and_vector_paths_agree_bit_for_bit(DisplayEncoding display, bool punchy)
    {
        //Arrange
        int count = (Vector<float>.Count * 37) + 5;
        float[] vector = RandomPixels(count, 42);
        float[] scalar = (float[])vector.Clone();
        AgxLook look = punchy ? AgxLook.Punchy : AgxLook.None;
        AgxColorTransform simd = new(AgxParameters.Default, look, display, forceScalar: false);
        AgxColorTransform reference = new(AgxParameters.Default, look, display, forceScalar: true);

        //Act
        simd.Apply(vector, count, 1, count * 4);
        reference.Apply(scalar, count, 1, count * 4);

        //Assert
        reference.UsesVectors.Should().BeFalse();
        for (int i = 0; i < vector.Length; i++)
        {
            BitConverter.SingleToInt32Bits(vector[i]).Should().Be(BitConverter.SingleToInt32Bits(scalar[i]));
        }
    }

    [Fact]
    public void BuildCurveTable_is_monotonic_from_zero_to_one()
    {
        //Act
        float[] table = AgxColorTransform.BuildCurveTable(AgxParameters.Default);

        //Assert
        table[0].Should().Be(0f);
        table[^1].Should().Be(1f);
        for (int i = 1; i < table.Length; i++)
        {
            table[i].Should().BeGreaterThanOrEqualTo(table[i - 1]);
        }
    }

    [Fact]
    public void EvaluateCurve_passes_through_its_pivot()
    {
        //Arrange
        AgxParameters p = AgxParameters.Default;

        //Act
        double y = AgxColorTransform.EvaluateCurve(p, p.PivotPosition);

        //Assert
        y.Should().BeApproximately(p.PivotOutput, 1e-6);
    }

    [Fact]
    public void constructor_rejects_a_slope_too_small_to_reach_black_and_white()
    {
        //Arrange
        Action act = () => _ = new AgxColorTransform(AgxParameters.Default with { Slope = 0.5f });

        //Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void constructor_rejects_unsupported_display()
    {
        //Arrange
        Action act = () => _ = new AgxColorTransform(null, null, DisplayEncoding.Other);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Apply_rejects_a_block_shorter_than_its_size()
    {
        //Arrange
        Action act = () => new AgxColorTransform().Apply(new float[15], 2, 2, 8);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Name_describes_display_and_look()
        => new AgxColorTransform(null, AgxLook.Punchy, DisplayEncoding.DisplayP3).Name.Should().Be("AgX (CodeBrix built-in), Display P3, look Punchy");
}
