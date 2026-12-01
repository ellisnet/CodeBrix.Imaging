namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// Selects how alpha is represented in the image a view transform produces.
/// </summary>
public enum AlphaOutput
{
    /// <summary>
    /// Straight (unassociated) alpha: the colour channels hold the display-encoded colour and are not scaled by alpha.
    /// This is the representation every <see cref="Image"/> in this library assumes.
    /// </summary>
    Straight = 0,

    /// <summary>
    /// Premultiplied (associated) alpha: each display-encoded colour channel is multiplied by alpha before quantizing.
    /// </summary>
    Premultiplied = 1,
}
