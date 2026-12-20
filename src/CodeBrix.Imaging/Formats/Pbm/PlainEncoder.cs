// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers;
using System.Buffers.Text;
using System.IO;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Pbm; //Was previously: namespace SixLabors.ImageSharp.Formats.Pbm;

/// <summary>
/// Pixel encoding methods for the PBM plain encoding.
/// </summary>
internal class PlainEncoder
{
    private const byte NewLine = 0x0a;
    private const byte Space = 0x20;
    private const byte Zero = 0x30;
    private const byte One = 0x31;

    private const int MaxCharsPerPixelBlackAndWhite = 2;
    private const int MaxCharsPerPixelGrayscale = 4;
    private const int MaxCharsPerPixelGrayscaleWide = 6;
    private const int MaxCharsPerPixelRgb = 4 * 3;
    private const int MaxCharsPerPixelRgbWide = 6 * 3;

    // The Netpbm specification: no line of a plain file should be longer than 70 characters.
    private const int MaxLineLength = 70;

    private static readonly StandardFormat DecimalFormat = StandardFormat.Parse("D");

    /// <summary>
    /// Decode pixels into the PBM plain encoding.
    /// </summary>
    /// <typeparam name="TPixel">The type of input pixel.</typeparam>
    /// <param name="configuration">The configuration.</param>
    /// <param name="stream">The bytestream to write to.</param>
    /// <param name="image">The input image.</param>
    /// <param name="colorType">The ColorType to use.</param>
    /// <param name="componentType">Data type of the pixles components.</param>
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

        // Write EOF indicator, as some encoders expect it.
        stream.WriteByte(Space);
    }

    private static void WriteGrayscale<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<L8>(width);
        var rowSpan = row.GetSpan();
        using var plainMemory = allocator.Allocate<byte>(width * MaxCharsPerPixelGrayscale);
        var plainSpan = plainMemory.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.ToL8(
                configuration,
                pixelSpan,
                rowSpan);

            var written = 0;
            var lineStart = 0;
            for (var x = 0; x < width; x++)
            {
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].PackedValue);
            }

            plainSpan[written++] = NewLine;
            stream.Write(plainSpan, 0, written);
        }
    }

    private static void WriteWideGrayscale<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<L16>(width);
        var rowSpan = row.GetSpan();
        using var plainMemory = allocator.Allocate<byte>(width * MaxCharsPerPixelGrayscaleWide);
        var plainSpan = plainMemory.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.ToL16(
                configuration,
                pixelSpan,
                rowSpan);

            var written = 0;
            var lineStart = 0;
            for (var x = 0; x < width; x++)
            {
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].PackedValue);
            }

            plainSpan[written++] = NewLine;
            stream.Write(plainSpan, 0, written);
        }
    }

    private static void WriteRgb<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<Rgb24>(width);
        var rowSpan = row.GetSpan();
        using var plainMemory = allocator.Allocate<byte>(width * MaxCharsPerPixelRgb);
        var plainSpan = plainMemory.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.ToRgb24(
                configuration,
                pixelSpan,
                rowSpan);

            var written = 0;
            var lineStart = 0;
            for (var x = 0; x < width; x++)
            {
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].R);
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].G);
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].B);
            }

            plainSpan[written++] = NewLine;
            stream.Write(plainSpan, 0, written);
        }
    }

    private static void WriteWideRgb<TPixel>(Configuration configuration, Stream stream, ImageFrame<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.PixelBuffer;
        var allocator = configuration.MemoryAllocator;
        using var row = allocator.Allocate<Rgb48>(width);
        var rowSpan = row.GetSpan();
        using var plainMemory = allocator.Allocate<byte>(width * MaxCharsPerPixelRgbWide);
        var plainSpan = plainMemory.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.ToRgb48(
                configuration,
                pixelSpan,
                rowSpan);

            var written = 0;
            var lineStart = 0;
            for (var x = 0; x < width; x++)
            {
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].R);
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].G);
                AppendSample(plainSpan, ref written, ref lineStart, rowSpan[x].B);
            }

            plainSpan[written++] = NewLine;
            stream.Write(plainSpan, 0, written);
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
        using var plainMemory = allocator.Allocate<byte>(width * MaxCharsPerPixelBlackAndWhite);
        var plainSpan = plainMemory.GetSpan();

        for (var y = 0; y < height; y++)
        {
            var pixelSpan = pixelBuffer.DangerousGetRowSpan(y);
            PixelOperations<TPixel>.Instance.ToL8(
                configuration,
                pixelSpan,
                rowSpan);

            var written = 0;
            var lineStart = 0;
            for (var x = 0; x < width; x++)
            {
                AppendBit(plainSpan, ref written, ref lineStart, rowSpan[x].PackedValue < 128 ? One : Zero);
            }

            plainSpan[written++] = NewLine;
            stream.Write(plainSpan, 0, written);
        }
    }

    /// <summary>
    /// Appends one decimal sample to the row text, preceded by a space, or by a line feed when the sample would
    /// make the current line longer than <see cref="MaxLineLength"/> characters.
    /// </summary>
    private static void AppendSample(Span<byte> text, ref int written, ref int lineStart, int value)
    {
        Span<byte> digits = stackalloc byte[5];
        Utf8Formatter.TryFormat(value, digits, out var length, DecimalFormat);
        AppendToken(text, ref written, ref lineStart, digits.Slice(0, length));
    }

    /// <summary>
    /// Appends one plain PBM bit ('0' or '1') to the row text, wrapping lines like <see cref="AppendSample"/>.
    /// </summary>
    private static void AppendBit(Span<byte> text, ref int written, ref int lineStart, byte bit)
    {
        Span<byte> token = stackalloc byte[1];
        token[0] = bit;
        AppendToken(text, ref written, ref lineStart, token);
    }

    private static void AppendToken(Span<byte> text, ref int written, ref int lineStart, ReadOnlySpan<byte> token)
    {
        if (written > lineStart)
        {
            if (written - lineStart + 1 + token.Length > MaxLineLength)
            {
                text[written++] = NewLine;
                lineStart = written;
            }
            else
            {
                text[written++] = Space;
            }
        }

        token.CopyTo(text.Slice(written));
        written += token.Length;
    }
}
