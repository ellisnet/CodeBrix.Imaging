// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Runtime.InteropServices;
using System.Threading;
using CodeBrix.Imaging.Formats.Jpeg;
using CodeBrix.Imaging.Formats.Jpeg.Components.Decoder;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.IO;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Tiff.Compression.Decompressors; //Was previously: namespace SixLabors.ImageSharp.Formats.Tiff.Compression.Decompressors;

/// <summary>
/// Class to handle cases where TIFF image data is compressed as a jpeg stream.
/// </summary>
internal sealed class JpegTiffCompression : TiffBaseDecompressor
{
    private readonly Configuration configuration;

    private readonly byte[] jpegTables;

    private readonly TiffPhotometricInterpretation photometricInterpretation;

    /// <summary>
    /// Initializes a new instance of the <see cref="JpegTiffCompression"/> class.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    /// <param name="memoryAllocator">The memoryAllocator to use for buffer allocations.</param>
    /// <param name="width">The image width.</param>
    /// <param name="bitsPerPixel">The bits per pixel.</param>
    /// <param name="jpegTables">The JPEG tables containing the quantization and/or Huffman tables.</param>
    /// <param name="photometricInterpretation">The photometric interpretation.</param>
    public JpegTiffCompression(
        Configuration configuration,
        MemoryAllocator memoryAllocator,
        int width,
        int bitsPerPixel,
        byte[] jpegTables,
        TiffPhotometricInterpretation photometricInterpretation)
        : base(memoryAllocator, width, bitsPerPixel)
    {
        this.configuration = configuration;
        this.jpegTables = jpegTables;
        this.photometricInterpretation = photometricInterpretation;
    }

    /// <inheritdoc/>
    protected override void Decompress(BufferedReadStream stream, int byteCount, int stripHeight, Span<byte> buffer)
        => this.Decompress(stream, byteCount, stripHeight, buffer, CancellationToken.None);

    /// <inheritdoc/>
    protected override void Decompress(BufferedReadStream stream, int byteCount, int stripHeight, Span<byte> buffer, CancellationToken cancellationToken)
    {
        // The nested JPEG decode uses the TIFF decode's configuration (and so its memory allocator) and cancellation
        // token, and reads the strip from the current stream position (the strip offset).
        if (this.jpegTables != null)
        {
            using var jpegDecoder = new JpegDecoderCore(this.configuration, new JpegDecoder());

            switch (this.photometricInterpretation)
            {
                case TiffPhotometricInterpretation.BlackIsZero:
                case TiffPhotometricInterpretation.WhiteIsZero:
                {
                    using SpectralConverter<L8> spectralConverterGray = new GrayJpegSpectralConverter<L8>(this.configuration);
                    var scanDecoderGray = new HuffmanScanDecoder(stream, spectralConverterGray, cancellationToken);
                    jpegDecoder.LoadTables(this.jpegTables, scanDecoderGray);
                    jpegDecoder.ParseStream(stream, scanDecoderGray, cancellationToken);

                    using var decompressedBuffer = spectralConverterGray.GetPixelBuffer(cancellationToken);
                    CopyImageBytesToBuffer(buffer, decompressedBuffer);
                    break;
                }

                // If the PhotometricInterpretation is YCbCr we explicitly assume the JPEG data is in RGB color space.
                // There seems no other way to determine that the JPEG data is RGB colorspace (no APP14 marker, componentId's are not RGB).
                case TiffPhotometricInterpretation.YCbCr:
                case TiffPhotometricInterpretation.Rgb:
                {
                    using var spectralConverter = this.photometricInterpretation == TiffPhotometricInterpretation.YCbCr ?
                        new RgbJpegSpectralConverter<Rgb24>(this.configuration) : new SpectralConverter<Rgb24>(this.configuration);
                    var scanDecoder = new HuffmanScanDecoder(stream, spectralConverter, cancellationToken);
                    jpegDecoder.LoadTables(this.jpegTables, scanDecoder);
                    jpegDecoder.ParseStream(stream, scanDecoder, cancellationToken);

                    using var decompressedBuffer = spectralConverter.GetPixelBuffer(cancellationToken);
                    CopyImageBytesToBuffer(buffer, decompressedBuffer);
                    break;
                }

                default:
                    TiffThrowHelper.ThrowNotSupported($"Jpeg compressed tiff with photometric interpretation {this.photometricInterpretation} is not supported");
                    break;
            }
        }
        else
        {
            // Decode with the JPEG decoder directly rather than Image.Load: Image.Load would use the default
            // configuration (or, given this configuration, could seek to the start of the stream for
            // ReadOrigin.Begin) and would not observe the cancellation token.
            using var image = new JpegDecoder().Decode<Rgb24>(this.configuration, stream, cancellationToken);
            CopyImageBytesToBuffer(buffer, image.Frames.RootFrame.PixelBuffer);
        }
    }

    private static void CopyImageBytesToBuffer(Span<byte> buffer, Buffer2D<Rgb24> pixelBuffer)
    {
        var offset = 0;
        for (var y = 0; y < pixelBuffer.Height; y++)
        {
            var pixelRowSpan = pixelBuffer.DangerousGetRowSpan(y);
            var rgbBytes = MemoryMarshal.AsBytes(pixelRowSpan);
            rgbBytes.CopyTo(buffer.Slice(offset));
            offset += rgbBytes.Length;
        }
    }

    private static void CopyImageBytesToBuffer(Span<byte> buffer, Buffer2D<L8> pixelBuffer)
    {
        var offset = 0;
        for (var y = 0; y < pixelBuffer.Height; y++)
        {
            var pixelRowSpan = pixelBuffer.DangerousGetRowSpan(y);
            var rgbBytes = MemoryMarshal.AsBytes(pixelRowSpan);
            rgbBytes.CopyTo(buffer.Slice(offset));
            offset += rgbBytes.Length;
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
    }
}