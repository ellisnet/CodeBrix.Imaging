using System;
using System.Collections.Generic;
using CodeBrix.Imaging.ViewTransforms.Chains;

namespace CodeBrix.Imaging.ViewTransforms.Internal;

/// <summary>
/// Runs a list of <see cref="LutChainStage"/> instances over a block of interleaved RGBA pixels: the colour of each
/// run of up to <see cref="Chunk"/> pixels is split into red, green and blue planes on the stack, every stage
/// processes the planes in turn, and the result is written back. Alpha is never touched. Only stack memory is used,
/// so concurrent calls on different blocks are safe.
/// </summary>
internal static class PlanarStages
{
    /// <summary>The number of pixels processed per stage call.</summary>
    public const int Chunk = 64;

    /// <summary>Checks the block arguments of <see cref="IColorTransform.Apply"/>.</summary>
    /// <returns><see langword="false"/> when the block is empty and there is nothing to do.</returns>
    public static bool ValidateBlock(Span<float> pixels, int width, int height, int stride)
    {
        if (width < 0 || height < 0)
        {
            throw new ArgumentOutOfRangeException(width < 0 ? nameof(width) : nameof(height), "The block size cannot be negative.");
        }

        if (width == 0 || height == 0)
        {
            return false;
        }

        if (stride < width * 4)
        {
            throw new ArgumentOutOfRangeException(nameof(stride), stride, "The stride must be at least width * 4.");
        }

        if (pixels.Length < ((long)(height - 1) * stride) + (width * 4))
        {
            throw new ArgumentOutOfRangeException(nameof(pixels), "The pixel block is too short for the given size and stride.");
        }

        return true;
    }

    /// <summary>Applies the stages, in order, to an already validated block.</summary>
    /// <param name="pixels">The block.</param>
    /// <param name="width">Pixels per row.</param>
    /// <param name="height">Rows.</param>
    /// <param name="stride">Floats between row starts.</param>
    /// <param name="stages">The stages; an empty list changes nothing.</param>
    /// <param name="sanitize">
    /// When set, the result is made a valid scene-linear view-transform input afterwards: NaN and negative values
    /// become 0 and values above <see cref="ViewTransformPipeline.SanitizeLimit"/> are clamped.
    /// </param>
    public static void Run(Span<float> pixels, int width, int height, int stride, IReadOnlyList<LutChainStage> stages, bool sanitize)
    {
        if (stages.Count == 0 && !sanitize)
        {
            return;
        }

        Span<float> work = stackalloc float[Chunk * 3];
        Span<float> r = work.Slice(0, Chunk);
        Span<float> g = work.Slice(Chunk, Chunk);
        Span<float> b = work.Slice(Chunk * 2, Chunk);

        for (int y = 0; y < height; y++)
        {
            Span<float> row = pixels.Slice(y * stride, width * 4);
            for (int start = 0; start < width; start += Chunk)
            {
                int n = Math.Min(Chunk, width - start);
                Span<float> block = row.Slice(start * 4, n * 4);
                for (int i = 0; i < n; i++)
                {
                    r[i] = block[i * 4];
                    g[i] = block[(i * 4) + 1];
                    b[i] = block[(i * 4) + 2];
                }

                Span<float> pr = r.Slice(0, n);
                Span<float> pg = g.Slice(0, n);
                Span<float> pb = b.Slice(0, n);
                for (int s = 0; s < stages.Count; s++)
                {
                    stages[s].Apply(pr, pg, pb);
                }

                if (sanitize)
                {
                    for (int i = 0; i < n; i++)
                    {
                        block[i * 4] = Sanitize(r[i]);
                        block[(i * 4) + 1] = Sanitize(g[i]);
                        block[(i * 4) + 2] = Sanitize(b[i]);
                    }
                }
                else
                {
                    for (int i = 0; i < n; i++)
                    {
                        block[i * 4] = r[i];
                        block[(i * 4) + 1] = g[i];
                        block[(i * 4) + 2] = b[i];
                    }
                }
            }
        }
    }

    private static float Sanitize(float v)
        => v > 0f ? (v < ViewTransformPipeline.SanitizeLimit ? v : ViewTransformPipeline.SanitizeLimit) : 0f;
}
