using System;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Film;
using CodeBrix.Imaging.ViewTransforms.Providers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class ViewTransformTests
{
    private static readonly AgxOptions NoDither = new() { Dither = false };

    private static Rgba32 Single(SceneLinearFilm film, AgxOptions options = null)
    {
        using Image<Rgba32> image = (Image<Rgba32>)ViewTransform.AgX(film, options ?? NoDither);
        return image[0, 0];
    }

    private static Rgba32 Single(float r, float g, float b, float a, FilmAlpha alpha = FilmAlpha.Straight)
        => Single(new SceneLinearFilm(new[] { r, g, b, a }, 1, 1, new SceneLinearFilmLayout { Alpha = alpha }));

    private static float[] RandomFilm(int width, int height, int components, int seed)
    {
        Random random = new(seed);
        float[] film = new float[width * height * components];
        for (int i = 0; i < film.Length; i++)
        {
            film[i] = (float)(Math.Pow(2, (random.NextDouble() * 18) - 10) * random.NextDouble());
        }

        if (components == 4)
        {
            for (int i = 3; i < film.Length; i += 4)
            {
                film[i] = (float)random.NextDouble();
            }
        }

        return film;
    }

    [Fact]
    public void AgX_flips_bottom_to_top_rows_into_top_down_order()
    {
        //Arrange
        float[] pixels = { 4f, 4f, 4f, 1f, 0.01f, 0.01f, 0.01f, 1f };   // row 0 (bottom) bright, row 1 (top) dark
        SceneLinearFilm film = new(pixels, 1, 2);

        //Act
        using Image<Rgba32> image = (Image<Rgba32>)ViewTransform.AgX(film, NoDither);

        //Assert
        image[0, 0].R.Should().BeLessThan(image[0, 1].R);
    }

    [Fact]
    public void AgX_keeps_top_to_bottom_rows_in_order()
    {
        //Arrange
        float[] pixels = { 4f, 4f, 4f, 1f, 0.01f, 0.01f, 0.01f, 1f };
        SceneLinearFilm film = new(pixels, 1, 2, new SceneLinearFilmLayout { RowOrder = FilmRowOrder.TopToBottom });

        //Act
        using Image<Rgba32> image = (Image<Rgba32>)ViewTransform.AgX(film, NoDither);

        //Assert
        image[0, 0].R.Should().BeGreaterThan(image[0, 1].R);
    }

    [Fact]
    public void AgX_reads_three_component_film_as_opaque()
    {
        //Arrange
        SceneLinearFilm rgb = new(new[] { 0.3f, 0.1f, 0.05f }, 1, 1, new SceneLinearFilmLayout { Components = 3 });

        //Act
        Rgba32 three = Single(rgb);
        Rgba32 four = Single(0.3f, 0.1f, 0.05f, 1f);

        //Assert
        three.Should().Be(four);
        three.A.Should().Be(255);
    }

    [Fact]
    public void AgX_unpremultiplies_premultiplied_film()
    {
        //Act
        Rgba32 premultiplied = Single(0.09f, 0.045f, 0.02f, 0.5f, FilmAlpha.Premultiplied);
        Rgba32 straight = Single(0.18f, 0.09f, 0.04f, 0.5f, FilmAlpha.Straight);

        //Assert
        premultiplied.Should().Be(straight);
        premultiplied.A.Should().Be(128);
    }

    [Fact]
    public void AgX_handles_zero_alpha_without_dividing()
    {
        //Act
        Rgba32 zeroAlpha = Single(0.18f, 0.18f, 0.18f, 0f, FilmAlpha.Premultiplied);
        Rgba32 reference = Single(0.18f, 0.18f, 0.18f, 1f, FilmAlpha.Straight);

        //Assert
        zeroAlpha.A.Should().Be(0);
        zeroAlpha.R.Should().Be(reference.R);
        zeroAlpha.G.Should().Be(reference.G);
        zeroAlpha.B.Should().Be(reference.B);
    }

    [Fact]
    public void AgX_sanitizes_nan_infinity_and_negative_values()
    {
        //Arrange
        float[] pixels =
        {
            float.NaN, float.NaN, float.NaN, 1f,
            -1f, -5f, float.NegativeInfinity, 1f,
            float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, 1f,
            0.18f, 0.18f, 0.18f, float.NaN,
        };
        SceneLinearFilm film = new(pixels, 4, 1, new SceneLinearFilmLayout { Alpha = FilmAlpha.Straight });

        //Act
        using Image<Rgba32> image = (Image<Rgba32>)ViewTransform.AgX(film, NoDither);

        //Assert
        image[0, 0].Should().Be(new Rgba32(0, 0, 0, 255));
        image[1, 0].Should().Be(new Rgba32(0, 0, 0, 255));
        image[2, 0].Should().Be(new Rgba32(255, 255, 255, 255));
        image[3, 0].A.Should().Be(0);
    }

    [Fact]
    public void AgX_never_modifies_the_film()
    {
        //Arrange
        float[] pixels = RandomFilm(37, 11, 4, 3);
        pixels[5] = float.NaN;
        pixels[6] = float.PositiveInfinity;
        pixels[7] = 0f;
        pixels[8] = -2f;
        float[] copy = (float[])pixels.Clone();

        //Act
        ViewTransform.AgX(new SceneLinearFilm(pixels, 37, 11), new AgxOptions { Exposure = 2f, Look = AgxLook.Punchy }).Dispose();
        ViewTransform.AgX((ReadOnlySpan<float>)pixels, 37, 11).Dispose();

        //Assert
        for (int i = 0; i < pixels.Length; i++)
        {
            BitConverter.SingleToInt32Bits(pixels[i]).Should().Be(BitConverter.SingleToInt32Bits(copy[i]));
        }
    }

    [Fact]
    public void AgX_produces_rgba32_for_8_bit_output()
    {
        //Act
        using Image image = ViewTransform.AgX(new SceneLinearFilm(RandomFilm(4, 3, 4, 1), 4, 3));

        //Assert
        image.Should().BeOfType<Image<Rgba32>>();
        image.Width.Should().Be(4);
        image.Height.Should().Be(3);
    }

    [Fact]
    public void AgX_produces_rgba64_for_16_bit_output_consistent_with_8_bit()
    {
        //Arrange
        SceneLinearFilm film = new(RandomFilm(16, 4, 4, 2), 16, 4);

        //Act
        using Image<Rgba32> eight = (Image<Rgba32>)ViewTransform.AgX(film, NoDither);
        using Image<Rgba64> sixteen = (Image<Rgba64>)ViewTransform.AgX(film, new AgxOptions { Dither = false, BitDepth = OutputBitDepth.Bits16 });

        //Assert
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                ((double)sixteen[x, y].R / 257.0).Should().BeApproximately(eight[x, y].R, 0.51);
                ((double)sixteen[x, y].G / 257.0).Should().BeApproximately(eight[x, y].G, 0.51);
                ((double)sixteen[x, y].A / 257.0).Should().BeApproximately(eight[x, y].A, 0.51);
            }
        }
    }

    [Fact]
    public void AgX_dither_is_deterministic_and_seeded()
    {
        //Arrange
        SceneLinearFilm film = new(RandomFilm(64, 16, 4, 5), 64, 16);

        //Act
        using Image<Rgba32> a = (Image<Rgba32>)ViewTransform.AgX(film, new AgxOptions { DitherSeed = 7 });
        using Image<Rgba32> b = (Image<Rgba32>)ViewTransform.AgX(film, new AgxOptions { DitherSeed = 7, Configuration = new Configuration { MaxDegreeOfParallelism = 1 } });
        using Image<Rgba32> c = (Image<Rgba32>)ViewTransform.AgX(film, new AgxOptions { DitherSeed = 8 });

        //Assert
        int differences = 0;
        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 64; x++)
            {
                a[x, y].Should().Be(b[x, y]);
                differences += a[x, y] == c[x, y] ? 0 : 1;
            }
        }

        differences.Should().BeGreaterThan(0);
    }

    [Fact]
    public void AgX_dither_stays_within_one_step_and_spares_black_and_white()
    {
        //Arrange
        float[] pixels = new float[64 * 4];
        for (int x = 0; x < 64; x++)
        {
            float v = x == 0 ? 0f : x == 63 ? 1000f : 0.18f * MathF.Pow(2f, (x - 32) / 8f);
            pixels[x * 4] = pixels[(x * 4) + 1] = pixels[(x * 4) + 2] = v;
            pixels[(x * 4) + 3] = 1f;
        }

        SceneLinearFilm film = new(pixels, 64, 1);

        //Act
        using Image<Rgba32> plain = (Image<Rgba32>)ViewTransform.AgX(film, NoDither);
        using Image<Rgba32> dithered = (Image<Rgba32>)ViewTransform.AgX(film);

        //Assert
        dithered[0, 0].R.Should().Be(0);
        dithered[63, 0].R.Should().Be(255);
        for (int x = 0; x < 64; x++)
        {
            Math.Abs(dithered[x, 0].R - plain[x, 0].R).Should().BeLessThanOrEqualTo(1);
        }
    }

    [Fact]
    public void AgX_can_output_premultiplied_alpha()
    {
        //Arrange
        SceneLinearFilm film = new(new[] { 1f, 1f, 1f, 0.5f }, 1, 1, new SceneLinearFilmLayout { Alpha = FilmAlpha.Straight });

        //Act
        Rgba32 straight = Single(film);
        Rgba32 premultiplied = Single(film, new AgxOptions { Dither = false, Alpha = AlphaOutput.Premultiplied });

        //Assert
        ((double)premultiplied.R).Should().BeApproximately(straight.R * 0.5, 1.0);
        premultiplied.A.Should().Be(straight.A);
    }

    [Fact]
    public void AgX_applies_exposure_in_stops()
    {
        //Act
        Rgba32 brighter = Single(new SceneLinearFilm(new[] { 0.09f, 0.05f, 0.02f, 1f }, 1, 1), new AgxOptions { Dither = false, Exposure = 1f });
        Rgba32 reference = Single(new SceneLinearFilm(new[] { 0.18f, 0.10f, 0.04f, 1f }, 1, 1), NoDither);

        //Assert
        brighter.Should().Be(reference);
    }

    [Fact]
    public void AgX_span_and_image_sources_match_film_source()
    {
        //Arrange
        float[] pixels = RandomFilm(9, 5, 4, 11);
        SceneLinearFilmLayout layout = new() { RowOrder = FilmRowOrder.TopToBottom, Alpha = FilmAlpha.Straight };
        using Image<RgbaVector> source = new(9, 5);
        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 9; x++)
            {
                int i = ((y * 9) + x) * 4;
                source[x, y] = new RgbaVector(pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]);
            }
        }

        //Act
        using Image<Rgba32> fromFilm = (Image<Rgba32>)ViewTransform.AgX(new SceneLinearFilm(pixels, 9, 5, layout), NoDither);
        using Image<Rgba32> fromSpan = (Image<Rgba32>)ViewTransform.AgX((ReadOnlySpan<float>)pixels, 9, 5, layout, NoDither);
        using Image<Rgba32> fromImage = (Image<Rgba32>)ViewTransform.AgX(source, NoDither);

        //Assert
        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 9; x++)
            {
                fromSpan[x, y].Should().Be(fromFilm[x, y]);
                fromImage[x, y].Should().Be(fromFilm[x, y]);
            }
        }
    }

    [Fact]
    public void AgX_result_does_not_depend_on_parallelism()
    {
        //Arrange
        SceneLinearFilm film = new(RandomFilm(50, 41, 4, 13), 50, 41);

        //Act
        using Image<Rgba32> parallel = (Image<Rgba32>)ViewTransform.AgX(film);
        using Image<Rgba32> serial = (Image<Rgba32>)ViewTransform.AgX(film, new AgxOptions { Configuration = new Configuration { MaxDegreeOfParallelism = 1 } });

        //Assert
        for (int y = 0; y < 41; y++)
        {
            for (int x = 0; x < 50; x++)
            {
                parallel[x, y].Should().Be(serial[x, y]);
            }
        }
    }

    [Fact]
    public void AgX_tags_the_image_with_the_built_in_transform()
    {
        //Act
        using Image image = ViewTransform.AgX(new SceneLinearFilm(new float[4], 1, 1), new AgxOptions { Look = AgxLook.Punchy, Display = DisplayEncoding.DisplayP3 });
        using Image clone = image.CloneAs<Rgba32>();

        //Assert
        ColorTransformTag tag = image.Metadata.ColorTransformTag;
        tag.Should().NotBeNull();
        tag.ProviderId.Should().Be(ColorManagement.BuiltInAgxProviderId);
        tag.OutputEncoding.Should().Be(DisplayEncoding.DisplayP3);
        tag.TransformName.Should().Contain("Punchy");
        tag.IsFallback.Should().BeFalse();
        clone.Metadata.ColorTransformTag.Should().BeSameAs(tag);
    }

    [Fact]
    public void Apply_runs_any_color_transform_through_the_shared_output_stage()
    {
        //Arrange
        SceneLinearFilm film = new(new[] { 5f, 5f, 5f, 0.25f }, 1, 1, new SceneLinearFilmLayout { Alpha = FilmAlpha.Straight });
        ConstantColorTransform transform = new("test.constant", 0.5f);

        //Act
        using Image<Rgba64> image = (Image<Rgba64>)ViewTransform.Apply(film, transform, new ViewTransformOptions { Dither = false, BitDepth = OutputBitDepth.Bits16 });

        //Assert
        image[0, 0].R.Should().Be(32768);
        image[0, 0].A.Should().Be(16384);
        image.Metadata.ColorTransformTag.ProviderId.Should().Be("test.constant");
        image.Metadata.ColorTransformTag.OutputEncoding.Should().Be(DisplayEncoding.Other);
    }

    [Fact]
    public void Apply_rejects_null_transform()
    {
        //Arrange
        Action act = () => ViewTransform.Apply(new SceneLinearFilm(new float[4], 1, 1), (IColorTransform)null);

        //Assert
        act.Should().Throw<ArgumentNullException>();
    }
}
