// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Threading;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging; //Was previously: namespace SixLabors.ImageSharp;

/// <content>
/// Adds static methods allowing the decoding of new images.
/// </content>
public abstract partial class Image
{
    /// <summary>
    /// Creates an <see cref="Image{TPixel}"/> instance backed by an uninitialized memory buffer.
    /// This is an optimized creation method intended to be used by decoders.
    /// The image might be filled with memory garbage.
    /// </summary>
    /// <typeparam name="TPixel">The pixel type</typeparam>
    /// <param name="configuration">The <see cref="Configuration"/></param>
    /// <param name="width">The width of the image</param>
    /// <param name="height">The height of the image</param>
    /// <param name="metadata">The <see cref="ImageMetadata"/></param>
    /// <returns>The result <see cref="Image{TPixel}"/></returns>
    internal static Image<TPixel> CreateUninitialized<TPixel>(
        Configuration configuration,
        int width,
        int height,
        ImageMetadata metadata)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var uninitializedMemoryBuffer = configuration.MemoryAllocator.Allocate2D<TPixel>(
            width,
            height,
            configuration.PreferContiguousImageBuffers);
        return new Image<TPixel>(configuration, uninitializedMemoryBuffer.FastMemoryGroup, width, height, metadata);
    }

    /// <summary>
    /// By reading the header on the provided stream this calculates the images format.
    /// The stream is read from its current position, and that position is restored afterwards.
    /// </summary>
    /// <param name="stream">The seekable image stream to read the header from.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>The mime type or null if none found.</returns>
    private static IImageFormat InternalDetectFormat(Stream stream, Configuration config)
    {
        // Only the bytes from the current position onwards belong to the image: a stream positioned
        // after a prefix must not be judged on its total length.
        var startPosition = stream.Position;
        var remaining = stream.Length - startPosition;
        var headerSize = (int)Math.Min(config.MaxHeaderSize, remaining);
        if (headerSize <= 0)
        {
            return null;
        }

        // Header sizes are so small, that headersBuffer will be always stackalloc-ed in practice,
        // and heap allocation will never happen, there is no need for the usual try-finally ArrayPool dance.
        // The array case is only a safety mechanism following stackalloc best practices.
        var headersBuffer = headerSize > 512 ? new byte[headerSize] : stackalloc byte[headerSize];

        // Read doesn't always guarantee the full returned length so keep reading until we
        // get either our count or hit the end of the stream.
        var n = 0;
        try
        {
            int i;
            do
            {
                i = stream.Read(headersBuffer, n, headerSize - n);
                n += i;
            }
            while (n < headerSize && i > 0);
        }
        finally
        {
            stream.Position = startPosition;
        }

        return DetectFormatFromHeader(headersBuffer[..n], config);
    }

    /// <summary>
    /// Runs the configured format detectors against header bytes that were actually read.
    /// A detector is consulted only when the bytes cover its whole header; when several detectors
    /// match, the last match in enumeration order wins.
    /// </summary>
    /// <param name="header">The header bytes read from the image source; may be shorter than the maximum header size.</param>
    /// <param name="config">The configuration.</param>
    /// <returns>The detected format, or null if none matched.</returns>
    private static IImageFormat DetectFormatFromHeader(ReadOnlySpan<byte> header, Configuration config)
    {
        if (header.IsEmpty)
        {
            return null;
        }

        // Does the given stream contain enough data to fit in the header for the format
        // and does that data match the format specification?
        // Individual formats should still check since they are public.
        IImageFormat format = null;
        foreach (var formatDetector in config.ImageFormatsManager.FormatDetectors)
        {
            if (formatDetector.HeaderSize <= header.Length)
            {
                var attemptFormat = formatDetector.DetectFormat(header);
                if (attemptFormat != null)
                {
                    format = attemptFormat;
                }
            }
        }

        return format;
    }

    /// <summary>
    /// By reading the header on the provided stream this calculates the images format.
    /// </summary>
    /// <param name="stream">The image stream to read the header from.</param>
    /// <param name="config">The configuration.</param>
    /// <param name="format">The IImageFormat.</param>
    /// <returns>The image format or null if none found.</returns>
    private static IImageDecoder DiscoverDecoder(Stream stream, Configuration config, out IImageFormat format)
    {
        format = InternalDetectFormat(stream, config);

        return format != null
            ? config.ImageFormatsManager.FindDecoder(format)
            : null;
    }

    /// <summary>
    /// Decodes the image stream to the current image.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="config">the configuration.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <returns>
    /// A new <see cref="Image{TPixel}"/>.
    /// </returns>
    private static (Image<TPixel> Image, IImageFormat Format) Decode<TPixel>(Stream stream, Configuration config, CancellationToken cancellationToken = default)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var decoder = DiscoverDecoder(stream, config, out var format);
        if (decoder is null)
        {
            return (null, null);
        }

        var img = decoder.Decode<TPixel>(config, stream, cancellationToken);
        return (img, format);
    }

    private static (Image Image, IImageFormat Format) Decode(Stream stream, Configuration config, CancellationToken cancellationToken = default)
    {
        var decoder = DiscoverDecoder(stream, config, out var format);
        if (decoder is null)
        {
            return (null, null);
        }

        var img = decoder.Decode(config, stream, cancellationToken);
        return (img, format);
    }

    /// <summary>
    /// Reads the raw image information from the specified stream.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <param name="config">the configuration.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// The <see cref="IImageInfo"/> or null if a suitable info detector is not found.
    /// </returns>
    private static (IImageInfo ImageInfo, IImageFormat Format) InternalIdentity(Stream stream, Configuration config, CancellationToken cancellationToken = default)
    {
        var decoder = DiscoverDecoder(stream, config, out var format);

        if (decoder is not IImageInfoDetector detector)
        {
            return (null, null);
        }

        var info = detector?.Identify(config, stream, cancellationToken);
        return (info, format);
    }
}