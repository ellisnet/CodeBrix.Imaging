using System;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.ViewTransforms.Film;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

public class SceneLinearFilmTests
{
    [Fact]
    public void Default_matches_renderer_film_layout()
    {
        //Arrange
        SceneLinearFilmLayout layout = SceneLinearFilmLayout.Default;

        //Assert
        layout.Components.Should().Be(4);
        layout.RowOrder.Should().Be(FilmRowOrder.BottomToTop);
        layout.Alpha.Should().Be(FilmAlpha.Premultiplied);
        layout.RowStride.Should().Be(0);
        layout.GetStride(10).Should().Be(40);
    }

    [Fact]
    public void Components_rejects_single_channel_film()
    {
        //Arrange
        Action act = () => _ = new SceneLinearFilmLayout { Components = 1 };

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>().And.Message.Should().Contain("Single-channel");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(5)]
    public void Components_rejects_unsupported_counts(int components)
    {
        //Arrange
        Action act = () => _ = new SceneLinearFilmLayout { Components = components };

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void constructor_wraps_memory_without_copying()
    {
        //Arrange
        float[] pixels = new float[2 * 2 * 4];

        //Act
        SceneLinearFilm film = new(pixels, 2, 2);

        //Assert
        MemoryMarshal.TryGetArray(film.Pixels, out ArraySegment<float> segment).Should().BeTrue();
        segment.Array.Should().BeSameAs(pixels);
        film.Layout.Should().BeSameAs(SceneLinearFilmLayout.Default);
    }

    [Fact]
    public void constructor_rejects_short_buffer()
    {
        //Arrange
        Action act = () => _ = new SceneLinearFilm(new float[15], 2, 2);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    public void constructor_rejects_non_positive_size(int width, int height)
    {
        //Arrange
        Action act = () => _ = new SceneLinearFilm(new float[64], width, height);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void constructor_rejects_stride_shorter_than_a_row()
    {
        //Arrange
        SceneLinearFilmLayout layout = new() { RowStride = 7 };
        Action act = () => _ = new SceneLinearFilm(new float[64], 2, 2, layout);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void constructor_accepts_padded_stride_and_three_components()
    {
        //Arrange
        SceneLinearFilmLayout layout = new() { Components = 3, RowStride = 8 };

        //Act
        SceneLinearFilm film = new(new float[8 + 6], 2, 2, layout);

        //Assert
        film.Layout.GetStride(2).Should().Be(8);
    }
}
