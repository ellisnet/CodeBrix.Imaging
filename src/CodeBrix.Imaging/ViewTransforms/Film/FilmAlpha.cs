namespace CodeBrix.Imaging.ViewTransforms.Film;

/// <summary>
/// How the alpha channel of a <see cref="SceneLinearFilm"/> relates to its colour channels.
/// </summary>
public enum FilmAlpha
{
    /// <summary>Premultiplied (associated) alpha: the colour channels are already multiplied by alpha.</summary>
    Premultiplied = 0,

    /// <summary>Straight (unassociated) alpha: the colour channels are not scaled by alpha.</summary>
    Straight = 1,
}
