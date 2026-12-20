// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers;
using CodeBrix.Imaging.IO;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Pbm; //Was previously: namespace SixLabors.ImageSharp.Formats.Pbm;

/// <summary>
/// Pixel decoding methods for the PBM plain encoding.
/// </summary>
internal class PlainDecoder
{
    private static readonly L8 White = new(255);
    private static readonly L8 Black = new(0);

    /// <summary>
    /// Decode the specified pixels.
    /// </summary>
    /// <typeparam name="TPixel">The type of pixel to encode to.</typeparam>
    /// <param name="configuration">The configuration.</param>
    /// <param name="pixels">The pixel array to encode into.</param>
    /// <param name="stream">The stream to read the data from.</param>
    /// <param name="colorType">The ColorType to decode.</param>
    /// <param name="componentType">Data type of the pixles components.</param>
    /// <param name="maxValue">The maximum sample value declared in the header (ignored for black and white).</param>
    /// <remarks>
    /// If the raster ends early, the pixels read so far are kept and the remaining pixels are left untouched.
    /// As in earlier versions, a stray character where a sample should start reads as a sample of 0 (white for black
    /// and white), and a stray character directly after a number is ignored.
    /// </remarks>
    public static void Process<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, PbmColorType colorType, PbmComponentType componentType, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        if (colorType == PbmColorType.Grayscale)
        {
            if (componentType == PbmComponentType.Byte)
            {
                ProcessGrayscale(configuration, pixels, stream, maxValue);
            }
            else
            {
                ProcessWideGrayscale(configuration, pixels, stream, maxValue);
            }
        }
        else if (colorType == PbmColorType.Rgb)
        {
            if (componentType == PbmComponentType.Byte)
            {
                ProcessRgb(configuration, pixels, stream, maxValue);
            }
            else
            {
                ProcessWideRgb(configuration, pixels, stream, maxValue);
            }
        }
        else
        {
            ProcessBlackAndWhite(configuration, pixels, stream);
        }
    }

    /// <summary>
    /// Reads the next decimal sample, skipping whitespace and comments before it, and scales it to 0..targetMax.
    /// </summary>
    /// <returns><see langword="false"/> if the raster ended before another sample.</returns>
    private static bool TryReadSample(BufferedReadStream stream, int maxValue, int targetMax, out int sample)
    {
        sample = 0;
        if (!stream.SkipWhitespaceAndComments())
        {
            return false;
        }

        if (!stream.ReadDecimal(out var value))
        {
            // Lenient, as in earlier versions: a stray character reads as a sample of 0.
            stream.ReadByte();
            return true;
        }

        stream.SkipStrayTerminator();
        sample = PbmDecoderCore.ScaleSample(value, maxValue, targetMax);
        return true;
    }

    private static void ProcessGrayscale<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<L8>(width);
        var rowSpan = row.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var count = 0;
            while (count < width && TryReadSample(stream, maxValue, 255, out var value))
            {
                rowSpan[count++] = new L8((byte)value);
            }

            PixelOperations<TPixel>.Instance.FromL8(
                configuration,
                rowSpan.Slice(0, count),
                pixels.DangerousGetRowSpan(y).Slice(0, count));

            if (count < width)
            {
                return;
            }
        }
    }

    private static void ProcessWideGrayscale<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<L16>(width);
        var rowSpan = row.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var count = 0;
            while (count < width && TryReadSample(stream, maxValue, 65535, out var value))
            {
                rowSpan[count++] = new L16((ushort)value);
            }

            PixelOperations<TPixel>.Instance.FromL16(
                configuration,
                rowSpan.Slice(0, count),
                pixels.DangerousGetRowSpan(y).Slice(0, count));

            if (count < width)
            {
                return;
            }
        }
    }

    private static void ProcessRgb<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<Rgb24>(width);
        var rowSpan = row.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var count = 0;
            while (count < width &&
                TryReadSample(stream, maxValue, 255, out var red) &&
                TryReadSample(stream, maxValue, 255, out var green) &&
                TryReadSample(stream, maxValue, 255, out var blue))
            {
                rowSpan[count++] = new Rgb24((byte)red, (byte)green, (byte)blue);
            }

            PixelOperations<TPixel>.Instance.FromRgb24(
                configuration,
                rowSpan.Slice(0, count),
                pixels.DangerousGetRowSpan(y).Slice(0, count));

            if (count < width)
            {
                return;
            }
        }
    }

    private static void ProcessWideRgb<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<Rgb48>(width);
        var rowSpan = row.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var count = 0;
            while (count < width &&
                TryReadSample(stream, maxValue, 65535, out var red) &&
                TryReadSample(stream, maxValue, 65535, out var green) &&
                TryReadSample(stream, maxValue, 65535, out var blue))
            {
                rowSpan[count++] = new Rgb48((ushort)red, (ushort)green, (ushort)blue);
            }

            PixelOperations<TPixel>.Instance.FromRgb48(
                configuration,
                rowSpan.Slice(0, count),
                pixels.DangerousGetRowSpan(y).Slice(0, count));

            if (count < width)
            {
                return;
            }
        }
    }

    private static void ProcessBlackAndWhite<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<L8>(width);
        var rowSpan = row.GetSpan();

        for (var y = 0; y < height; y++)
        {
            // Each pixel is a single '0' (white) or '1' (black); whitespace between them is optional.
            // Lenient, as in earlier versions: other digits read as black, other stray characters as white, and a
            // stray character directly after a digit is ignored.
            var count = 0;
            while (count < width && stream.SkipWhitespaceAndComments())
            {
                var value = stream.ReadByte();
                var isDigit = (uint)(value - 0x30) <= 9;
                rowSpan[count++] = isDigit && value != 0x30 ? Black : White;
                if (isDigit)
                {
                    stream.SkipStrayTerminator();
                }
            }

            PixelOperations<TPixel>.Instance.FromL8(
                configuration,
                rowSpan.Slice(0, count),
                pixels.DangerousGetRowSpan(y).Slice(0, count));

            if (count < width)
            {
                return;
            }
        }
    }
}
