// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using CodeBrix.Imaging.Formats.Jpeg;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Tiff.Compression.Compressors; //Was previously: namespace SixLabors.ImageSharp.Formats.Tiff.Compression.Compressors;

internal class TiffJpegCompressor : TiffBaseCompressor
{
    private readonly Configuration configuration;

    public TiffJpegCompressor(Configuration configuration, Stream output, MemoryAllocator memoryAllocator, int width, int bitsPerPixel, TiffPredictor predictor = TiffPredictor.None)
        : base(output, memoryAllocator, width, bitsPerPixel, predictor)
        => this.configuration = configuration ?? Configuration.Default;

    /// <inheritdoc/>
    public override TiffCompression Method => TiffCompression.Jpeg;

    /// <inheritdoc/>
    public override void Initialize(int rowsPerStrip)
    {
    }

    /// <inheritdoc/>
    public override void CompressStrip(Span<byte> rows, int height)
    {
        var pixelCount = rows.Length / 3;
        var width = pixelCount / height;

        using var memoryStream = new MemoryStream();
        // The temporary image is allocated through the encoding image's configuration and released after use.
        using var image = Image.LoadPixelData<Rgb24>(this.configuration, rows, width, height, TiffFormat.Instance);
        image.Save(memoryStream, new JpegEncoder()
        {
            ColorType = JpegColorType.Rgb
        });
        memoryStream.Position = 0;
        memoryStream.WriteTo(this.Output);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
    }
}