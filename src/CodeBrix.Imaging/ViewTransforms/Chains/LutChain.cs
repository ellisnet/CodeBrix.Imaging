using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.Imaging.ViewTransforms.Internal;
using CodeBrix.Imaging.ViewTransforms.Luts;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// A view transform built from user-supplied stages - matrices, log2 shapers, 1-D and 3-D lookup tables, CDL grades
/// and display encodings - evaluated directly per pixel in the order given. It is an ALTERNATIVE to the built-in AgX
/// transform, never applied on top of it, and runs through the same exposure, dither and quantize stages:
/// <c>ViewTransform.Apply(film, chain, options)</c>.
/// </summary>
/// <remarks>
/// <para>
/// The first stage receives scene-linear Rec.709 values (exposure applied, finite, not negative, up to 65504); the
/// last stage must produce display-encoded values (nominally 0 to 1) in <see cref="OutputEncoding"/>, which the
/// chain declares rather than infers.
/// </para>
/// <para>
/// <b>A bare 3-D lookup table on scene-linear data clips everything above 1.0</b> (the top of a normal table
/// domain). For high-dynamic-range input put a shaper first - <see cref="Log2ShaperStage"/>, or the 1-D shaper of a
/// combined ".cube" file - and use a table built for the shaped values. A ".cube" file's DOMAIN_MIN / DOMAIN_MAX
/// (and LUT_1D_INPUT_RANGE / LUT_3D_INPUT_RANGE) are honoured.
/// </para>
/// <para>
/// Stages are evaluated directly, which is more precise than baking the chain into one table;
/// <see cref="Bake"/> does that when a single shaper + 3-D table is wanted (for example for a GPU). Instances are
/// immutable and safe to call from several threads at once. CodeBrix.Imaging includes no third-party LUTs.
/// </para>
/// </remarks>
public sealed class LutChain : IColorTransform
{
    private readonly LutChainStage[] stages;
    private readonly string label;

    /// <summary>Creates a chain.</summary>
    /// <param name="stages">The stages, in the order they run. An empty list gives the identity transform.</param>
    /// <param name="outputEncoding">The display encoding of what the last stage produces. The default is <see cref="DisplayEncoding.Srgb"/>.</param>
    /// <param name="name">A short label recorded in <see cref="Name"/>, or <see langword="null"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stages"/> is <see langword="null"/> or holds a <see langword="null"/> stage.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="outputEncoding"/> is not a defined value.</exception>
    public LutChain(IEnumerable<LutChainStage> stages, DisplayEncoding outputEncoding = DisplayEncoding.Srgb, string name = null)
    {
        if (stages is null)
        {
            throw new ArgumentNullException(nameof(stages));
        }

        this.stages = stages.ToArray();
        if (Array.IndexOf(this.stages, null) >= 0)
        {
            throw new ArgumentNullException(nameof(stages), "A LUT chain cannot hold a null stage.");
        }

        if (outputEncoding != DisplayEncoding.Srgb && outputEncoding != DisplayEncoding.DisplayP3 && outputEncoding != DisplayEncoding.Other)
        {
            throw new ArgumentOutOfRangeException(nameof(outputEncoding), outputEncoding, "Unknown display encoding.");
        }

        this.OutputEncoding = outputEncoding;
        this.label = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
    }

    /// <summary>Creates a chain from stages, with the default sRGB output encoding.</summary>
    /// <param name="stages">The stages, in the order they run.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stages"/> is <see langword="null"/> or holds a <see langword="null"/> stage.</exception>
    public LutChain(params LutChainStage[] stages)
        : this((IEnumerable<LutChainStage>)stages)
    {
    }

    /// <summary>Gets the stages, in the order they run.</summary>
    public IReadOnlyList<LutChainStage> Stages => this.stages;

    /// <summary>Gets the label given at construction, or <see langword="null"/>.</summary>
    public string Label => this.label;

    /// <inheritdoc/>
    /// <remarks>Always <see cref="ColorManagement.BuiltInLutChainProviderId"/>.</remarks>
    public string ProviderId => ColorManagement.BuiltInLutChainProviderId;

    /// <inheritdoc/>
    public string Name
        => "LUT chain" + (this.label is null ? string.Empty : " '" + this.label + "'")
           + " [" + (this.stages.Length == 0 ? "identity" : string.Join(" -> ", this.stages.Select(s => s.Name))) + "], "
           + EncodingName(this.OutputEncoding);

    /// <inheritdoc/>
    public DisplayEncoding OutputEncoding { get; }

    /// <summary>
    /// Creates a chain from what a ".cube" file held: its 3-D table, its 1-D curves, or (for a combined file) its
    /// 1-D shaper followed by its 3-D table. The file's domain is honoured; remember that a table without a shaper
    /// clips scene-linear input above its domain.
    /// </summary>
    /// <param name="cube">The parsed file.</param>
    /// <param name="interpolation">How the 3-D table is interpolated. The default is <see cref="LutInterpolation.Tetrahedral"/>.</param>
    /// <param name="outputEncoding">The display encoding of the table's output. The default is <see cref="DisplayEncoding.Srgb"/>.</param>
    /// <returns>The chain, labelled with the file's name.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="cube"/> is <see langword="null"/>.</exception>
    public static LutChain FromCube(CubeLut cube, LutInterpolation interpolation = LutInterpolation.Tetrahedral, DisplayEncoding outputEncoding = DisplayEncoding.Srgb)
        => new(StagesOf(cube, interpolation), outputEncoding, cube.Name);

    /// <summary>Reads a ".cube" file and creates a chain from it, as <see cref="FromCube"/> does.</summary>
    /// <param name="path">The file's path.</param>
    /// <param name="interpolation">How the 3-D table is interpolated. The default is <see cref="LutInterpolation.Tetrahedral"/>.</param>
    /// <param name="outputEncoding">The display encoding of the table's output. The default is <see cref="DisplayEncoding.Srgb"/>.</param>
    /// <returns>The chain.</returns>
    /// <exception cref="ArgumentException"><paramref name="path"/> is null or blank.</exception>
    /// <exception cref="System.IO.FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="System.IO.InvalidDataException">The file is not a readable ".cube" table.</exception>
    public static LutChain FromCubeFile(string path, LutInterpolation interpolation = LutInterpolation.Tetrahedral, DisplayEncoding outputEncoding = DisplayEncoding.Srgb)
        => FromCube(CubeLutFile.ReadFile(path), interpolation, outputEncoding);

    /// <summary>
    /// Bakes the chain into a single 1-D shaper plus 3-D table (see <see cref="ColorTransformBaker.Bake"/>). When
    /// <paramref name="options"/> names no shaper and the chain starts with a forward <see cref="Log2ShaperStage"/>,
    /// that stage's range is used for the shaper.
    /// </summary>
    /// <param name="options">The bake settings; <see langword="null"/> means defaults.</param>
    /// <returns>The baked tables, ready for <see cref="CubeLutFile.Write(CubeLut, string)"/>.</returns>
    public CubeLut Bake(LutBakeOptions options = null) => ColorTransformBaker.Bake(this, options);

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The size or stride is invalid, or <paramref name="pixels"/> is too short.</exception>
    public void Apply(Span<float> pixels, int width, int height, int stride)
    {
        if (PlanarStages.ValidateBlock(pixels, width, height, stride))
        {
            PlanarStages.Run(pixels, width, height, stride, this.stages, sanitize: false);
        }
    }

    /// <inheritdoc/>
    public override string ToString() => this.Name;

    /// <summary>Gets the stages that apply what a ".cube" file held.</summary>
    internal static LutChainStage[] StagesOf(CubeLut cube, LutInterpolation interpolation)
    {
        if (cube is null)
        {
            throw new ArgumentNullException(nameof(cube));
        }

        if (cube.IsCombined)
        {
            return new LutChainStage[] { new Lut1DStage(cube.Lut1D), new Lut3DStage(cube.Lut3D, interpolation) };
        }

        return cube.IsThreeDimensional
            ? new LutChainStage[] { new Lut3DStage(cube.Lut3D, interpolation) }
            : new LutChainStage[] { new Lut1DStage(cube.Lut1D) };
    }

    internal static string EncodingName(DisplayEncoding encoding) => encoding switch
    {
        DisplayEncoding.Srgb => "sRGB",
        DisplayEncoding.DisplayP3 => "Display P3",
        _ => "other encoding",
    };
}
