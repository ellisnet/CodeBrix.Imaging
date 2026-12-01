namespace CodeBrix.Imaging.ViewTransforms.Agx;

/// <summary>
/// Settings for <see cref="ViewTransform.AgX(Film.SceneLinearFilm, AgxOptions)"/>: the shared exposure and output
/// settings of <see cref="ViewTransformOptions"/> plus the look, display and parameters of the built-in AgX transform.
/// </summary>
public sealed class AgxOptions : ViewTransformOptions
{
    /// <summary>Gets or sets the log-domain look. <see langword="null"/> or <see cref="AgxLook.None"/> (the default) means no grade.</summary>
    public AgxLook Look { get; set; } = AgxLook.None;

    /// <summary>
    /// Gets or sets the display encoding: <see cref="DisplayEncoding.Srgb"/> (the default) or
    /// <see cref="DisplayEncoding.DisplayP3"/>.
    /// </summary>
    public DisplayEncoding Display { get; set; } = DisplayEncoding.Srgb;

    /// <summary>Gets or sets the AgX parameters. <see langword="null"/> means <see cref="AgxParameters.Default"/>.</summary>
    public AgxParameters Parameters { get; set; } = AgxParameters.Default;
}
