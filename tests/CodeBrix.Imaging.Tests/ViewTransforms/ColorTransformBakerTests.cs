using System;
using System.IO;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Luts;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class ColorTransformBakerTests
{
    /// <summary>
    /// Measures the largest colour difference between a transform and its bake over scene-linear colours from
    /// <paramref name="lowStops"/> to <paramref name="highStops"/> around 0.18 (grey and saturated colours).
    /// </summary>
    private static float WorstError(IColorTransform direct, IColorTransform baked, double lowStops, double highStops)
    {
        Random random = new(21);
        const int count = 4096;
        float[] a = new float[count * 4];
        for (int i = 0; i < count; i++)
        {
            double stops = lowStops + ((highStops - lowStops) * random.NextDouble());
            float level = (float)(0.18 * Math.Pow(2, stops));
            a[i * 4] = level * (float)(0.2 + (0.8 * random.NextDouble()));
            a[(i * 4) + 1] = level * (float)(0.2 + (0.8 * random.NextDouble()));
            a[(i * 4) + 2] = level * (float)(0.2 + (0.8 * random.NextDouble()));
            a[(i * 4) + 3] = 1f;
        }

        float[] b = (float[])a.Clone();
        direct.Apply(a, count, 1, count * 4);
        baked.Apply(b, count, 1, count * 4);
        float worst = 0f;
        for (int i = 0; i < a.Length; i++)
        {
            worst = Math.Max(worst, Math.Abs(a[i] - b[i]));
        }

        return worst;
    }

    [Fact]
    public void Bake_of_a_chain_applied_again_approximates_the_chain()
    {
        //Arrange
        LutChain chain = ChainTestData.TypicalChain();

        //Act
        CubeLut baked = chain.Bake();
        LutChain applied = LutChain.FromCube(baked);

        //Assert - stated tolerance 0.003 (under one 8-bit level) from -9 to +6.5 stops; measured worst 0.0018
        baked.IsCombined.Should().BeTrue();
        baked.Lut3D.Size.Should().Be(LutBakeOptions.DefaultLutSize);
        baked.Lut1D.Size.Should().Be(LutBakeOptions.DefaultShaperSize);
        WorstError(chain, applied, -6, 6.5).Should().BeLessThan(0.003f);
        WorstError(chain, applied, -9, -6).Should().BeLessThan(0.003f);
    }

    [Fact]
    public void Bake_takes_the_chains_own_log2_shaper_range()
    {
        //Arrange
        LutChain chain = new(new Log2ShaperStage(0.18f, -8f, 4f), new Lut3DStage(ChainTestData.ToneTable(17)));

        //Act
        CubeLut baked = chain.Bake(new LutBakeOptions { LutSize = 17, ShaperSize = 4096, Title = "mine" });

        //Assert
        baked.Lut1D.DomainMaximum[0].Should().BeApproximately(0.18f * 16f, 1e-5f);
        baked.Title.Should().Be("mine");
        WorstError(chain, LutChain.FromCube(baked), -4, 4).Should().BeLessThan(0.001f);   // measured 0.0002
    }

    [Fact]
    public void Bake_of_the_built_in_agx_transform_approximates_it()
    {
        //Arrange
        AgxColorTransform agx = new();

        //Act
        CubeLut baked = ColorTransformBaker.Bake(agx, new LutBakeOptions { LutSize = 65, Shaper = new Log2ShaperStage(0.18f, -10.5f, 6.75f) });
        LutChain applied = LutChain.FromCube(baked);

        //Assert - stated tolerance 0.003 from -9 to +6.5 stops; measured worst 0.0015 at 65 nodes (0.0036 at 33)
        baked.Name.Should().Contain("AgX");
        WorstError(agx, applied, -6, 6.5).Should().BeLessThan(0.003f);
        WorstError(agx, applied, -9, -6).Should().BeLessThan(0.003f);
    }

    [Fact]
    public void a_baked_chain_survives_being_written_and_read_as_a_cube_file()
    {
        //Arrange
        CubeLut baked = ChainTestData.TypicalChain().Bake(new LutBakeOptions { LutSize = 9, ShaperSize = 64 });
        string path = Path.Combine(Path.GetTempPath(), "codebrix-baked-" + Guid.NewGuid().ToString("N") + ".cube");

        try
        {
            //Act
            CubeLutFile.Write(baked, path);
            CubeLut read = CubeLutFile.ReadFile(path);

            //Assert
            read.IsCombined.Should().BeTrue();
            read.Lut1D.Red.ToArray().Should().Equal(baked.Lut1D.Red.ToArray());
            read.Lut1D.DomainMaximum[0].Should().Be(baked.Lut1D.DomainMaximum[0]);
            read.Lut3D.Values.ToArray().Should().Equal(baked.Lut3D.Values.ToArray());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Bake_rejects_sizes_a_table_cannot_have()
    {
        //Act
        Action lut = () => ColorTransformBaker.Bake(new LutChain(), new LutBakeOptions { LutSize = 1 });
        Action shaper = () => ColorTransformBaker.Bake(new LutChain(), new LutBakeOptions { ShaperSize = 70000 });
        Action none = () => ColorTransformBaker.Bake(null);

        //Assert
        lut.Should().Throw<ArgumentOutOfRangeException>();
        shaper.Should().Throw<ArgumentOutOfRangeException>();
        none.Should().Throw<ArgumentNullException>();
    }
}
