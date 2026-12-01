using System;

namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// One step of a <see cref="LutChain"/> (or of a <see cref="Looks.ColorLook"/>): a matrix, a log2 shaper, a 1-D or
/// 3-D lookup table, a CDL grade or a display encoding. Stages are evaluated directly per pixel, in the order the
/// chain lists them, each seeing what the previous one produced.
/// </summary>
/// <remarks>
/// The set of stage types is closed: use <see cref="MatrixStage"/>, <see cref="Log2ShaperStage"/>,
/// <see cref="Lut1DStage"/>, <see cref="Lut3DStage"/>, <see cref="CdlStage"/> and <see cref="DisplayEncodingStage"/>.
/// Instances are immutable and safe to share between chains and threads.
/// </remarks>
public abstract class LutChainStage
{
    private protected LutChainStage()
    {
    }

    /// <summary>Gets a short description of the stage, used in the name of the chain that holds it.</summary>
    public abstract string Name { get; }

    /// <summary>Evaluates the stage for one colour.</summary>
    /// <param name="red">The red input.</param>
    /// <param name="green">The green input.</param>
    /// <param name="blue">The blue input.</param>
    /// <param name="outputRed">The red output.</param>
    /// <param name="outputGreen">The green output.</param>
    /// <param name="outputBlue">The blue output.</param>
    public void Sample(float red, float green, float blue, out float outputRed, out float outputGreen, out float outputBlue)
    {
        Span<float> r = stackalloc float[1] { red };
        Span<float> g = stackalloc float[1] { green };
        Span<float> b = stackalloc float[1] { blue };
        this.Apply(r, g, b);
        outputRed = r[0];
        outputGreen = g[0];
        outputBlue = b[0];
    }

    /// <inheritdoc/>
    public override string ToString() => this.Name;

    /// <summary>Applies the stage in place to planes of equal length.</summary>
    internal abstract void Apply(Span<float> red, Span<float> green, Span<float> blue);
}
