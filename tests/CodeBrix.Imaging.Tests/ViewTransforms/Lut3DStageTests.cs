using System;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Luts;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class Lut3DStageTests
{
    /// <summary>A two-node table that is 1 only at the white corner: trilinear gives r*g*b, tetrahedral min(r, g, b).</summary>
    private static Lut3D WhiteCornerOnly()
    {
        float[] values = new float[8 * 3];
        for (int i = 21; i < 24; i++)
        {
            values[i] = 1f;
        }

        return new Lut3D(2, values);
    }

    [Fact]
    public void Sample_is_tetrahedral_by_default()
    {
        //Arrange
        Lut3DStage stage = new(WhiteCornerOnly());

        //Act
        stage.Sample(0.5f, 0.5f, 0.25f, out float r, out _, out _);

        //Assert
        stage.Interpolation.Should().Be(LutInterpolation.Tetrahedral);
        r.Should().BeApproximately(0.25f, 1e-6f);
    }

    [Fact]
    public void Sample_is_trilinear_when_asked()
    {
        //Arrange
        Lut3DStage stage = new(WhiteCornerOnly(), LutInterpolation.Trilinear);

        //Act
        stage.Sample(0.5f, 0.5f, 0.25f, out float r, out _, out _);

        //Assert
        r.Should().BeApproximately(0.0625f, 1e-6f);
        stage.Name.Should().EndWith("trilinear");
    }

    [Fact]
    public void Sample_clips_scene_linear_values_above_the_domain()
    {
        //Arrange
        Lut3DStage stage = new(Lut3D.CreateIdentity(33));

        //Act
        stage.Sample(2f, 8f, 0.5f, out float r, out float g, out float b);

        //Assert
        r.Should().Be(1f);
        g.Should().Be(1f);
        b.Should().BeApproximately(0.5f, 1e-6f);
    }

    [Fact]
    public void Sample_honours_the_table_domain()
    {
        //Arrange - an identity table declared over 0 to 4
        Lut3DStage stage = new(new Lut3D(2, Lut3D.CreateIdentity(2).Values.ToArray(), null, new[] { 4f, 4f, 4f }));

        //Act
        stage.Sample(2f, 1f, 6f, out float r, out float g, out float b);

        //Assert
        r.Should().BeApproximately(0.5f, 1e-6f);
        g.Should().BeApproximately(0.25f, 1e-6f);
        b.Should().Be(1f);
    }

    [Fact]
    public void constructor_rejects_a_null_table_or_unknown_interpolation()
    {
        //Act
        Action noTable = () => _ = new Lut3DStage(null);
        Action unknown = () => _ = new Lut3DStage(Lut3D.CreateIdentity(2), (LutInterpolation)7);

        //Assert
        noTable.Should().Throw<ArgumentNullException>();
        unknown.Should().Throw<ArgumentOutOfRangeException>();
    }
}
