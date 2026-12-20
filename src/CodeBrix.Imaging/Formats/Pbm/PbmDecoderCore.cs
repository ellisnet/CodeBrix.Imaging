// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Threading;
using CodeBrix.Imaging.IO;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Pbm; //Was previously: namespace SixLabors.ImageSharp.Formats.Pbm;

/// <summary>
/// Performs the PBM decoding operation.
/// </summary>
internal sealed class PbmDecoderCore : IImageDecoderInternals
{
    private int maxPixelValue;

    /// <summary>
    /// Initializes a new instance of the <see cref="PbmDecoderCore" /> class.
    /// </summary>
    /// <param name="configuration">The configuration.</param>
    public PbmDecoderCore(Configuration configuration) => this.Configuration = configuration ?? Configuration.Default;

    /// <inheritdoc />
    public Configuration Configuration { get; }

    /// <summary>
    /// Gets the colortype to use
    /// </summary>
    public PbmColorType ColorType { get; private set; }

    /// <summary>
    /// Gets the size of the pixel array
    /// </summary>
    public Size PixelSize { get; private set; }

    /// <summary>
    /// Gets the component data type
    /// </summary>
    public PbmComponentType ComponentType { get; private set; }

    /// <summary>
    /// Gets the Encoding of pixels
    /// </summary>
    public PbmEncoding Encoding { get; private set; }

    /// <summary>
    /// Gets the <see cref="ImageMetadata"/> decoded by this decoder instance.
    /// </summary>
    public ImageMetadata Metadata { get; private set; }

    /// <inheritdoc/>
    Size IImageDecoderInternals.Dimensions => this.PixelSize;

    /// <inheritdoc/>
    public Image<TPixel> Decode<TPixel>(BufferedReadStream stream, CancellationToken cancellationToken)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        this.ProcessHeader(stream);

        var image = new Image<TPixel>(this.Configuration, this.PixelSize.Width, this.PixelSize.Height, this.Metadata);

        try
        {
            var pixels = image.GetRootFramePixelBuffer();
            this.ProcessPixels(stream, pixels);
        }
        catch
        {
            image.Dispose();
            throw;
        }

        return image;
    }

    /// <inheritdoc/>
    public IImageInfo Identify(BufferedReadStream stream, CancellationToken cancellationToken)
    {
        this.ProcessHeader(stream);

        // BlackAndWhite pixels are reported as one byte per pixel; RGB counts all three components.
        var bitsPerComponent = this.ComponentType == PbmComponentType.Short ? 16 : 8;
        var bitsPerPixel = this.ColorType == PbmColorType.Rgb ? bitsPerComponent * 3 : bitsPerComponent;
        return new ImageInfo(
            new PixelTypeInfo(bitsPerPixel), 
            this.PixelSize.Width, 
            this.PixelSize.Height, 
            this.Metadata,
            PbmFormat.Instance);
    }

    /// <summary>
    /// Processes the ppm header.
    /// </summary>
    /// <param name="stream">The input stream.</param>
    /// <exception cref="InvalidImageContentException">An EOF marker has been read before the image has been decoded.</exception>
    private void ProcessHeader(BufferedReadStream stream)
    {
        Span<byte> buffer = stackalloc byte[2];

        var bytesRead = stream.Read(buffer);
        if (bytesRead != 2 || buffer[0] != 'P')
        {
            throw new InvalidImageContentException("Empty or not an PPM image.");
        }

        switch ((char)buffer[1])
        {
            case '1':
                // Plain PBM format: 1 component per pixel, boolean value ('0' or '1').
                this.ColorType = PbmColorType.BlackAndWhite;
                this.Encoding = PbmEncoding.Plain;
                break;
            case '2':
                // Plain PGM format: 1 component per pixel, in decimal text.
                this.ColorType = PbmColorType.Grayscale;
                this.Encoding = PbmEncoding.Plain;
                break;
            case '3':
                // Plain PPM format: 3 components per pixel, in decimal text.
                this.ColorType = PbmColorType.Rgb;
                this.Encoding = PbmEncoding.Plain;
                break;
            case '4':
                // Binary PBM format: 1 component per pixel, 8 pixels per byte.
                this.ColorType = PbmColorType.BlackAndWhite;
                this.Encoding = PbmEncoding.Binary;
                break;
            case '5':
                // Binary PGM format: 1 components per pixel, in binary integers.
                this.ColorType = PbmColorType.Grayscale;
                this.Encoding = PbmEncoding.Binary;
                break;
            case '6':
                // Binary PPM format: 3 components per pixel, in binary integers.
                this.ColorType = PbmColorType.Rgb;
                this.Encoding = PbmEncoding.Binary;
                break;
            case '7':
            // PAM image: sequence of images.
            // Not implemented yet
            default:
                throw new InvalidImageContentException("Unknown of not implemented image type encountered.");
        }

        var isBinary = this.Encoding == PbmEncoding.Binary;
        var isBlackAndWhite = this.ColorType == PbmColorType.BlackAndWhite;
        var width = ReadHeaderInteger(stream, true);
        var height = ReadHeaderInteger(stream, !(isBinary && isBlackAndWhite));
        if (width < 1 || height < 1)
        {
            throw new InvalidImageContentException("PBM image width and height must be at least 1.");
        }

        if (this.ColorType != PbmColorType.BlackAndWhite)
        {
            this.maxPixelValue = ReadHeaderInteger(stream, !isBinary);
            if (this.maxPixelValue is < 1 or > PbmConstants.MaxLength)
            {
                throw new InvalidImageContentException("PBM maximum sample value must be between 1 and 65535.");
            }

            this.ComponentType = this.maxPixelValue > 255 ? PbmComponentType.Short : PbmComponentType.Byte;
        }
        else
        {
            this.maxPixelValue = 1;
            this.ComponentType = PbmComponentType.Bit;
        }

        if (isBinary)
        {
            // Exactly one byte (whitespace, per the specification) separates the last header value from the raster;
            // everything after it is sample data, even bytes that look like whitespace or a comment. As in the
            // reference Netpbm library, a comment directly after the last value is skipped and the line end that
            // closes it is the separator. A non-whitespace separator is accepted, as in earlier versions.
            var delimiter = stream.ReadByte();
            if (delimiter == 0x23)
            {
                do
                {
                    delimiter = stream.ReadByte();
                }
                while (delimiter is >= 0 and not 0x0a and not 0x0d);
            }

            if (delimiter < 0)
            {
                ThrowPrematureEof();
            }
        }

        this.PixelSize = new Size(width, height);
        this.Metadata = new ImageMetadata(PbmFormat.Instance);
        var meta = this.Metadata.GetPbmMetadata();
        meta.Encoding = this.Encoding;
        meta.ColorType = this.ColorType;
        meta.ComponentType = this.ComponentType;

        static void ThrowPrematureEof() => throw new InvalidImageContentException("Reached EOF while reading the header.");
    }

    /// <summary>
    /// Reads one unsigned decimal header value, skipping the whitespace and comments before it.
    /// The byte that ends the value is left unread, unless <paramref name="skipStrayTerminator"/> is set and that byte
    /// is not whitespace or a comment start, in which case it is consumed (lenient behaviour of earlier versions).
    /// </summary>
    /// <param name="stream">The input stream.</param>
    /// <param name="skipStrayTerminator">Whether to consume a stray non-whitespace byte that ends the value.</param>
    /// <returns>The value.</returns>
    /// <exception cref="InvalidImageContentException">The header is truncated or does not contain a decimal value here.</exception>
    private static int ReadHeaderInteger(BufferedReadStream stream, bool skipStrayTerminator)
    {
        if (!stream.SkipWhitespaceAndComments())
        {
            throw new InvalidImageContentException("Reached EOF while reading the header.");
        }

        if (!stream.ReadDecimal(out var value))
        {
            throw new InvalidImageContentException("Expected a decimal number in the PBM header.");
        }

        if (value == int.MaxValue)
        {
            throw new InvalidImageContentException("PBM header value is out of range.");
        }

        if (skipStrayTerminator)
        {
            stream.SkipStrayTerminator();
        }

        return value;
    }

    /// <summary>
    /// Scales a sample from the range 0..<paramref name="maxValue"/> to 0..<paramref name="targetMax"/>, rounding to nearest
    /// as (value * targetMax + maxValue / 2) / maxValue with 64-bit arithmetic. Values above <paramref name="maxValue"/>
    /// are clamped to <paramref name="targetMax"/>. When <paramref name="maxValue"/> equals <paramref name="targetMax"/> the
    /// mapping is the identity.
    /// </summary>
    /// <param name="value">The sample read from the file (non-negative).</param>
    /// <param name="maxValue">The maxval from the header (1 to 65535).</param>
    /// <param name="targetMax">The maximum of the destination sample type (255 or 65535).</param>
    /// <returns>The scaled sample.</returns>
    internal static int ScaleSample(int value, int maxValue, int targetMax)
    {
        if (value >= maxValue)
        {
            return targetMax;
        }

        return (int)((((ulong)(uint)value * (uint)targetMax) + ((uint)maxValue >> 1)) / (uint)maxValue);
    }

    private void ProcessPixels<TPixel>(BufferedReadStream stream, Buffer2D<TPixel> pixels)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        if (this.Encoding == PbmEncoding.Binary)
        {
            BinaryDecoder.Process(this.Configuration, pixels, stream, this.ColorType, this.ComponentType, this.maxPixelValue);
        }
        else
        {
            PlainDecoder.Process(this.Configuration, pixels, stream, this.ColorType, this.ComponentType, this.maxPixelValue);
        }
    }
}