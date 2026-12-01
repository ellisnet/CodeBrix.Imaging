using System;
using CodeBrix.Imaging.ViewTransforms.Chains;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class CdlStageTests
{
    [Fact]
    public void Sample_applies_slope_offset_then_power()
    {
        //Arrange
        CdlStage stage = new(slope: 2f, offset: 0.1f, power: 2f);

        //Act
        stage.Sample(0.5f, 0.2f, 3f, out float r, out float g, out float b);

        //Assert - (0.5 * 2 + 0.1)^2, (0.2 * 2 + 0.1)^2, (3 * 2 + 0.1)^2: no clamp at 1
        r.Should().BeApproximately(1.21f, 1e-4f);
        g.Should().BeApproximately(0.25f, 1e-5f);
        b.Should().BeApproximately(37.21f, 2e-3f);
    }

    [Fact]
    public void Sample_clamps_negative_values_before_the_power()
    {
        //Arrange
        CdlStage stage = new(offset: -0.5f, power: 0.5f);

        //Act
        stage.Sample(0.25f, 0.5f, 0.75f, out float r, out float g, out float b);

        //Assert
        r.Should().Be(0f);
        g.Should().Be(0f);
        b.Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void Sample_with_zero_saturation_gives_the_rec709_luma_on_every_channel()
    {
        //Arrange
        CdlStage stage = new(saturation: 0f);

        //Act
        stage.Sample(1f, 0f, 0f, out float r, out float g, out float b);

        //Assert
        r.Should().BeApproximately(0.2126f, 1e-6f);
        g.Should().BeApproximately(0.2126f, 1e-6f);
        b.Should().BeApproximately(0.2126f, 1e-6f);
    }

    [Fact]
    public void the_per_channel_form_grades_each_channel_separately()
    {
        //Arrange
        CdlStage stage = new(new[] { 1f, 2f, 1f }, new[] { 0f, 0f, 0.25f }, new[] { 1f, 1f, 1f }, 1f);

        //Act
        stage.Sample(0.5f, 0.5f, 0.5f, out float r, out float g, out float b);

        //Assert
        stage.IsUniform.Should().BeFalse();
        r.Should().Be(0.5f);
        g.Should().Be(1f);
        b.Should().Be(0.75f);
    }

    [Fact]
    public void constructor_rejects_a_non_positive_power_or_non_finite_values()
    {
        //Act
        Action zeroPower = () => _ = new CdlStage(power: 0f);
        Action notFinite = () => _ = new CdlStage(slope: float.PositiveInfinity);
        Action shortSpan = () => _ = new CdlStage(new[] { 1f }, new[] { 0f, 0f, 0f }, new[] { 1f, 1f, 1f }, 1f);

        //Assert
        zeroPower.Should().Throw<ArgumentException>();
        notFinite.Should().Throw<ArgumentException>();
        shortSpan.Should().Throw<ArgumentException>();
    }
}
