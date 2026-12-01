using CodeBrix.Imaging.ViewTransforms.Internal;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class TpdfDitherTests
{
    [Fact]
    public void Noise_is_reproducible()
        => TpdfDither.Noise(3, 100, 200, 1).Should().Be(TpdfDither.Noise(3, 100, 200, 1));

    [Fact]
    public void Noise_is_triangular_with_zero_mean()
    {
        //Arrange
        double sum = 0;
        int inner = 0;
        int count = 0;

        //Act
        for (int y = 0; y < 200; y++)
        {
            for (int x = 0; x < 200; x++)
            {
                for (int c = 0; c < 3; c++)
                {
                    float n = TpdfDither.Noise(0, x, y, c);
                    n.Should().BeInRange(-1f, 1f);
                    sum += n;
                    inner += n > -0.5f && n < 0.5f ? 1 : 0;
                    count++;
                }
            }
        }

        //Assert
        (sum / count).Should().BeApproximately(0.0, 0.01);
        ((double)inner / count).Should().BeApproximately(0.75, 0.01);
    }

    [Fact]
    public void Noise_differs_between_seeds_channels_and_pixels()
    {
        //Act
        float a = TpdfDither.Noise(0, 10, 10, 0);

        //Assert
        TpdfDither.Noise(1, 10, 10, 0).Should().NotBe(a);
        TpdfDither.Noise(0, 10, 10, 1).Should().NotBe(a);
        TpdfDither.Noise(0, 11, 10, 0).Should().NotBe(a);
        TpdfDither.Noise(0, 10, 11, 0).Should().NotBe(a);
    }
}
