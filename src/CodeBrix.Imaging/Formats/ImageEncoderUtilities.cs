// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Imaging.Advanced;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats; //Was previously: namespace SixLabors.ImageSharp.Formats;

internal static class ImageEncoderUtilities
{
    public static async Task EncodeAsync<TPixel>(
        this IImageEncoderInternals encoder,
        Image<TPixel> image,
        Stream stream,
        CancellationToken cancellationToken)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        // Every built-in encoder enters here, so these checks guarantee that a disposed image or an
        // already canceled token writes nothing to the destination, whatever the codec does later.
        image.EnsureNotDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        var configuration = image.GetConfiguration();
        if (stream.CanSeek)
        {
            await DoEncodeAsync(stream).ConfigureAwait(false);
        }
        else
        {
            using var ms = new MemoryStream();
            await DoEncodeAsync(ms).ConfigureAwait(false);

            // Canceled while encoding into the staging buffer: still nothing written to the destination.
            cancellationToken.ThrowIfCancellationRequested();
            ms.Position = 0;
            await ms.CopyToAsync(stream, configuration.StreamProcessingBufferSize, cancellationToken)
                .ConfigureAwait(false);
        }

        Task DoEncodeAsync(Stream innerStream)
        {
            try
            {
                encoder.Encode(image, innerStream, cancellationToken);
                return Task.CompletedTask;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Task.FromCanceled requires a canceled token; any other OperationCanceledException
                // flows through the general case below unchanged.
                return Task.FromCanceled(cancellationToken);
            }
            catch (Exception ex)
            {
                return Task.FromException(ex);
            }
        }
    }

    public static void Encode<TPixel>(
        this IImageEncoderInternals encoder,
        Image<TPixel> image,
        Stream stream)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        // A disposed image must fail before the codec writes its header.
        image.EnsureNotDisposed();
        encoder.Encode(image, stream, default);
    }
}