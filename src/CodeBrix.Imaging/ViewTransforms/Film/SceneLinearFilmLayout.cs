using System;

namespace CodeBrix.Imaging.ViewTransforms.Film;

/// <summary>
/// Describes how the floats of a <see cref="SceneLinearFilm"/> are laid out. The defaults describe float32 film that is
/// tightly packed, four floats per pixel in R, G, B, A order, stored bottom row first, with premultiplied alpha.
/// Colour is always scene-linear with Rec.709 primaries and may contain values above 1, negative values, NaN and
/// infinity; those are sanitized as the film is read.
/// </summary>
public sealed record SceneLinearFilmLayout
{
    private readonly int components = 4;
    private readonly int rowStride;

    /// <summary>Gets the default layout: 4 components, bottom-to-top rows, premultiplied alpha, tightly packed.</summary>
    public static SceneLinearFilmLayout Default { get; } = new();

    /// <summary>
    /// Gets the number of floats per pixel: 4 (R, G, B, A) or 3 (R, G, B; alpha is taken as 1). The default is 4.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not 3 or 4. Single-channel (and two-channel) film is rejected.</exception>
    public int Components
    {
        get => this.components;
        init
        {
            if (value != 3 && value != 4)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(this.Components),
                    value,
                    value == 1
                        ? "Single-channel (1-component) film is not supported: a scene-linear film needs 3 (RGB) or 4 (RGBA) floats per pixel."
                        : "A scene-linear film needs 3 (RGB) or 4 (RGBA) floats per pixel.");
            }

            this.components = value;
        }
    }

    /// <summary>Gets the vertical order of the stored rows. The default is <see cref="FilmRowOrder.BottomToTop"/>.</summary>
    public FilmRowOrder RowOrder { get; init; } = FilmRowOrder.BottomToTop;

    /// <summary>
    /// Gets how alpha relates to colour. The default is <see cref="FilmAlpha.Premultiplied"/>. Ignored when
    /// <see cref="Components"/> is 3.
    /// </summary>
    public FilmAlpha Alpha { get; init; } = FilmAlpha.Premultiplied;

    /// <summary>
    /// Gets the distance, in floats, between the starts of consecutive stored rows. 0 (the default) means tightly
    /// packed, that is width * <see cref="Components"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int RowStride
    {
        get => this.rowStride;
        init
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(this.RowStride), value, "The row stride cannot be negative.");
            }

            this.rowStride = value;
        }
    }

    /// <summary>Gets the effective row stride, in floats, for a film of the given width.</summary>
    /// <param name="width">The film width in pixels.</param>
    /// <returns><see cref="RowStride"/>, or width * <see cref="Components"/> when <see cref="RowStride"/> is 0.</returns>
    public int GetStride(int width) => this.rowStride == 0 ? width * this.components : this.rowStride;

    /// <summary>Checks that a buffer of <paramref name="length"/> floats holds a film of the given size in this layout.</summary>
    /// <param name="length">The number of floats available.</param>
    /// <param name="width">The film width in pixels.</param>
    /// <param name="height">The film height in pixels.</param>
    /// <exception cref="ArgumentOutOfRangeException">The size is not positive, the stride is shorter than a row, or the buffer is too short.</exception>
    public void Validate(int length, int width, int height)
    {
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "The film width must be positive.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "The film height must be positive.");
        }

        long row = (long)width * this.components;
        long stride = this.rowStride == 0 ? row : this.rowStride;
        if (stride < row)
        {
            throw new ArgumentOutOfRangeException(nameof(this.RowStride), this.rowStride, $"The row stride must be at least width * components ({row}).");
        }

        long needed = ((height - 1) * stride) + row;
        if (needed > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "The film is too large to address.");
        }

        if (length < needed)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, $"The film buffer holds {length} floats but this layout needs at least {needed}.");
        }
    }
}
