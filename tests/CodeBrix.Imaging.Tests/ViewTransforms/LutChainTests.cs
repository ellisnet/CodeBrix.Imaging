using System;
using System.Threading.Tasks;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Film;
using CodeBrix.Imaging.ViewTransforms.Luts;
using CodeBrix.Imaging.ViewTransforms.Providers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class LutChainTests
{
    private static readonly SceneLinearFilmLayout StraightTopDown = new() { Alpha = FilmAlpha.Straight, RowOrder = FilmRowOrder.TopToBottom };

    private static float[] Pixel(LutChain chain, float r, float g, float b, float a = 1f)
    {
        float[] p = { r, g, b, a };
        chain.Apply(p, 1, 1, 4);
        return p;
    }

    [Fact]
    public void an_empty_chain_is_the_identity_and_never_touches_alpha()
    {
        //Arrange
        LutChain chain = new();
        float[] pixels = { 0.18f, 5f, 0f, 0.25f, 1000f, 0.001f, 1f, 1f };
        float[] expected = (float[])pixels.Clone();

        //Act
        chain.Apply(pixels, 2, 1, 8);

        //Assert
        pixels.Should().Equal(expected);
        chain.Name.Should().Contain("identity");
    }

    [Fact]
    public void Apply_runs_the_stages_in_the_order_given()
    {
        //Arrange
        LutChain scaleThenOffset = new(new CdlStage(slope: 2f), new CdlStage(offset: 0.1f));
        LutChain offsetThenScale = new(new CdlStage(offset: 0.1f), new CdlStage(slope: 2f));

        //Act
        float first = Pixel(scaleThenOffset, 0.2f, 0.2f, 0.2f)[0];
        float second = Pixel(offsetThenScale, 0.2f, 0.2f, 0.2f)[0];

        //Assert
        first.Should().BeApproximately(0.5f, 1e-6f);
        second.Should().BeApproximately(0.6f, 1e-6f);
    }

    [Fact]
    public void a_bare_3d_table_clips_hdr_input_but_a_shaper_first_keeps_it()
    {
        //Arrange - the same tone table, built for shaped values, with and without the shaper in front
        Lut3D tone = ChainTestData.ToneTable(33);
        LutChain bare = new(new Lut3DStage(tone));
        LutChain shaped = new(new Log2ShaperStage(), new Lut3DStage(tone));

        //Act
        float bare2 = Pixel(bare, 2f, 2f, 2f)[0];
        float bare8 = Pixel(bare, 8f, 8f, 8f)[0];
        float shaped2 = Pixel(shaped, 2f, 2f, 2f)[0];
        float shaped8 = Pixel(shaped, 8f, 8f, 8f)[0];

        //Assert
        bare2.Should().Be(bare8);                  // everything above 1.0 lands on the same node
        bare2.Should().BeApproximately(1f, 1e-6f);
        shaped2.Should().BeLessThan(shaped8);       // the shaper keeps the highlights apart
        shaped8.Should().BeLessThan(1f);
    }

    [Fact]
    public void FromCube_honours_the_files_domain()
    {
        //Arrange - an identity table declared over 0 to 4, written by hand
        string text = string.Join(
            '\n',
            "TITLE \"quarter\"",
            "LUT_3D_SIZE 2",
            "DOMAIN_MIN 0 0 0",
            "DOMAIN_MAX 4 4 4",
            "0 0 0", "1 0 0", "0 1 0", "1 1 0", "0 0 1", "1 0 1", "0 1 1", "1 1 1");
        LutChain chain = LutChain.FromCube(CubeLutFile.Parse(text));

        //Act
        float[] p = Pixel(chain, 1f, 2f, 8f);

        //Assert
        p[0].Should().BeApproximately(0.25f, 1e-6f);
        p[1].Should().BeApproximately(0.5f, 1e-6f);
        p[2].Should().Be(1f);
        chain.Label.Should().Be("quarter");
    }

    [Fact]
    public void FromCube_runs_a_combined_files_shaper_before_its_table()
    {
        //Arrange - a shaper halving 0..2 onto 0..1 (over a 0..2 domain), then an inverting table
        string text = string.Join(
            '\n',
            "LUT_1D_SIZE 2",
            "LUT_1D_INPUT_RANGE 0 2",
            "LUT_3D_SIZE 2",
            "0 0 0",
            "1 1 1",
            "1 1 1", "0 1 1", "1 0 1", "0 0 1", "1 1 0", "0 1 0", "1 0 0", "0 0 0");
        LutChain chain = LutChain.FromCube(CubeLutFile.Parse(text, "pair"));

        //Act
        float[] p = Pixel(chain, 1f, 0.5f, 2f);

        //Assert
        chain.Stages.Count.Should().Be(2);
        chain.Stages[0].Should().BeOfType<Lut1DStage>();
        p[0].Should().BeApproximately(0.5f, 1e-6f);
        p[1].Should().BeApproximately(0.75f, 1e-6f);
        p[2].Should().BeApproximately(0f, 1e-6f);
    }

    [Fact]
    public void Name_and_ProviderId_describe_the_chain()
    {
        //Arrange
        LutChain chain = ChainTestData.TypicalChain();

        //Assert
        chain.ProviderId.Should().Be(ColorManagement.BuiltInLutChainProviderId);
        chain.ProviderId.Should().Be("codebrix.lutchain");
        chain.Name.Should().StartWith("LUT chain 'typical' [matrix Rec709 to Rec2020 -> log2 shaper");
        chain.Name.Should().Contain("3-D lookup table, 33x33x33 nodes, tetrahedral");
        chain.Name.Should().EndWith("sRGB");
    }

    [Fact]
    public void ViewTransform_Apply_runs_a_chain_through_the_shared_output_stage_and_tags_it()
    {
        //Arrange - a chain that only encodes sRGB, so the expected bytes are known
        LutChain chain = new(new[] { new DisplayEncodingStage() }, DisplayEncoding.Srgb, "encode only");
        SceneLinearFilm film = new(new[] { 0.18f, 0.5f, 1f, 1f, 0.09f, 0f, 4f, 0.5f }, 2, 1, StraightTopDown);

        //Act
        using Image<Rgba32> image = (Image<Rgba32>)ViewTransform.Apply(film, chain, new ViewTransformOptions { Dither = false });
        using Image<Rgba32> brighter = (Image<Rgba32>)ViewTransform.Apply(film, chain, new ViewTransformOptions { Dither = false, Exposure = 1f });
        ColorTransformTag tag = image.Metadata.ColorTransformTag;

        //Assert
        image[0, 0].Should().Be(new Rgba32(118, 188, 255, 255));
        image[1, 0].Should().Be(new Rgba32(85, 0, 255, 128));
        brighter[1, 0].R.Should().Be(118);      // 0.09 one stop up is 0.18
        tag.ProviderId.Should().Be("codebrix.lutchain");
        tag.TransformName.Should().Be(chain.Name);
        tag.OutputEncoding.Should().Be(DisplayEncoding.Srgb);
        tag.IsFallback.Should().BeFalse();
    }

    [Fact]
    public void OutputEncoding_is_what_the_caller_declares()
    {
        //Arrange
        LutChain p3 = new(new[] { new DisplayEncodingStage(DisplayEncoding.DisplayP3) }, DisplayEncoding.DisplayP3);
        LutChain other = new(Array.Empty<LutChainStage>(), DisplayEncoding.Other);
        SceneLinearFilm film = new(new[] { 0.5f, 0.5f, 0.5f, 1f }, 1, 1, StraightTopDown);

        //Act
        using Image image = ViewTransform.Apply(film, p3);

        //Assert
        image.Metadata.ColorTransformTag.OutputEncoding.Should().Be(DisplayEncoding.DisplayP3);
        other.OutputEncoding.Should().Be(DisplayEncoding.Other);
        other.Name.Should().EndWith("other encoding");
    }

    [Fact]
    public void a_typical_chain_gives_the_same_image_whatever_the_degree_of_parallelism()
    {
        //Arrange
        float[] pixels = ChainTestData.RandomFilm(300, 77, 5);
        SceneLinearFilm film = new(pixels, 300, 77);
        LutChain chain = ChainTestData.TypicalChain();

        //Act
        using Image<Rgba64> serial = (Image<Rgba64>)ViewTransform.Apply(film, chain, new ViewTransformOptions { Dither = false, BitDepth = OutputBitDepth.Bits16, Configuration = new Configuration { MaxDegreeOfParallelism = 1 } });
        using Image<Rgba64> parallel = (Image<Rgba64>)ViewTransform.Apply(film, chain, new ViewTransformOptions { Dither = false, BitDepth = OutputBitDepth.Bits16 });

        //Assert
        for (int y = 0; y < 77; y++)
        {
            for (int x = 0; x < 300; x++)
            {
                parallel[x, y].Should().Be(serial[x, y]);
            }
        }
    }

    [Fact]
    public void Apply_from_many_threads_on_separate_rows_matches_one_call_on_the_whole_block()
    {
        //Arrange
        const int width = 257;
        const int height = 64;
        LutChain chain = ChainTestData.TypicalChain();
        float[] whole = ChainTestData.RandomFilm(width, height, 9);
        float[] rows = (float[])whole.Clone();

        //Act
        chain.Apply(whole, width, height, width * 4);
        Parallel.For(0, height, y => chain.Apply(rows.AsSpan(y * width * 4, width * 4), width, 1, width * 4));

        //Assert
        rows.Should().Equal(whole);
    }

    [Fact]
    public void Apply_with_a_stride_leaves_the_padding_alone()
    {
        //Arrange - two rows of one pixel, each row padded by four floats
        LutChain chain = new(new CdlStage(slope: 2f));
        float[] pixels = { 0.1f, 0.2f, 0.3f, 1f, 9f, 9f, 9f, 9f, 0.4f, 0.5f, 0.6f, 1f };

        //Act
        chain.Apply(pixels, 1, 2, 8);

        //Assert
        pixels.Should().Equal(new[] { 0.2f, 0.4f, 0.6f, 1f, 9f, 9f, 9f, 9f, 0.8f, 1f, 1.2f, 1f });
    }

    [Fact]
    public void Apply_rejects_a_block_too_short_for_its_size()
        => ((Action)(() => new LutChain().Apply(new float[7], 2, 1, 8))).Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void constructor_rejects_a_null_stage()
        => ((Action)(() => _ = new LutChain(new CdlStage(), null))).Should().Throw<ArgumentNullException>();
}
