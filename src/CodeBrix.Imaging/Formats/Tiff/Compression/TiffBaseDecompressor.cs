// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Threading;
using CodeBrix.Imaging.Formats.Tiff.Constants;
using CodeBrix.Imaging.IO;
using CodeBrix.Imaging.Memory;

namespace CodeBrix.Imaging.Formats.Tiff.Compression; //Was previously: namespace SixLabors.ImageSharp.Formats.Tiff.Compression;

/// <summary>
/// The base tiff decompressor class.
/// </summary>
internal abstract class TiffBaseDecompressor : TiffBaseCompression
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TiffBaseDecompressor"/> class.
    /// </summary>
    /// <param name="memoryAllocator">The memory allocator.</param>
    /// <param name="width">The width of the image.</param>
    /// <param name="bitsPerPixel">The bits per pixel.</param>
    /// <param name="predictor">The predictor.</param>
    protected TiffBaseDecompressor(MemoryAllocator memoryAllocator, int width, int bitsPerPixel, TiffPredictor predictor = TiffPredictor.None)
        : base(memoryAllocator, width, bitsPerPixel, predictor)
    {
    }

    /// <summary>
    /// Decompresses image data into the supplied buffer.
    /// </summary>
    /// <param name="stream">The <see cref="Stream" /> to read image data from.</param>
    /// <param name="stripOffset">The strip offset of stream.</param>
    /// <param name="stripByteCount">The number of bytes to read from the input stream.</param>
    /// <param name="stripHeight">The height of the strip.</param>
    /// <param name="buffer">The output buffer for uncompressed data.</param>
    public void Decompress(BufferedReadStream stream, ulong stripOffset, ulong stripByteCount, int stripHeight, Span<byte> buffer)
        => this.Decompress(stream, stripOffset, stripByteCount, stripHeight, buffer, CancellationToken.None);

    /// <summary>
    /// Decompresses image data into the supplied buffer.
    /// </summary>
    /// <param name="stream">The <see cref="Stream" /> to read image data from.</param>
    /// <param name="stripOffset">The strip offset of stream.</param>
    /// <param name="stripByteCount">The number of bytes to read from the input stream.</param>
    /// <param name="stripHeight">The height of the strip.</param>
    /// <param name="buffer">The output buffer for uncompressed data.</param>
    /// <param name="cancellationToken">The token to monitor cancellation.</param>
    public void Decompress(BufferedReadStream stream, ulong stripOffset, ulong stripByteCount, int stripHeight, Span<byte> buffer, CancellationToken cancellationToken)
    {
        DebugGuard.MustBeLessThanOrEqualTo(stripOffset, (ulong)long.MaxValue, nameof(stripOffset));
        DebugGuard.MustBeLessThanOrEqualTo(stripByteCount, (ulong)long.MaxValue, nameof(stripByteCount));

        stream.Seek((long)stripOffset, SeekOrigin.Begin);
        this.Decompress(stream, (int)stripByteCount, stripHeight, buffer, cancellationToken);

        if ((long)stripOffset + (long)stripByteCount < stream.Position)
        {
            TiffThrowHelper.ThrowImageFormatException("Out of range when reading a strip.");
        }
    }

    /// <summary>
    /// Decompresses image data into the supplied buffer.
    /// </summary>
    /// <param name="stream">The <see cref="Stream" /> to read image data from.</param>
    /// <param name="byteCount">The number of bytes to read from the input stream.</param>
    /// <param name="stripHeight">The height of the strip.</param>
    /// <param name="buffer">The output buffer for uncompressed data.</param>
    protected abstract void Decompress(BufferedReadStream stream, int byteCount, int stripHeight, Span<byte> buffer);

    /// <summary>
    /// Decompresses image data into the supplied buffer, observing a cancellation token. Decompressors that run a
    /// nested decode (JPEG) override this so the nested decode can be canceled; the others decompress one strip
    /// without checking the token.
    /// </summary>
    /// <param name="stream">The <see cref="Stream" /> to read image data from.</param>
    /// <param name="byteCount">The number of bytes to read from the input stream.</param>
    /// <param name="stripHeight">The height of the strip.</param>
    /// <param name="buffer">The output buffer for uncompressed data.</param>
    /// <param name="cancellationToken">The token to monitor cancellation.</param>
    protected virtual void Decompress(BufferedReadStream stream, int byteCount, int stripHeight, Span<byte> buffer, CancellationToken cancellationToken)
        => this.Decompress(stream, byteCount, stripHeight, buffer);
}