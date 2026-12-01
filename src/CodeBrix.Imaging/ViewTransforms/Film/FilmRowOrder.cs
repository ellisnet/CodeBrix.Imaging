namespace CodeBrix.Imaging.ViewTransforms.Film;

/// <summary>
/// The vertical order of the rows stored in a <see cref="SceneLinearFilm"/>.
/// </summary>
public enum FilmRowOrder
{
    /// <summary>Row 0 is the bottom row of the picture (the layout of most renderers' film buffers).</summary>
    BottomToTop = 0,

    /// <summary>Row 0 is the top row of the picture (the layout of an <see cref="Image"/>).</summary>
    TopToBottom = 1,
}
