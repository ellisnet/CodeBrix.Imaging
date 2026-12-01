namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// Selects the integer precision of the image a view transform produces.
/// </summary>
public enum OutputBitDepth
{
    /// <summary>8 bits per channel; the result is an <c>Image&lt;Rgba32&gt;</c>.</summary>
    Bits8 = 0,

    /// <summary>16 bits per channel; the result is an <c>Image&lt;Rgba64&gt;</c>.</summary>
    Bits16 = 1,
}
