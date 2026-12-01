using System;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Chains;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class DisplayEncodingStageTests
{
    private static float Srgb(double v) => (float)(v <= 0.0031308 ? v * 12.92 : (1.055 * Math.Pow(v, 1 / 2.4)) - 0.055);

    [Fact]
    public void Sample_encodes_with_the_piecewise_srgb_curve_and_clamps()
    {
        //Arrange
        DisplayEncodingStage stage = new();

        //Act
        stage.Sample(0.18f, 0.002f, 3f, out float r, out float g, out float b);

        //Assert
        r.Should().BeApproximately(Srgb(0.18), 1e-5f);
        g.Should().BeApproximately(Srgb(0.002), 1e-6f);   // the linear segment
        b.Should().BeApproximately(1f, 1e-5f);
    }

    [Theory]
    [InlineData(DisplayEncoding.Srgb)]
    [InlineData(DisplayEncoding.DisplayP3)]
    public void decoding_undoes_encoding(DisplayEncoding encoding)
    {
        //Arrange
        DisplayEncodingStage encode = new(encoding);
        DisplayEncodingStage decode = new(encoding, decode: true);

        //Act
        encode.Sample(0.6f, 0.3f, 0.1f, out float r, out float g, out float b);
        decode.Sample(r, g, b, out r, out g, out b);

        //Assert
        r.Should().BeApproximately(0.6f, 1e-4f);
        g.Should().BeApproximately(0.3f, 1e-4f);
        b.Should().BeApproximately(0.1f, 1e-4f);
    }

    [Fact]
    public void Sample_for_display_p3_converts_the_primaries_and_keeps_white()
    {
        //Arrange
        DisplayEncodingStage stage = new(DisplayEncoding.DisplayP3);

        //Act
        stage.Sample(1f, 1f, 1f, out float wr, out float wg, out float wb);
        stage.Sample(1f, 0f, 0f, out float r, out float g, out float b);

        //Assert - Rec.709 red lies inside P3, so it becomes a less saturated P3 red
        wr.Should().BeApproximately(1f, 1e-4f);
        wg.Should().BeApproximately(1f, 1e-4f);
        wb.Should().BeApproximately(1f, 1e-4f);
        r.Should().BeLessThan(1f);
        g.Should().BeGreaterThan(0f);
        b.Should().BeGreaterThan(0f);
        stage.Name.Should().Be("encode Display P3");
    }

    [Fact]
    public void constructor_rejects_other_encodings()
        => ((Action)(() => _ = new DisplayEncodingStage(DisplayEncoding.Other))).Should().Throw<ArgumentOutOfRangeException>();
}
