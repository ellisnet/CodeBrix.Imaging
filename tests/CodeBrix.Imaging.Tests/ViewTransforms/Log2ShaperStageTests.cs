using System;
using CodeBrix.Imaging.ViewTransforms.Chains;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class Log2ShaperStageTests
{
    [Fact]
    public void Encode_places_middle_grey_at_its_stop_position()
        => new Log2ShaperStage(0.18f, -10f, 6.5f).Encode(0.18f).Should().BeApproximately(10f / 16.5f, 1e-6f);

    [Fact]
    public void Encode_is_one_stop_per_range_fraction()
    {
        //Arrange
        Log2ShaperStage shaper = new(0.18f, -8f, 8f);

        //Act
        float grey = shaper.Encode(0.18f);
        float doubled = shaper.Encode(0.36f);

        //Assert
        (doubled - grey).Should().BeApproximately(1f / 16f, 1e-6f);
    }

    [Fact]
    public void Encode_clamps_both_ends_and_treats_zero_and_nan_as_black()
    {
        //Arrange
        Log2ShaperStage shaper = new();

        //Act & Assert
        shaper.Encode(0f).Should().Be(0f);
        shaper.Encode(float.NaN).Should().Be(0f);
        shaper.Encode(shaper.LinearMinimum).Should().BeApproximately(0f, 1e-6f);
        shaper.Encode(shaper.LinearMaximum).Should().BeApproximately(1f, 1e-6f);
        shaper.Encode(65504f).Should().Be(1f);
    }

    [Fact]
    public void Decode_inverts_Encode_across_the_range()
    {
        //Arrange
        Log2ShaperStage shaper = new();

        //Act & Assert
        for (double stops = -9.5; stops <= 6; stops += 0.25)
        {
            float v = (float)(0.18 * Math.Pow(2, stops));
            shaper.Decode(shaper.Encode(v)).Should().BeApproximately(v, v * 2e-5f);
        }
    }

    [Fact]
    public void CreateInverse_decodes_what_the_stage_encodes()
    {
        //Arrange
        Log2ShaperStage forward = new(0.18f, -6f, 6f);
        Log2ShaperStage inverse = forward.CreateInverse();

        //Act
        forward.Sample(0.05f, 0.18f, 3f, out float r, out float g, out float b);
        inverse.Sample(r, g, b, out r, out g, out b);

        //Assert
        inverse.IsInverse.Should().BeTrue();
        inverse.Name.Should().StartWith("inverse log2 shaper");
        r.Should().BeApproximately(0.05f, 1e-6f);
        g.Should().BeApproximately(0.18f, 5e-6f);
        b.Should().BeApproximately(3f, 1e-4f);
    }

    [Fact]
    public void the_vector_and_scalar_paths_give_identical_results()
    {
        //Arrange
        Log2ShaperStage shaper = new();
        Random random = new(11);
        float[] pixels = new float[67 * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (float)(Math.Pow(2, (random.NextDouble() * 20) - 12) * random.NextDouble());
        }

        float[] expected = (float[])pixels.Clone();
        for (int i = 0; i < expected.Length; i++)
        {
            expected[i] = (i % 4) == 3 ? expected[i] : shaper.Encode(expected[i]);
        }

        //Act
        new LutChain(shaper).Apply(pixels, 67, 1, 67 * 4);

        //Assert
        pixels.Should().Equal(expected);
    }

    [Fact]
    public void constructor_rejects_invalid_ranges()
    {
        //Act
        Action grey = () => _ = new Log2ShaperStage(0f);
        Action order = () => _ = new Log2ShaperStage(0.18f, 2f, 1f);
        Action tooWide = () => _ = new Log2ShaperStage(0.18f, -200f, 6f);

        //Assert
        grey.Should().Throw<ArgumentException>();
        order.Should().Throw<ArgumentException>();
        tooWide.Should().Throw<ArgumentException>();
    }
}
