using System;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Luts;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class Lut1DStageTests
{
    [Fact]
    public void Sample_follows_each_channel_curve()
    {
        //Arrange
        Lut1DStage stage = new(new Lut1D(new[] { 0f, 1f }, new[] { 0f, 0.5f }, new[] { 1f, 0f }));

        //Act
        stage.Sample(0.5f, 0.5f, 0.25f, out float r, out float g, out float b);

        //Assert
        r.Should().BeApproximately(0.5f, 1e-6f);
        g.Should().BeApproximately(0.25f, 1e-6f);
        b.Should().BeApproximately(0.75f, 1e-6f);
    }

    [Fact]
    public void Sample_works_as_a_shaper_over_a_wide_domain()
    {
        //Arrange - a square-root shaper over 0 to 16
        float[] curve = new float[1025];
        for (int i = 0; i < curve.Length; i++)
        {
            curve[i] = MathF.Sqrt(i / 1024f);
        }

        Lut1DStage stage = new(new Lut1D(curve, curve, curve, null, new[] { 16f, 16f, 16f }));

        //Act
        stage.Sample(4f, 16f, 32f, out float r, out float g, out float b);

        //Assert
        r.Should().BeApproximately(0.5f, 1e-4f);
        g.Should().Be(1f);
        b.Should().Be(1f);
    }

    [Fact]
    public void constructor_rejects_null()
        => ((Action)(() => _ = new Lut1DStage(null))).Should().Throw<ArgumentNullException>();
}
