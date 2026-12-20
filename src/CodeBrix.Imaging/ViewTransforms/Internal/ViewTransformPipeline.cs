using System;
using System.Buffers;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.ViewTransforms.Providers;

namespace CodeBrix.Imaging.ViewTransforms.Internal;

/// <summary>
/// The shared pipeline around every <see cref="IColorTransform"/>: read the film (rows in top-down order, exposure,
/// unpremultiply, sanitize), apply the transform, then dither, quantize and write the image rows. Rows are processed in
/// bands in parallel; every pixel is independent, so the result does not depend on the degree of parallelism.
/// </summary>
internal static class ViewTransformPipeline
{
    /// <summary>Scene-linear values above this (including +infinity) are clamped to it; it is the largest finite half-float value.</summary>
    public const float SanitizeLimit = 65504f;

    private const int BandRows = 8;

    public static Image Run(FilmRows source, IColorTransform transform, ViewTransformOptions options, ColorTransformTag tag)
    {
        if (transform is null)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        options ??= new ViewTransformOptions();
        if (!float.IsFinite(options.Exposure))
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.Exposure, "Exposure must be finite.");
        }

        Configuration configuration = options.Configuration ?? Configuration.Default;
        float gain = (float)Math.Pow(2.0, options.Exposure);
        int width = source.Width;
        int height = source.Height;
        bool premultipliedOut = options.Alpha == AlphaOutput.Premultiplied;
        bool dither = options.Dither;
        uint seedHash = TpdfDither.SeedHash(options.DitherSeed);
        bool eight = options.BitDepth switch
        {
            OutputBitDepth.Bits8 => true,
            OutputBitDepth.Bits16 => false,
            _ => throw new ArgumentOutOfRangeException(nameof(options), options.BitDepth, "Unknown bit depth."),
        };

        Image<Rgba32> image8 = eight ? new Image<Rgba32>(configuration, width, height) : null;
        Image<Rgba64> image16 = eight ? null : new Image<Rgba64>(configuration, width, height);
        Image image = eight ? image8 : image16;
        Buffer2D<Rgba32> buffer8 = image8?.GetRootFramePixelBuffer();
        Buffer2D<Rgba64> buffer16 = image16?.GetRootFramePixelBuffer();

        try
        {
            int bands = (height + BandRows - 1) / BandRows;
            ParallelOptions parallel = new() { MaxDegreeOfParallelism = configuration.MaxDegreeOfParallelism };
            Parallel.For(0, bands, parallel, band =>
            {
                int y0 = band * BandRows;
                int rows = Math.Min(BandRows, height - y0);
                int rowFloats = width * 4;
                float[] rented = ArrayPool<float>.Shared.Rent(rowFloats * rows);
                try
                {
                    Span<float> scratch = rented.AsSpan(0, rowFloats * rows);
                    for (int r = 0; r < rows; r++)
                    {
                        ReadRow(source.GetTopDownRow(y0 + r), scratch.Slice(r * rowFloats, rowFloats), source.Components, source.Premultiplied, gain);
                    }

                    transform.Apply(scratch, width, rows, rowFloats);

                    for (int r = 0; r < rows; r++)
                    {
                        int y = y0 + r;
                        ReadOnlySpan<float> src = scratch.Slice(r * rowFloats, rowFloats);
                        uint rowHash = TpdfDither.RowHash(seedHash, y);
                        if (eight)
                        {
                            WriteRow(src, MemoryMarshal.Cast<Rgba32, byte>(buffer8.DangerousGetRowSpan(y)), 255f, premultipliedOut, dither, rowHash);
                        }
                        else
                        {
                            WriteRow(src, MemoryMarshal.Cast<Rgba64, ushort>(buffer16.DangerousGetRowSpan(y)), 65535f, premultipliedOut, dither, rowHash);
                        }
                    }
                }
                finally
                {
                    ArrayPool<float>.Shared.Return(rented);
                }
            });
        }
        catch (AggregateException ex) when (ex.InnerExceptions.Count == 1)
        {
            image.Dispose();
            ExceptionDispatchInfo.Capture(ex.InnerExceptions[0]).Throw();
            throw;
        }
        catch
        {
            image.Dispose();
            throw;
        }

        image.Metadata.ColorTransformTag = tag ?? ColorTransformTag.For(transform);

        // Describe the encoding the transform actually wrote; metadata only, the pixels are final. A profile the
        // caller supplied in the options takes the place of the automatic one.
        if (options.IccProfile != null)
        {
            image.Metadata.IccProfile = options.IccProfile.DeepClone();
        }
        else
        {
            DisplayEncodingIccProfiles.AttachTo(image.Metadata, transform.OutputEncoding);
        }
        return image;
    }

    /// <summary>
    /// Input stage: exposure, unpremultiply (alpha 0 keeps the stored colour, no division), sanitize (NaN and negatives
    /// to 0, values above <see cref="SanitizeLimit"/> clamped), alpha to [0, 1] (NaN to 0).
    /// </summary>
    internal static void ReadRow(ReadOnlySpan<float> src, Span<float> dst, int components, bool premultiplied, float gain)
    {
        int width = dst.Length / 4;
        for (int x = 0; x < width; x++)
        {
            int si = x * components;
            float r = src[si] * gain;
            float g = src[si + 1] * gain;
            float b = src[si + 2] * gain;
            float a = components == 4 ? src[si + 3] : 1f;
            a = a > 0f ? (a < 1f ? a : 1f) : 0f;
            if (premultiplied && a > 0f && components == 4)
            {
                float inv = 1f / a;
                r *= inv;
                g *= inv;
                b *= inv;
            }

            int di = x * 4;
            dst[di] = Sanitize(r);
            dst[di + 1] = Sanitize(g);
            dst[di + 2] = Sanitize(b);
            dst[di + 3] = a;
        }
    }

    private static float Sanitize(float v) => v > 0f ? (v < SanitizeLimit ? v : SanitizeLimit) : 0f;

    private static void WriteRow(ReadOnlySpan<float> src, Span<byte> dst, float max, bool premultipliedOut, bool dither, uint rowHash)
    {
        int width = src.Length / 4;
        for (int x = 0; x < width; x++)
        {
            int i = x * 4;
            float a = src[i + 3];
            a = a > 0f ? (a < 1f ? a : 1f) : 0f;
            uint pixelHash = dither ? TpdfDither.PixelHash(rowHash, x) : 0u;
            for (int c = 0; c < 3; c++)
            {
                dst[i + c] = (byte)Quantize(src[i + c], a, max, premultipliedOut, dither, pixelHash, c);
            }

            dst[i + 3] = (byte)(int)((a * max) + 0.5f);
        }
    }

    private static void WriteRow(ReadOnlySpan<float> src, Span<ushort> dst, float max, bool premultipliedOut, bool dither, uint rowHash)
    {
        int width = src.Length / 4;
        for (int x = 0; x < width; x++)
        {
            int i = x * 4;
            float a = src[i + 3];
            a = a > 0f ? (a < 1f ? a : 1f) : 0f;
            uint pixelHash = dither ? TpdfDither.PixelHash(rowHash, x) : 0u;
            for (int c = 0; c < 3; c++)
            {
                dst[i + c] = (ushort)Quantize(src[i + c], a, max, premultipliedOut, dither, pixelHash, c);
            }

            dst[i + 3] = (ushort)(int)((a * max) + 0.5f);
        }
    }

    private static int Quantize(float v, float a, float max, bool premultipliedOut, bool dither, uint pixelHash, int channel)
    {
        v = v > 0f ? (v < 1f ? v : 1f) : 0f;
        if (premultipliedOut)
        {
            v *= a;
        }

        float s = v * max;

        // Values within half a step of black or white are not dithered, so pure black and white stay clean.
        if (dither && s > 0.5f && s < max - 0.5f)
        {
            s += TpdfDither.Noise(pixelHash, channel);
        }

        int q = (int)MathF.Floor(s + 0.5f);
        return q < 0 ? 0 : (q > (int)max ? (int)max : q);
    }
}
