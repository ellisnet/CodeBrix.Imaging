// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers;
using System.Buffers.Binary;
using CodeBrix.Imaging.IO;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Pbm; //Was previously: namespace SixLabors.ImageSharp.Formats.Pbm;

/// <summary>
/// Pixel decoding methods for the PBM binary encoding.
/// </summary>
internal class BinaryDecoder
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
    /// <exception cref="InvalidImageContentException">
    /// Thrown if the raster ends before every row has been read.
    /// </exception>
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

    private static void ReadRow(BufferedReadStream stream, Span<byte> row)
    {
        if (!stream.TryReadExactly(row))
        {
            throw new InvalidImageContentException("Reached EOF while reading the PBM raster.");
        }
    }

    /// <summary>
    /// Builds the table that maps 8-bit samples of the given maxval to 0..255, or returns <see langword="null"/>
    /// when maxval is 255 and no mapping is needed.
    /// </summary>
    private static byte[] CreateByteScaleTable(int maxValue)
    {
        if (maxValue == 255)
        {
            return null;
        }

        var table = new byte[256];
        for (var i = 0; i < table.Length; i++)
        {
            table[i] = (byte)PbmDecoderCore.ScaleSample(i, maxValue, 255);
        }

        return table;
    }

    private static void ScaleBytes(Span<byte> samples, byte[] table)
    {
        if (table == null)
        {
            return;
        }

        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = table[samples[i]];
        }
    }

    private static ushort ReadWideSample(ReadOnlySpan<byte> row, int index, int maxValue)
    {
        int value = BinaryPrimitives.ReadUInt16BigEndian(row.Slice(index * 2, 2));
        return maxValue == 65535 ? (ushort)value : (ushort)PbmDecoderCore.ScaleSample(value, maxValue, 65535);
    }

    private static void ProcessGrayscale<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int bytesPerPixel = 1;
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width * bytesPerPixel);
        var rowSpan = row.GetSpan();
        var table = CreateByteScaleTable(maxValue);

        for (var y = 0; y < height; y++)
        {
            ReadRow(stream, rowSpan);
            ScaleBytes(rowSpan, table);

            var pixelSpan = pixels.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.FromL8Bytes(
                configuration,
                rowSpan,
                pixelSpan,
                width);
        }
    }

    private static void ProcessWideGrayscale<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int bytesPerPixel = 2;
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width * bytesPerPixel);
        var rowSpan = row.GetSpan();
        using var samples = allocator.Allocate<L16>(width);
        var sampleSpan = samples.GetSpan();

        for (var y = 0; y < height; y++)
        {
            ReadRow(stream, rowSpan);

            // Netpbm stores 16-bit samples most-significant byte first.
            for (var x = 0; x < width; x++)
            {
                sampleSpan[x] = new L16(ReadWideSample(rowSpan, x, maxValue));
            }

            var pixelSpan = pixels.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.FromL16(
                configuration,
                sampleSpan,
                pixelSpan);
        }
    }

    private static void ProcessRgb<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int bytesPerPixel = 3;
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width * bytesPerPixel);
        var rowSpan = row.GetSpan();
        var table = CreateByteScaleTable(maxValue);

        for (var y = 0; y < height; y++)
        {
            ReadRow(stream, rowSpan);
            ScaleBytes(rowSpan, table);

            var pixelSpan = pixels.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.FromRgb24Bytes(
                configuration,
                rowSpan,
                pixelSpan,
                width);
        }
    }

    private static void ProcessWideRgb<TPixel>(Configuration configuration, Buffer2D<TPixel> pixels, BufferedReadStream stream, int maxValue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int bytesPerPixel = 6;
        var width = pixels.Width;
        var height = pixels.Height;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width * bytesPerPixel);
        var rowSpan = row.GetSpan();
        using var samples = allocator.Allocate<Rgb48>(width);
        var sampleSpan = samples.GetSpan();

        for (var y = 0; y < height; y++)
        {
            ReadRow(stream, rowSpan);

            // Netpbm stores 16-bit samples most-significant byte first.
            for (var x = 0; x < width; x++)
            {
                var i = x * 3;
                sampleSpan[x] = new Rgb48(
                    ReadWideSample(rowSpan, i, maxValue),
                    ReadWideSample(rowSpan, i + 1, maxValue),
                    ReadWideSample(rowSpan, i + 2, maxValue));
            }

            var pixelSpan = pixels.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.FromRgb48(
                configuration,
                sampleSpan,
                pixelSpan);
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

        // Each row is packed 8 pixels per byte, leftmost pixel in the most-significant bit, padded to a whole byte.
        using var packed = allocator.Allocate<byte>((width + 7) / 8);
        var packedSpan = packed.GetSpan();

        for (var y = 0; y < height; y++)
        {
            ReadRow(stream, packedSpan);

            for (var x = 0; x < width; x++)
            {
                var bitValue = (packedSpan[x >> 3] & (0x80 >> (x & 7))) != 0;
                rowSpan[x] = bitValue ? Black : White;
            }

            var pixelSpan = pixels.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.FromL8(
                configuration,
                rowSpan,
                pixelSpan);
        }
    }
}
