// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Pbm; //Was previously: namespace SixLabors.ImageSharp.Formats.Pbm;

/// <summary>
/// Pixel encoding methods for the PBM binary encoding.
/// </summary>
internal class BinaryEncoder
{
    /// <summary>
    /// Decode pixels into the PBM binary encoding.
    /// </summary>
    /// <typeparam name="TPixel">The type of input pixel.</typeparam>
    /// <param name="configuration">The configuration.</param>
    /// <param name="stream">The bytestream to write to.</param>
    /// <param name="image">The input image.</param>
    /// <param name="colorType">The ColorType to use.</param>
    /// <param name="componentType">Data type of the pixles components.</param>
    /// <exception cref="InvalidImageContentException">
    /// Thrown if an invalid combination of setting is requested.
    /// </exception>
    public static void WritePixels<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image, PbmColorType colorType, PbmComponentType componentType)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        if (colorType == PbmColorType.Grayscale)
        {
            if (componentType == PbmComponentType.Byte)
            {
                WriteGrayscale(configuration, stream, image);
            }
            else
            {
                WriteWideGrayscale(configuration, stream, image);
            }
        }
        else if (colorType == PbmColorType.Rgb)
        {
            if (componentType == PbmComponentType.Byte)
            {
                WriteRgb(configuration, stream, image);
            }
            else
            {
                WriteWideRgb(configuration, stream, image);
            }
        }
        else
        {
            WriteBlackAndWhite(configuration, stream, image);
        }
    }

    private static void WriteGrayscale<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width);
        var rowSpan = row.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);

            PixelOperations<TPixel>.Instance.ToL8Bytes(
                configuration,
                pixelSpan,
                rowSpan,
                width);

            stream.Write(rowSpan);
        }
    }

    private static void WriteWideGrayscale<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int bytesPerPixel = 2;
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width * bytesPerPixel);
        var rowSpan = row.GetSpan();
        using var samples = allocator.Allocate<L16>(width);
        var sampleSpan = samples.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);

            PixelOperations<TPixel>.Instance.ToL16(
                configuration,
                pixelSpan,
                sampleSpan);

            // Netpbm stores 16-bit samples most-significant byte first.
            for (var x = 0; x < width; x++)
            {
                BinaryPrimitives.WriteUInt16BigEndian(rowSpan.Slice(x * 2, 2), sampleSpan[x].PackedValue);
            }

            stream.Write(rowSpan);
        }
    }

    private static void WriteRgb<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int bytesPerPixel = 3;
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width * bytesPerPixel);
        var rowSpan = row.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);

            PixelOperations<TPixel>.Instance.ToRgb24Bytes(
                configuration,
                pixelSpan,
                rowSpan,
                width);

            stream.Write(rowSpan);
        }
    }

    private static void WriteWideRgb<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        const int bytesPerPixel = 6;
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<byte>(width * bytesPerPixel);
        var rowSpan = row.GetSpan();
        using var samples = allocator.Allocate<Rgb48>(width);
        var sampleSpan = samples.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);

            PixelOperations<TPixel>.Instance.ToRgb48(
                configuration,
                pixelSpan,
                sampleSpan);

            // Netpbm stores 16-bit samples most-significant byte first.
            for (var x = 0; x < width; x++)
            {
                var offset = x * bytesPerPixel;
                BinaryPrimitives.WriteUInt16BigEndian(rowSpan.Slice(offset, 2), sampleSpan[x].R);
                BinaryPrimitives.WriteUInt16BigEndian(rowSpan.Slice(offset + 2, 2), sampleSpan[x].G);
                BinaryPrimitives.WriteUInt16BigEndian(rowSpan.Slice(offset + 4, 2), sampleSpan[x].B);
            }

            stream.Write(rowSpan);
        }
    }

    private static void WriteBlackAndWhite<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<L8>(width);
        var rowSpan = row.GetSpan();

        // Each row is packed 8 pixels per byte, leftmost pixel in the most-significant bit, 1 = black,
        // and padded with zero bits to a whole byte.
        using var packed = allocator.Allocate<byte>((width + 7) / 8);
        var packedSpan = packed.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);

            PixelOperations<TPixel>.Instance.ToL8(
                configuration,
                pixelSpan,
                rowSpan);

            packedSpan.Clear();
            for (var x = 0; x < width; x++)
            {
                if (rowSpan[x].PackedValue < 128)
                {
                    packedSpan[x >> 3] |= (byte)(0x80 >> (x & 7));
                }
            }

            stream.Write(packedSpan);
        }
    }
}