using System;
using System.Numerics;
using CodeBrix.Imaging.ViewTransforms.Internal;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class FastMathTests
{
    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.001f, 0.01292f)]
    [InlineData(0.0031308f, 0.0404500f)]
    [InlineData(0.18f, 0.4613561f)]
    [InlineData(0.5f, 0.7353570f)]
    [InlineData(1f, 1f)]
    public void SrgbEncode_uses_the_piecewise_srgb_curve(float linear, float expected)
        => FastMath.SrgbEncode(linear).Should().BeApproximately(expected, 2e-6f);

    [Fact]
    public void SrgbEncode_is_not_a_pure_power_curve()
        => FastMath.SrgbEncode(0.18f).Should().NotBeApproximately(MathF.Pow(0.18f, 1f / 2.2f), 1e-3f);

    [Fact]
    public void SrgbEncode_round_trips_through_the_inverse()
    {
        for (int i = 0; i <= 1000; i++)
        {
            //Arrange
            float v = i / 1000f;

            //Act
            double back = FastMath.SrgbDecode(FastMath.SrgbEncode(v));

            //Assert
            back.Should().BeApproximately(v, 2e-6);
        }
    }

    [Fact]
    public void Log2_Exp2_and_Pow_are_accurate()
    {
        for (int i = 0; i < 2000; i++)
        {
            //Arrange
            float x = MathF.Pow(2f, (i / 50f) - 30f) * 1.37f;
            float y = (i / 20f) - 50f;

            //Assert
            FastMath.Log2(x).Should().BeApproximately(MathF.Log2(x), 5e-6f);
            ((double)FastMath.Exp2(y)).Should().BeApproximately(Math.Pow(2, y), Math.Pow(2, y) * 1e-6);
            ((double)FastMath.Pow(x, 0.7f)).Should().BeApproximately(Math.Pow(x, 0.7), Math.Pow(x, 0.7) * 3e-6);
        }
    }

    [Fact]
    public void Vector_forms_match_scalar_forms_bit_for_bit()
    {
        //Arrange
        int w = Vector<float>.Count;
        float[] input = new float[w * 64];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = MathF.Pow(2f, (i * 0.173f) - 30f);
        }

        for (int i = 0; i < input.Length; i += w)
        {
            //Act
            Vector<float> v = new(input, i);
            Vector<float> log = FastMath.Log2(v);
            Vector<float> exp = FastMath.Exp2(v * new Vector<float>(0.01f));
            Vector<float> enc = FastMath.SrgbEncode(FastMath.Min(v, Vector<float>.One));

            //Assert
            for (int k = 0; k < w; k++)
            {
                log[k].Should().Be(FastMath.Log2(input[i + k]));
                exp[k].Should().Be(FastMath.Exp2(input[i + k] * 0.01f));
                enc[k].Should().Be(FastMath.SrgbEncode(input[i + k] < 1f ? input[i + k] : 1f));
            }
        }
    }
}
