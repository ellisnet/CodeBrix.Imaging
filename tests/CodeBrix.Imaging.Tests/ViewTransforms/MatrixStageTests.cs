using System;
using CodeBrix.Imaging.ViewTransforms.Chains;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class MatrixStageTests
{
    [Fact]
    public void Sample_multiplies_by_the_row_major_matrix()
    {
        //Arrange
        MatrixStage stage = new(new[] { 1f, 2f, 0f, 0f, 1f, 0f, 0f, 0f, 3f });

        //Act
        stage.Sample(1f, 2f, 3f, out float r, out float g, out float b);

        //Assert
        r.Should().Be(5f);
        g.Should().Be(2f);
        b.Should().Be(9f);
    }

    [Fact]
    public void Conversion_keeps_white_and_round_trips()
    {
        //Arrange
        MatrixStage there = MatrixStage.Conversion(LinearPrimaries.Rec709, LinearPrimaries.Rec2020);
        MatrixStage back = MatrixStage.Conversion(LinearPrimaries.Rec2020, LinearPrimaries.Rec709);

        //Act
        there.Sample(1f, 1f, 1f, out float wr, out float wg, out float wb);
        there.Sample(0.7f, 0.2f, 0.05f, out float r, out float g, out float b);
        back.Sample(r, g, b, out float r2, out float g2, out float b2);

        //Assert
        wr.Should().BeApproximately(1f, 1e-5f);
        wg.Should().BeApproximately(1f, 1e-5f);
        wb.Should().BeApproximately(1f, 1e-5f);
        r.Should().BeLessThan(0.7f);    // Rec.709 red is inside the Rec.2020 gamut
        r2.Should().BeApproximately(0.7f, 1e-5f);
        g2.Should().BeApproximately(0.2f, 1e-5f);
        b2.Should().BeApproximately(0.05f, 1e-5f);
    }

    [Fact]
    public void Invert_undoes_the_matrix()
    {
        //Arrange
        MatrixStage stage = new(new[] { 0.9f, 0.1f, 0f, 0.05f, 0.9f, 0.05f, 0f, 0.2f, 0.8f });
        MatrixStage inverse = stage.Invert();

        //Act
        stage.Sample(0.3f, 0.6f, 0.9f, out float r, out float g, out float b);
        inverse.Sample(r, g, b, out r, out g, out b);

        //Assert
        r.Should().BeApproximately(0.3f, 1e-5f);
        g.Should().BeApproximately(0.6f, 1e-5f);
        b.Should().BeApproximately(0.9f, 1e-5f);
    }

    [Fact]
    public void constructor_rejects_a_wrong_length_or_non_finite_values()
    {
        //Act
        Action shortArray = () => _ = new MatrixStage(new[] { 1f, 0f, 0f });
        Action notFinite = () => _ = new MatrixStage(new[] { 1f, 0f, 0f, 0f, float.NaN, 0f, 0f, 0f, 1f });
        Action singular = () => new MatrixStage(new float[9]).Invert();

        //Assert
        shortArray.Should().Throw<ArgumentException>();
        notFinite.Should().Throw<ArgumentException>();
        singular.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void the_vector_and_scalar_paths_give_identical_results()
    {
        //Arrange
        MatrixStage stage = MatrixStage.Conversion(LinearPrimaries.Rec709, LinearPrimaries.DisplayP3);
        Random random = new(3);
        float[] pixels = new float[101 * 4];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = (float)(random.NextDouble() * 4);
        }

        float[] expected = (float[])pixels.Clone();
        for (int p = 0; p < 101; p++)
        {
            stage.Sample(expected[p * 4], expected[(p * 4) + 1], expected[(p * 4) + 2], out expected[p * 4], out expected[(p * 4) + 1], out expected[(p * 4) + 2]);
        }

        //Act
        new LutChain(stage).Apply(pixels, 101, 1, 101 * 4);

        //Assert
        pixels.Should().Equal(expected);
    }
}
