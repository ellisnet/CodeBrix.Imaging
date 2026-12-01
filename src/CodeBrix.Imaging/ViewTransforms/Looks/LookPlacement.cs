namespace CodeBrix.Imaging.ViewTransforms.Looks;

/// <summary>
/// Where in the pipeline a <see cref="ColorLook"/> is applied.
/// </summary>
public enum LookPlacement
{
    /// <summary>
    /// On the scene-linear Rec.709 colour, after exposure and before the view transform. Works with every view
    /// transform; the result is sanitized (negative and NaN values to 0, values above 65504 clamped) before the view
    /// transform sees it.
    /// </summary>
    PreTransform = 0,

    /// <summary>
    /// Inside the view transform, on its log-encoded values. For the built-in AgX transform this is its
    /// <see cref="Agx.AgxLook"/> (a uniform CDL look is turned into one); for a <see cref="Chains.LutChain"/> the look's
    /// stages run right after the chain's first forward <see cref="Chains.Log2ShaperStage"/>. Other transforms have
    /// no accessible log domain: ask their provider for the look instead (<c>ColorTransformRequest.Look</c>).
    /// </summary>
    LogDomain = 1,

    /// <summary>
    /// On the display-encoded colour, after the view transform and before dither and quantizing. Works with every
    /// view transform; values outside 0..1 are clamped when the image is quantized.
    /// </summary>
    PostTransform = 2,
}
