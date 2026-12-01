namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// Settings for <see cref="ColorTransformBaker.Bake"/>: the size of the baked 3-D table, the size of the 1-D shaper
/// in front of it, and the scene-linear range the shaper covers.
/// </summary>
public sealed class LutBakeOptions
{
    /// <summary>The default <see cref="LutSize"/>.</summary>
    public const int DefaultLutSize = 33;

    /// <summary>The default <see cref="ShaperSize"/>.</summary>
    public const int DefaultShaperSize = 16384;

    /// <summary>
    /// Gets or sets the number of nodes along each axis of the baked 3-D table, 2 to 129. The default is 33.
    /// </summary>
    public int LutSize { get; set; } = DefaultLutSize;

    /// <summary>
    /// Gets or sets the number of points of the baked 1-D shaper, 2 to 65536. The default is 16384.
    /// </summary>
    /// <remarks>
    /// A ".cube" 1-D table samples its input linearly from 0 to the top of the shaper range, so the shaper is
    /// coarse near black: values below one step (the top of the range divided by <c>ShaperSize - 1</c>) are
    /// interpolated linearly between 0 and that step. More points move that region further into the shadows at
    /// the cost of a larger file.
    /// </remarks>
    public int ShaperSize { get; set; } = DefaultShaperSize;

    /// <summary>
    /// Gets or sets the log2 encoding the 3-D table is indexed by; its <see cref="Log2ShaperStage.LinearMaximum"/>
    /// is the top of the baked shaper's domain, and values above it clip. <see langword="null"/> (the default) means
    /// the first stage of a <see cref="LutChain"/> when that is a forward <see cref="Log2ShaperStage"/>, and
    /// otherwise <c>new Log2ShaperStage()</c> (-10 to +6.5 stops around 0.18). An inverse stage is used as its
    /// forward counterpart.
    /// </summary>
    public Log2ShaperStage Shaper { get; set; }

    /// <summary>Gets or sets the TITLE recorded in the baked table, or <see langword="null"/> for one naming the baked transform.</summary>
    public string Title { get; set; }
}
