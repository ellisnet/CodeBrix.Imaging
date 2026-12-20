// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers;
using System.Buffers.Binary;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using CodeBrix.Imaging.Compression.Zlib;
using CodeBrix.Imaging.Formats.Png.Chunks;
using CodeBrix.Imaging.Formats.Png.Filters;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging.Formats.Png; //Was previously: namespace SixLabors.ImageSharp.Formats.Png;

/// <summary>
/// Performs the png encoding operation.
/// </summary>
internal sealed class PngEncoderCore : IImageEncoderInternals, IDisposable
{
    /// <summary>
    /// The maximum block size, defaults at 64k for uncompressed blocks.
    /// </summary>
    private const int MaxBlockSize = 65535;

    /// <summary>
    /// The profile name written in the iCCP chunk.
    /// </summary>
    private const string IccProfileName = "ICC Profile";

    /// <summary>
    /// Used the manage memory allocations.
    /// </summary>
    private readonly MemoryAllocator memoryAllocator;

    /// <summary>
    /// The configuration instance for the decoding operation.
    /// </summary>
    private readonly Configuration configuration;

    /// <summary>
    /// Reusable buffer for writing general data.
    /// </summary>
    private readonly byte[] buffer = new byte[8];

    /// <summary>
    /// Reusable buffer for writing chunk data.
    /// </summary>
    private readonly byte[] chunkDataBuffer = new byte[16];

    /// <summary>
    /// The encoder options
    /// </summary>
    private readonly PngEncoderOptions options;

    /// <summary>
    /// The bit depth.
    /// </summary>
    private byte bitDepth;

    /// <summary>
    /// Gets or sets a value indicating whether to use 16 bit encoding for supported color types.
    /// </summary>
    private bool use16Bit;

    /// <summary>
    /// The number of bytes per pixel.
    /// </summary>
    private int bytesPerPixel;

    /// <summary>
    /// The image width.
    /// </summary>
    private int width;

    /// <summary>
    /// The image height.
    /// </summary>
    private int height;

    /// <summary>
    /// The raw data of previous scanline.
    /// </summary>
    private IMemoryOwner<byte> previousScanline;

    /// <summary>
    /// The raw data of current scanline.
    /// </summary>
    private IMemoryOwner<byte> currentScanline;

    /// <summary>
    /// Initializes a new instance of the <see cref="PngEncoderCore" /> class.
    /// </summary>
    /// <param name="memoryAllocator">The <see cref="MemoryAllocator" /> to use for buffer allocations.</param>
    /// <param name="configuration">The configuration.</param>
    /// <param name="options">The options for influencing the encoder</param>
    public PngEncoderCore(MemoryAllocator memoryAllocator, Configuration configuration, PngEncoderOptions options)
    {
        this.memoryAllocator = memoryAllocator;
        this.configuration = configuration;
        this.options = options;
    }

    /// <summary>
    /// Encodes the image to the specified stream from the <see cref="Image{TPixel}"/>.
    /// </summary>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <param name="image">The <see cref="ImageFrame{TPixel}"/> to encode from.</param>
    /// <param name="stream">The <see cref="Stream"/> to encode the image data to.</param>
    /// <param name="cancellationToken">The token to request cancellation.</param>
    public void Encode<TPixel>(Image<TPixel> image, Stream stream, CancellationToken cancellationToken)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        Guard.NotNull(image, nameof(image));
        Guard.NotNull(stream, nameof(stream));

        this.width = image.Width;
        this.height = image.Height;

        var metadata = image.Metadata;

        var pngMetadata = metadata.GetFormatMetadata(PngFormat.Instance);
        PngEncoderOptionsHelpers.AdjustOptions<TPixel>(this.options, pngMetadata, out this.use16Bit, out this.bytesPerPixel);
        Image<TPixel> clonedImage = null;
        IndexedImageFrame<TPixel> quantized = null;
        var clearTransparency = this.options.TransparentColorMode == PngTransparentColorMode.Clear;

        // The clone and the quantized frame are owned from the moment they exist, so a failure anywhere
        // below (quantizing, or a stream that cannot be written) still releases their buffers.
        try
        {
            if (clearTransparency)
            {
                clonedImage = image.Clone();
                this.ClearTransparentPixels(clonedImage);
            }

            quantized = this.CreateQuantizedImage(image, clonedImage);

            stream.Write(PngConstants.HeaderBytes);

            this.WriteHeaderChunk(stream);
            this.WriteEmbeddedColorProfileChunk(stream, metadata.IccProfile ?? image.Frames.RootFrame.Metadata.IccProfile);
            this.WriteGammaChunk(stream);
            this.WritePaletteChunk(stream, quantized);
            this.WriteTransparencyChunk(stream, pngMetadata);
            this.WritePhysicalChunk(stream, metadata);
            this.WriteExifChunk(stream, metadata);
            this.WriteXmpChunk(stream, metadata);
            this.WriteTextChunks(stream, pngMetadata);
            this.WriteDataChunks(clearTransparency ? clonedImage : image, quantized, stream);
            this.WriteEndChunk(stream);

            stream.Flush();
        }
        finally
        {
            quantized?.Dispose();
            clonedImage?.Dispose();
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        this.previousScanline?.Dispose();
        this.currentScanline?.Dispose();
        this.previousScanline = null;
        this.currentScanline = null;
    }

    /// <summary>
    /// Convert transparent pixels, to transparent black pixels, which can yield to better compression in some cases.
    /// A pixel counts as fully transparent when its alpha is zero at the precision that will be written:
    /// 16 bits per sample for 16-bit output (so an alpha of 1 in 65535 survives), 8 bits otherwise.
    /// </summary>
    /// <typeparam name="TPixel">The type of the pixel.</typeparam>
    /// <param name="image">The cloned image where the transparent pixels will be changed.</param>
    private void ClearTransparentPixels<TPixel>(Image<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        if (this.use16Bit)
        {
            this.ClearTransparentPixels16Bit(image);
            return;
        }

        image.ProcessPixelRows(accessor =>
        {
            Rgba32 rgba32 = default;
            Rgba32 transparent = Color.Transparent;
            for (var y = 0; y < accessor.Height; y++)
            {
                var span = accessor.GetRowSpan(y);
                for (var x = 0; x < accessor.Width; x++)
                {
                    span[x].ToRgba32(ref rgba32);

                    if (rgba32.A == 0)
                    {
                        span[x].FromRgba32(transparent);
                    }
                }
            }
        });
    }

    /// <summary>
    /// Clears the pixels whose 16-bit alpha is zero, using the same bulk conversion the 16-bit scanlines are written from.
    /// </summary>
    /// <typeparam name="TPixel">The type of the pixel.</typeparam>
    /// <param name="image">The cloned image where the transparent pixels will be changed.</param>
    private void ClearTransparentPixels16Bit<TPixel>(Image<TPixel> image)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        using var rowBuffer = this.memoryAllocator.Allocate<Rgba64>(image.Width);
        image.ProcessPixelRows(accessor =>
        {
            var rgba64 = rowBuffer.GetSpan().Slice(0, accessor.Width);
            Rgba32 transparent = Color.Transparent;
            for (var y = 0; y < accessor.Height; y++)
            {
                var span = accessor.GetRowSpan(y);
                PixelOperations<TPixel>.Instance.ToRgba64(this.configuration, span, rgba64);
                for (var x = 0; x < rgba64.Length; x++)
                {
                    if (rgba64[x].A == 0)
                    {
                        span[x].FromRgba32(transparent);
                    }
                }
            }
        });
    }

    /// <summary>
    /// Writes 16-bit samples to a scanline in PNG (most significant byte first) order.
    /// </summary>
    /// <param name="samples">The samples, in native byte order.</param>
    /// <param name="scanline">The scanline bytes; at least twice as long as <paramref name="samples"/>.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WriteBigEndianSamples(ReadOnlySpan<ushort> samples, Span<byte> scanline)
    {
        var destination = MemoryMarshal.Cast<byte, ushort>(scanline.Slice(0, samples.Length * 2));
        if (BitConverter.IsLittleEndian)
        {
            BinaryPrimitives.ReverseEndianness(samples, destination);
        }
        else
        {
            samples.CopyTo(destination);
        }
    }

    /// <summary>
    /// Creates the quantized image and sets calculates and sets the bit depth.
    /// </summary>
    /// <typeparam name="TPixel">The type of the pixel.</typeparam>
    /// <param name="image">The image to quantize.</param>
    /// <param name="clonedImage">Cloned image with transparent pixels are changed to black.</param>
    /// <returns>The quantized image.</returns>
    private IndexedImageFrame<TPixel> CreateQuantizedImage<TPixel>(Image<TPixel> image, Image<TPixel> clonedImage)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        IndexedImageFrame<TPixel> quantized;
        if (this.options.TransparentColorMode == PngTransparentColorMode.Clear)
        {
            quantized = PngEncoderOptionsHelpers.CreateQuantizedFrame(this.options, clonedImage);
            this.bitDepth = PngEncoderOptionsHelpers.CalculateBitDepth(this.options, quantized);
        }
        else
        {
            quantized = PngEncoderOptionsHelpers.CreateQuantizedFrame(this.options, image);
            this.bitDepth = PngEncoderOptionsHelpers.CalculateBitDepth(this.options, quantized);
        }

        return quantized;
    }

    /// <summary>Collects a row of grayscale pixels.</summary>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <param name="rowSpan">The image row span.</param>
    private void CollectGrayscaleBytes<TPixel>(ReadOnlySpan<TPixel> rowSpan)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        ref var rowSpanRef = ref MemoryMarshal.GetReference(rowSpan);
        var rawScanlineSpan = this.currentScanline.GetSpan();
        ref var rawScanlineSpanRef = ref MemoryMarshal.GetReference(rawScanlineSpan);

        if (this.options.ColorType == PngColorType.Grayscale)
        {
            if (this.use16Bit)
            {
                // 16 bit grayscale
                if (typeof(TPixel) == typeof(L16))
                {
                    // The source row already holds the output samples; only the byte order differs.
                    WriteBigEndianSamples(MemoryMarshal.Cast<TPixel, ushort>(rowSpan), rawScanlineSpan);
                }
                else
                {
                    using var luminanceBuffer = this.memoryAllocator.Allocate<L16>(rowSpan.Length);
                    var luminanceSpan = luminanceBuffer.GetSpan().Slice(0, rowSpan.Length);
                    PixelOperations<TPixel>.Instance.ToL16(this.configuration, rowSpan, luminanceSpan);
                    WriteBigEndianSamples(MemoryMarshal.Cast<L16, ushort>(luminanceSpan), rawScanlineSpan);
                }
            }
            else
            {
                if (this.bitDepth == 8)
                {
                    // 8 bit grayscale
                    PixelOperations<TPixel>.Instance.ToL8Bytes(
                        this.configuration,
                        rowSpan,
                        rawScanlineSpan,
                        rowSpan.Length);
                }
                else
                {
                    // 1, 2, and 4 bit grayscale
                    using var temp = this.memoryAllocator.Allocate<byte>(rowSpan.Length, AllocationOptions.Clean);
                    var scaleFactor = 255 / (ColorNumerics.GetColorCountForBitDepth(this.bitDepth) - 1);
                    var tempSpan = temp.GetSpan();

                    // We need to first create an array of luminance bytes then scale them down to the correct bit depth.
                    PixelOperations<TPixel>.Instance.ToL8Bytes(
                        this.configuration,
                        rowSpan,
                        tempSpan,
                        rowSpan.Length);
                    PngEncoderHelpers.ScaleDownFrom8BitArray(tempSpan, rawScanlineSpan, this.bitDepth, scaleFactor);
                }
            }
        }
        else
        {
            if (this.use16Bit)
            {
                // 16 bit grayscale + alpha
                if (typeof(TPixel) == typeof(La32))
                {
                    // The source row already holds the output samples (L, A); only the byte order differs.
                    WriteBigEndianSamples(MemoryMarshal.Cast<TPixel, ushort>(rowSpan), rawScanlineSpan);
                }
                else
                {
                    using var laBuffer = this.memoryAllocator.Allocate<La32>(rowSpan.Length);
                    var laSpan = laBuffer.GetSpan().Slice(0, rowSpan.Length);
                    PixelOperations<TPixel>.Instance.ToLa32(this.configuration, rowSpan, laSpan);
                    WriteBigEndianSamples(MemoryMarshal.Cast<La32, ushort>(laSpan), rawScanlineSpan);
                }
            }
            else
            {
                // 8 bit grayscale + alpha
                PixelOperations<TPixel>.Instance.ToLa16Bytes(
                    this.configuration,
                    rowSpan,
                    rawScanlineSpan,
                    rowSpan.Length);
            }
        }
    }

    /// <summary>
    /// Collects a row of true color pixel data.
    /// </summary>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <param name="rowSpan">The row span.</param>
    private void CollectTPixelBytes<TPixel>(ReadOnlySpan<TPixel> rowSpan)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var rawScanlineSpan = this.currentScanline.GetSpan();

        switch (this.bytesPerPixel)
        {
            case 4:
            {
                // 8 bit Rgba
                PixelOperations<TPixel>.Instance.ToRgba32Bytes(
                    this.configuration,
                    rowSpan,
                    rawScanlineSpan,
                    rowSpan.Length);
                break;
            }

            case 3:
            {
                // 8 bit Rgb
                PixelOperations<TPixel>.Instance.ToRgb24Bytes(
                    this.configuration,
                    rowSpan,
                    rawScanlineSpan,
                    rowSpan.Length);
                break;
            }

            case 8:
            {
                // 16 bit Rgba
                if (typeof(TPixel) == typeof(Rgba64))
                {
                    // The source row already holds the output samples (R, G, B, A); only the byte order differs.
                    WriteBigEndianSamples(MemoryMarshal.Cast<TPixel, ushort>(rowSpan), rawScanlineSpan);
                }
                else
                {
                    using var rgbaBuffer = this.memoryAllocator.Allocate<Rgba64>(rowSpan.Length);
                    var rgbaSpan = rgbaBuffer.GetSpan().Slice(0, rowSpan.Length);
                    PixelOperations<TPixel>.Instance.ToRgba64(this.configuration, rowSpan, rgbaSpan);
                    WriteBigEndianSamples(MemoryMarshal.Cast<Rgba64, ushort>(rgbaSpan), rawScanlineSpan);
                }

                break;
            }

            default:
            {
                // 16 bit Rgb
                if (typeof(TPixel) == typeof(Rgb48))
                {
                    // The source row already holds the output samples (R, G, B); only the byte order differs.
                    WriteBigEndianSamples(MemoryMarshal.Cast<TPixel, ushort>(rowSpan), rawScanlineSpan);
                }
                else
                {
                    using var rgbBuffer = this.memoryAllocator.Allocate<Rgb48>(rowSpan.Length);
                    var rgbSpan = rgbBuffer.GetSpan().Slice(0, rowSpan.Length);
                    PixelOperations<TPixel>.Instance.ToRgb48(this.configuration, rowSpan, rgbSpan);
                    WriteBigEndianSamples(MemoryMarshal.Cast<Rgb48, ushort>(rgbSpan), rawScanlineSpan);
                }

                break;
            }
        }
    }

    /// <summary>
    /// Encodes the pixel data line by line.
    /// Each scanline is encoded in the most optimal manner to improve compression.
    /// </summary>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <param name="rowSpan">The row span.</param>
    /// <param name="quantized">The quantized pixels. Can be null.</param>
    /// <param name="row">The row.</param>
    private void CollectPixelBytes<TPixel>(ReadOnlySpan<TPixel> rowSpan, IndexedImageFrame<TPixel> quantized, int row)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        switch (this.options.ColorType)
        {
            case PngColorType.Palette:

                if (this.bitDepth < 8)
                {
                    PngEncoderHelpers.ScaleDownFrom8BitArray(quantized.DangerousGetRowSpan(row), this.currentScanline.GetSpan(), this.bitDepth);
                }
                else
                {
                    quantized.DangerousGetRowSpan(row).CopyTo(this.currentScanline.GetSpan());
                }

                break;
            case PngColorType.Grayscale:
            case PngColorType.GrayscaleWithAlpha:
                this.CollectGrayscaleBytes(rowSpan);
                break;
            case PngColorType.Rgb:
            case PngColorType.RgbWithAlpha:
            default:
                this.CollectTPixelBytes(rowSpan);
                break;
        }
    }

    /// <summary>
    /// Apply the line filter for the raw scanline to enable better compression.
    /// </summary>
    private void FilterPixelBytes(ref Span<byte> filter, ref Span<byte> attempt)
    {
        switch (this.options.FilterMethod)
        {
            case PngFilterMethod.None:
                NoneFilter.Encode(this.currentScanline.GetSpan(), filter);
                break;
            case PngFilterMethod.Sub:
                SubFilter.Encode(this.currentScanline.GetSpan(), filter, this.bytesPerPixel, out var _);
                break;

            case PngFilterMethod.Up:
                UpFilter.Encode(this.currentScanline.GetSpan(), this.previousScanline.GetSpan(), filter, out var _);
                break;

            case PngFilterMethod.Average:
                AverageFilter.Encode(this.currentScanline.GetSpan(), this.previousScanline.GetSpan(), filter, this.bytesPerPixel, out var _);
                break;

            case PngFilterMethod.Paeth:
                PaethFilter.Encode(this.currentScanline.GetSpan(), this.previousScanline.GetSpan(), filter, this.bytesPerPixel, out var _);
                break;
            case PngFilterMethod.Adaptive:
            default:
                this.ApplyOptimalFilteredScanline(ref filter, ref attempt);
                break;
        }
    }

    /// <summary>
    /// Collects the pixel data line by line for compressing.
    /// Each scanline is filtered in the most optimal manner to improve compression.
    /// </summary>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <param name="rowSpan">The row span.</param>
    /// <param name="filter">The filtered buffer.</param>
    /// <param name="attempt">Used for attempting optimized filtering.</param>
    /// <param name="quantized">The quantized pixels. Can be <see langword="null"/>.</param>
    /// <param name="row">The row number.</param>
    private void CollectAndFilterPixelRow<TPixel>(
        ReadOnlySpan<TPixel> rowSpan,
        ref Span<byte> filter,
        ref Span<byte> attempt,
        IndexedImageFrame<TPixel> quantized,
        int row)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        this.CollectPixelBytes(rowSpan, quantized, row);
        this.FilterPixelBytes(ref filter, ref attempt);
    }

    /// <summary>
    /// Encodes the indexed pixel data (with palette) for Adam7 interlaced mode.
    /// </summary>
    /// <param name="row">The row span.</param>
    /// <param name="filter">The filtered buffer.</param>
    /// <param name="attempt">Used for attempting optimized filtering.</param>
    private void EncodeAdam7IndexedPixelRow(
        ReadOnlySpan<byte> row,
        ref Span<byte> filter,
        ref Span<byte> attempt)
    {
        // CollectPixelBytes
        if (this.bitDepth < 8)
        {
            PngEncoderHelpers.ScaleDownFrom8BitArray(row, this.currentScanline.GetSpan(), this.bitDepth);
        }
        else
        {
            row.CopyTo(this.currentScanline.GetSpan());
        }

        this.FilterPixelBytes(ref filter, ref attempt);
    }

    /// <summary>
    /// Applies all PNG filters to the given scanline and returns the filtered scanline that is deemed
    /// to be most compressible, using lowest total variation as proxy for compressibility.
    /// </summary>
    private void ApplyOptimalFilteredScanline(ref Span<byte> filter, ref Span<byte> attempt)
    {
        // Palette images don't compress well with adaptive filtering.
        // Nor do images comprising a single row.
        if (this.options.ColorType == PngColorType.Palette || this.height == 1 || this.bitDepth < 8)
        {
            NoneFilter.Encode(this.currentScanline.GetSpan(), filter);
            return;
        }

        var current = this.currentScanline.GetSpan();
        var previous = this.previousScanline.GetSpan();

        var min = int.MaxValue;
        SubFilter.Encode(current, attempt, this.bytesPerPixel, out var sum);
        if (sum < min)
        {
            min = sum;
            SwapSpans(ref filter, ref attempt);
        }

        UpFilter.Encode(current, previous, attempt, out sum);
        if (sum < min)
        {
            min = sum;
            SwapSpans(ref filter, ref attempt);
        }

        AverageFilter.Encode(current, previous, attempt, this.bytesPerPixel, out sum);
        if (sum < min)
        {
            min = sum;
            SwapSpans(ref filter, ref attempt);
        }

        PaethFilter.Encode(current, previous, attempt, this.bytesPerPixel, out sum);
        if (sum < min)
        {
            SwapSpans(ref filter, ref attempt);
        }
    }

    /// <summary>
    /// Writes the header chunk to the stream.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    private void WriteHeaderChunk(Stream stream)
    {
        var header = new PngHeader(
            width: this.width,
            height: this.height,
            bitDepth: this.bitDepth,
            colorType: this.options.ColorType.Value,
            compressionMethod: 0, // None
            filterMethod: 0,
            interlaceMethod: this.options.InterlaceMethod.Value);

        header.WriteTo(this.chunkDataBuffer);

        this.WriteChunk(stream, PngChunkType.Header, this.chunkDataBuffer, 0, PngHeader.Size);
    }

    /// <summary>
    /// Writes the palette chunk to the stream.
    /// Should be written before the first IDAT chunk.
    /// </summary>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    /// <param name="quantized">The quantized frame.</param>
    private void WritePaletteChunk<TPixel>(Stream stream, IndexedImageFrame<TPixel> quantized)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        if (quantized is null)
        {
            return;
        }

        // Grab the palette and write it to the stream.
        var palette = quantized.Palette.Span;
        var paletteLength = palette.Length;
        var colorTableLength = paletteLength * Unsafe.SizeOf<Rgb24>();
        var hasAlpha = false;

        using var colorTable = this.memoryAllocator.Allocate<byte>(colorTableLength);
        using var alphaTable = this.memoryAllocator.Allocate<byte>(paletteLength);

        ref var colorTableRef = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, Rgb24>(colorTable.GetSpan()));
        ref var alphaTableRef = ref MemoryMarshal.GetReference(alphaTable.GetSpan());

        // Bulk convert our palette to RGBA to allow assignment to tables.
        using var rgbaOwner = quantized.Configuration.MemoryAllocator.Allocate<Rgba32>(paletteLength);
        var rgbaPaletteSpan = rgbaOwner.GetSpan();
        PixelOperations<TPixel>.Instance.ToRgba32(quantized.Configuration, quantized.Palette.Span, rgbaPaletteSpan);
        ref var rgbaPaletteRef = ref MemoryMarshal.GetReference(rgbaPaletteSpan);

        // Loop, assign, and extract alpha values from the palette.
        for (var i = 0; i < paletteLength; i++)
        {
            var rgba = Unsafe.Add(ref rgbaPaletteRef, i);
            var alpha = rgba.A;

            Unsafe.Add(ref colorTableRef, i) = rgba.Rgb;
            if (alpha > this.options.Threshold)
            {
                alpha = byte.MaxValue;
            }

            hasAlpha = hasAlpha || alpha < byte.MaxValue;
            Unsafe.Add(ref alphaTableRef, i) = alpha;
        }

        this.WriteChunk(stream, PngChunkType.Palette, colorTable.GetSpan(), 0, colorTableLength);

        // Write the transparency data
        if (hasAlpha)
        {
            this.WriteChunk(stream, PngChunkType.Transparency, alphaTable.GetSpan(), 0, paletteLength);
        }
    }

    /// <summary>
    /// Writes the physical dimension information to the stream.
    /// Should be written before IDAT chunk.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    /// <param name="meta">The image metadata.</param>
    private void WritePhysicalChunk(Stream stream, ImageMetadata meta)
    {
        if (((this.options.ChunkFilter ?? PngChunkFilter.None) & PngChunkFilter.ExcludePhysicalChunk) == PngChunkFilter.ExcludePhysicalChunk)
        {
            return;
        }

        PhysicalChunkData.FromMetadata(meta).WriteTo(this.chunkDataBuffer);

        this.WriteChunk(stream, PngChunkType.Physical, this.chunkDataBuffer, 0, PhysicalChunkData.Size);
    }

    /// <summary>
    /// Writes the eXIf chunk to the stream, if any EXIF Profile values are present in the metadata.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    /// <param name="meta">The image metadata.</param>
    private void WriteExifChunk(Stream stream, ImageMetadata meta)
    {
        if (((this.options.ChunkFilter ?? PngChunkFilter.None) & PngChunkFilter.ExcludeExifChunk) == PngChunkFilter.ExcludeExifChunk)
        {
            return;
        }

        if (meta.ExifProfile is null || meta.ExifProfile.Values.Count == 0)
        {
            return;
        }

        meta.SyncProfiles();
        this.WriteChunk(stream, PngChunkType.Exif, meta.ExifProfile.ToByteArray());
    }

    /// <summary>
    /// Writes an iTXT chunk, containing the XMP metadata to the stream, if such profile is present in the metadata.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    /// <param name="meta">The image metadata.</param>
    private void WriteXmpChunk(Stream stream, ImageMetadata meta)
    {
        const int iTxtHeaderSize = 5;
        if (((this.options.ChunkFilter ?? PngChunkFilter.None) & PngChunkFilter.ExcludeTextChunks) == PngChunkFilter.ExcludeTextChunks)
        {
            return;
        }

        if (meta.XmpProfile is null)
        {
            return;
        }

        var xmpData = meta.XmpProfile.Data;

        if (xmpData.Length == 0)
        {
            return;
        }

        var payloadLength = xmpData.Length + PngConstants.XmpKeyword.Length + iTxtHeaderSize;
        using (var owner = this.memoryAllocator.Allocate<byte>(payloadLength))
        {
            var payload = owner.GetSpan();
            PngConstants.XmpKeyword.CopyTo(payload);
            var bytesWritten = PngConstants.XmpKeyword.Length;

            // Write the iTxt header (all zeros in this case)
            payload[bytesWritten++] = 0;
            payload[bytesWritten++] = 0;
            payload[bytesWritten++] = 0;
            payload[bytesWritten++] = 0;
            payload[bytesWritten++] = 0;

            // And the XMP data itself
            xmpData.CopyTo(payload.Slice(bytesWritten));
            this.WriteChunk(stream, PngChunkType.InternationalText, payload);
        }
    }

    /// <summary>
    /// Writes a text chunk to the stream. Can be either a tTXt, iTXt or zTXt chunk,
    /// depending whether the text contains any latin characters or should be compressed.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    /// <param name="meta">The image metadata.</param>
    private void WriteTextChunks(Stream stream, PngMetadata meta)
    {
        if (((this.options.ChunkFilter ?? PngChunkFilter.None) & PngChunkFilter.ExcludeTextChunks) == PngChunkFilter.ExcludeTextChunks)
        {
            return;
        }

        const int MaxLatinCode = 255;
        for (var i = 0; i < meta.TextData.Count; i++)
        {
            var textData = meta.TextData[i];
            var hasUnicodeCharacters = false;
            foreach (var c in textData.Value)
            {
                if (c > MaxLatinCode)
                {
                    hasUnicodeCharacters = true;
                    break;
                }
            }

            if (hasUnicodeCharacters || (!string.IsNullOrWhiteSpace(textData.LanguageTag) ||
                                         !string.IsNullOrWhiteSpace(textData.TranslatedKeyword)))
            {
                // Write iTXt chunk.
                var keywordBytes = PngConstants.Encoding.GetBytes(textData.Keyword);
                var textBytes = textData.Value.Length > this.options.TextCompressionThreshold
                    ? this.GetCompressedTextBytes(PngConstants.TranslatedEncoding.GetBytes(textData.Value))
                    : PngConstants.TranslatedEncoding.GetBytes(textData.Value);

                // The language tag and translated keyword are optional: a missing one is written as empty.
                var translatedKeyword = PngConstants.TranslatedEncoding.GetBytes(textData.TranslatedKeyword ?? string.Empty);
                var languageTag = PngConstants.LanguageEncoding.GetBytes(textData.LanguageTag ?? string.Empty);

                var payloadLength = keywordBytes.Length + textBytes.Length + translatedKeyword.Length + languageTag.Length + 5;
                using (var owner = this.memoryAllocator.Allocate<byte>(payloadLength))
                {
                    var outputBytes = owner.GetSpan();
                    keywordBytes.CopyTo(outputBytes);
                    var bytesWritten = keywordBytes.Length;
                    outputBytes[bytesWritten++] = 0;
                    if (textData.Value.Length > this.options.TextCompressionThreshold)
                    {
                        // Indicate that the text is compressed.
                        outputBytes[bytesWritten++] = 1;
                    }
                    else
                    {
                        outputBytes[bytesWritten++] = 0;
                    }

                    outputBytes[bytesWritten++] = 0;
                    languageTag.CopyTo(outputBytes.Slice(bytesWritten));
                    bytesWritten += languageTag.Length;
                    outputBytes[bytesWritten++] = 0;
                    translatedKeyword.CopyTo(outputBytes.Slice(bytesWritten));
                    bytesWritten += translatedKeyword.Length;
                    outputBytes[bytesWritten++] = 0;
                    textBytes.CopyTo(outputBytes.Slice(bytesWritten));
                    this.WriteChunk(stream, PngChunkType.InternationalText, outputBytes);
                }
            }
            else
            {
                if (textData.Value.Length > this.options.TextCompressionThreshold)
                {
                    // Write zTXt chunk.
                    var compressedData =
                        this.GetCompressedTextBytes(PngConstants.Encoding.GetBytes(textData.Value));
                    var payloadLength = textData.Keyword.Length + compressedData.Length + 2;
                    using (var owner = this.memoryAllocator.Allocate<byte>(payloadLength))
                    {
                        var outputBytes = owner.GetSpan();
                        PngConstants.Encoding.GetBytes(textData.Keyword).CopyTo(outputBytes);
                        var bytesWritten = textData.Keyword.Length;
                        outputBytes[bytesWritten++] = 0;
                        outputBytes[bytesWritten++] = 0;
                        compressedData.CopyTo(outputBytes.Slice(bytesWritten));
                        this.WriteChunk(stream, PngChunkType.CompressedText, outputBytes);
                    }
                }
                else
                {
                    // Write tEXt chunk.
                    var payloadLength = textData.Keyword.Length + textData.Value.Length + 1;
                    using (var owner = this.memoryAllocator.Allocate<byte>(payloadLength))
                    {
                        var outputBytes = owner.GetSpan();
                        PngConstants.Encoding.GetBytes(textData.Keyword).CopyTo(outputBytes);
                        var bytesWritten = textData.Keyword.Length;
                        outputBytes[bytesWritten++] = 0;
                        PngConstants.Encoding.GetBytes(textData.Value)
                            .CopyTo(outputBytes.Slice(bytesWritten));
                        this.WriteChunk(stream, PngChunkType.Text, outputBytes);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Compresses a given text using Zlib compression.
    /// </summary>
    /// <param name="textBytes">The text bytes to compress.</param>
    /// <returns>The compressed text byte array.</returns>
    private byte[] GetCompressedTextBytes(byte[] textBytes)
    {
        using (var memoryStream = new MemoryStream())
        {
            using (var deflateStream = new ZlibDeflateStream(this.memoryAllocator, memoryStream, this.options.CompressionLevel))
            {
                deflateStream.Write(textBytes);
            }

            return memoryStream.ToArray();
        }
    }

    /// <summary>
    /// Writes the iCCP chunk holding the ICC profile, if there is one and it suits the colour type being written:
    /// a GRAY profile for grayscale (with or without alpha), an RGB profile for truecolour (with or without alpha)
    /// and indexed colour. A profile of any other colour space would contradict IHDR, so it is left out of this file
    /// (the image's metadata is not changed). Must be written before the PLTE and IDAT chunks. No sRGB chunk is
    /// written, so the two never conflict.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    /// <param name="profile">The profile to write: the image's, or else the first frame's; null for none.</param>
    private void WriteEmbeddedColorProfileChunk(Stream stream, IccProfile profile)
    {
        if (((this.options.ChunkFilter ?? PngChunkFilter.None) & PngChunkFilter.ExcludeIccProfileChunk) == PngChunkFilter.ExcludeIccProfileChunk)
        {
            return;
        }

        var profileBytes = profile?.ToByteArray();
        if (profileBytes is null || profileBytes.Length == 0)
        {
            return;
        }

        var colorChannels = this.options.ColorType is PngColorType.Grayscale or PngColorType.GrayscaleWithAlpha ? 1 : 3;
        if (!IccDataColorSpace.Matches(profileBytes, colorChannels))
        {
            return;
        }

        // Profile name, null separator, compression method 0 (zlib), then the zlib datastream.
        var compressedProfile = this.GetCompressedTextBytes(profileBytes);
        var nameLength = IccProfileName.Length;
        var payloadLength = nameLength + 2 + compressedProfile.Length;
        using var owner = this.memoryAllocator.Allocate<byte>(payloadLength);
        var payload = owner.GetSpan().Slice(0, payloadLength);
        PngConstants.Encoding.GetBytes(IccProfileName, payload);
        payload[nameLength] = 0;
        payload[nameLength + 1] = 0;
        compressedProfile.CopyTo(payload.Slice(nameLength + 2));
        this.WriteChunk(stream, PngChunkType.EmbeddedColorProfile, payload);
    }

    /// <summary>
    /// Writes the gamma information to the stream.
    /// Should be written before PLTE and IDAT chunk.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    private void WriteGammaChunk(Stream stream)
    {
        if (((this.options.ChunkFilter ?? PngChunkFilter.None) & PngChunkFilter.ExcludeGammaChunk) == PngChunkFilter.ExcludeGammaChunk)
        {
            return;
        }

        if (this.options.Gamma > 0)
        {
            // 4-byte unsigned integer of gamma * 100,000.
            var gammaValue = (uint)(this.options.Gamma * 100_000F);

            BinaryPrimitives.WriteUInt32BigEndian(this.chunkDataBuffer.AsSpan(0, 4), gammaValue);

            this.WriteChunk(stream, PngChunkType.Gamma, this.chunkDataBuffer, 0, 4);
        }
    }

    /// <summary>
    /// Writes the transparency chunk to the stream.
    /// Should be written after PLTE and before IDAT.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    /// <param name="pngMetadata">The image metadata.</param>
    private void WriteTransparencyChunk(Stream stream, PngMetadata pngMetadata)
    {
        if (!pngMetadata.HasTransparency)
        {
            return;
        }

        var alpha = this.chunkDataBuffer.AsSpan();
        if (pngMetadata.ColorType == PngColorType.Rgb)
        {
            if (pngMetadata.TransparentRgb48.HasValue && this.use16Bit)
            {
                var rgb = pngMetadata.TransparentRgb48.Value;
                // PNG stores every multi-byte value, including the tRNS samples, most significant byte first.
                BinaryPrimitives.WriteUInt16BigEndian(alpha, rgb.R);
                BinaryPrimitives.WriteUInt16BigEndian(alpha.Slice(2, 2), rgb.G);
                BinaryPrimitives.WriteUInt16BigEndian(alpha.Slice(4, 2), rgb.B);

                this.WriteChunk(stream, PngChunkType.Transparency, this.chunkDataBuffer, 0, 6);
            }
            else if (pngMetadata.TransparentRgb24.HasValue)
            {
                alpha.Clear();
                var rgb = pngMetadata.TransparentRgb24.Value;
                alpha[1] = rgb.R;
                alpha[3] = rgb.G;
                alpha[5] = rgb.B;
                this.WriteChunk(stream, PngChunkType.Transparency, this.chunkDataBuffer, 0, 6);
            }
        }
        else if (pngMetadata.ColorType == PngColorType.Grayscale)
        {
            if (pngMetadata.TransparentL16.HasValue && this.use16Bit)
            {
                BinaryPrimitives.WriteUInt16BigEndian(alpha, pngMetadata.TransparentL16.Value.PackedValue);
                this.WriteChunk(stream, PngChunkType.Transparency, this.chunkDataBuffer, 0, 2);
            }
            else if (pngMetadata.TransparentL8.HasValue)
            {
                alpha.Clear();
                alpha[1] = pngMetadata.TransparentL8.Value.PackedValue;
                this.WriteChunk(stream, PngChunkType.Transparency, this.chunkDataBuffer, 0, 2);
            }
        }
    }

    /// <summary>
    /// Writes the pixel information to the stream.
    /// </summary>
    /// <typeparam name="TPixel">The pixel format.</typeparam>
    /// <param name="pixels">The image.</param>
    /// <param name="quantized">The quantized pixel data. Can be null.</param>
    /// <param name="stream">The stream.</param>
    private void WriteDataChunks<TPixel>(Image<TPixel> pixels, IndexedImageFrame<TPixel> quantized, Stream stream)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        using var memoryStream = new MemoryStream();
        using (var deflateStream = new ZlibDeflateStream(this.memoryAllocator, memoryStream, this.options.CompressionLevel))
        {
            if (this.options.InterlaceMethod == PngInterlaceMode.Adam7)
            {
                if (quantized != null)
                {
                    this.EncodeAdam7IndexedPixels(quantized, deflateStream);
                }
                else
                {
                    this.EncodeAdam7Pixels(pixels, deflateStream);
                }
            }
            else
            {
                this.EncodePixels(pixels, quantized, deflateStream);
            }
        }

        // Emit the chunks straight from the stream's own buffer rather than from a copy of the whole payload.
        if (!memoryStream.TryGetBuffer(out var compressed))
        {
            compressed = new ArraySegment<byte>(memoryStream.ToArray());
        }

        var buffer = compressed.Array;
        var bufferOffset = compressed.Offset;
        var bufferLength = compressed.Count;

        // Store the chunks in repeated 64k blocks.
        // This reduces the memory load for decoding the image for many decoders.
        var numChunks = bufferLength / MaxBlockSize;

        if (bufferLength % MaxBlockSize != 0)
        {
            numChunks++;
        }

        for (var i = 0; i < numChunks; i++)
        {
            var length = bufferLength - (i * MaxBlockSize);

            if (length > MaxBlockSize)
            {
                length = MaxBlockSize;
            }

            this.WriteChunk(stream, PngChunkType.Data, buffer, bufferOffset + (i * MaxBlockSize), length);
        }
    }

    /// <summary>
    /// Allocates the buffers for each scanline.
    /// </summary>
    /// <param name="bytesPerScanline">The bytes per scanline.</param>
    private void AllocateScanlineBuffers(int bytesPerScanline)
    {
        // Clean up from any potential previous runs.
        this.previousScanline?.Dispose();
        this.currentScanline?.Dispose();
        this.previousScanline = this.memoryAllocator.Allocate<byte>(bytesPerScanline, AllocationOptions.Clean);
        this.currentScanline = this.memoryAllocator.Allocate<byte>(bytesPerScanline, AllocationOptions.Clean);
    }

    /// <summary>
    /// Encodes the pixels.
    /// </summary>
    /// <typeparam name="TPixel">The type of the pixel.</typeparam>
    /// <param name="pixels">The pixels.</param>
    /// <param name="quantized">The quantized pixels span.</param>
    /// <param name="deflateStream">The deflate stream.</param>
    private void EncodePixels<TPixel>(Image<TPixel> pixels, IndexedImageFrame<TPixel> quantized, ZlibDeflateStream deflateStream)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var bytesPerScanline = this.CalculateScanlineLength(this.width);
        var filterLength = bytesPerScanline + 1;
        this.AllocateScanlineBuffers(bytesPerScanline);

        using var filterBuffer = this.memoryAllocator.Allocate<byte>(filterLength, AllocationOptions.Clean);
        using var attemptBuffer = this.memoryAllocator.Allocate<byte>(filterLength, AllocationOptions.Clean);

        pixels.ProcessPixelRows(accessor =>
        {
            var filter = filterBuffer.GetSpan();
            var attempt = attemptBuffer.GetSpan();
            for (var y = 0; y < this.height; y++)
            {
                this.CollectAndFilterPixelRow(accessor.GetRowSpan(y), ref filter, ref attempt, quantized, y);
                deflateStream.Write(filter);
                this.SwapScanlineBuffers();
            }
        });
    }

    /// <summary>
    /// Interlaced encoding the pixels.
    /// </summary>
    /// <typeparam name="TPixel">The type of the pixel.</typeparam>
    /// <param name="image">The image.</param>
    /// <param name="deflateStream">The deflate stream.</param>
    private void EncodeAdam7Pixels<TPixel>(Image<TPixel> image, ZlibDeflateStream deflateStream)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = image.Width;
        var height = image.Height;
        var pixelBuffer = image.Frames.RootFrame.PixelBuffer;
        for (var pass = 0; pass < 7; pass++)
        {
            var startRow = Adam7.FirstRow[pass];
            var startCol = Adam7.FirstColumn[pass];
            var blockWidth = Adam7.ComputeBlockWidth(width, pass);

            // A pass with no columns or no rows holds no scanlines at all, not even filter bytes; skip to the next pass.
            if (blockWidth == 0 || Adam7.ComputeBlockHeight(height, pass) == 0)
            {
                continue;
            }

            var bytesPerScanline = this.bytesPerPixel <= 1
                ? ((blockWidth * this.bitDepth) + 7) / 8
                : blockWidth * this.bytesPerPixel;

            var filterLength = bytesPerScanline + 1;
            this.AllocateScanlineBuffers(bytesPerScanline);

            using var blockBuffer = this.memoryAllocator.Allocate<TPixel>(blockWidth);
            using var filterBuffer = this.memoryAllocator.Allocate<byte>(filterLength, AllocationOptions.Clean);
            using var attemptBuffer = this.memoryAllocator.Allocate<byte>(filterLength, AllocationOptions.Clean);

            var block = blockBuffer.GetSpan();
            var filter = filterBuffer.GetSpan();
            var attempt = attemptBuffer.GetSpan();

            for (var row = startRow; row < height; row += Adam7.RowIncrement[pass])
            {
                // Collect pixel data
                var srcRow = pixelBuffer.DangerousGetRowSpan(row);
                for (int col = startCol, i = 0; col < width; col += Adam7.ColumnIncrement[pass])
                {
                    block[i++] = srcRow[col];
                }

                // Encode data
                // Note: quantized parameter not used
                // Note: row parameter not used
                this.CollectAndFilterPixelRow<TPixel>(block, ref filter, ref attempt, null, -1);
                deflateStream.Write(filter);

                this.SwapScanlineBuffers();
            }
        }
    }

    /// <summary>
    /// Interlaced encoding the quantized (indexed, with palette) pixels.
    /// </summary>
    /// <typeparam name="TPixel">The type of the pixel.</typeparam>
    /// <param name="quantized">The quantized.</param>
    /// <param name="deflateStream">The deflate stream.</param>
    private void EncodeAdam7IndexedPixels<TPixel>(IndexedImageFrame<TPixel> quantized, ZlibDeflateStream deflateStream)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        var width = quantized.Width;
        var height = quantized.Height;
        for (var pass = 0; pass < 7; pass++)
        {
            var startRow = Adam7.FirstRow[pass];
            var startCol = Adam7.FirstColumn[pass];
            var blockWidth = Adam7.ComputeBlockWidth(width, pass);

            // A pass with no columns or no rows holds no scanlines at all, not even filter bytes; skip to the next pass.
            if (blockWidth == 0 || Adam7.ComputeBlockHeight(height, pass) == 0)
            {
                continue;
            }

            var bytesPerScanline = this.bytesPerPixel <= 1
                ? ((blockWidth * this.bitDepth) + 7) / 8
                : blockWidth * this.bytesPerPixel;

            var filterLength = bytesPerScanline + 1;

            this.AllocateScanlineBuffers(bytesPerScanline);

            using var blockBuffer = this.memoryAllocator.Allocate<byte>(blockWidth);
            using var filterBuffer = this.memoryAllocator.Allocate<byte>(filterLength, AllocationOptions.Clean);
            using var attemptBuffer = this.memoryAllocator.Allocate<byte>(filterLength, AllocationOptions.Clean);

            var block = blockBuffer.GetSpan();
            var filter = filterBuffer.GetSpan();
            var attempt = attemptBuffer.GetSpan();

            for (var row = startRow;
                 row < height;
                 row += Adam7.RowIncrement[pass])
            {
                // Collect data
                var srcRow = quantized.DangerousGetRowSpan(row);
                for (int col = startCol, i = 0;
                     col < width;
                     col += Adam7.ColumnIncrement[pass])
                {
                    block[i++] = srcRow[col];
                }

                // Encode data
                this.EncodeAdam7IndexedPixelRow(block, ref filter, ref attempt);
                deflateStream.Write(filter);

                this.SwapScanlineBuffers();
            }
        }
    }

    /// <summary>
    /// Writes the chunk end to the stream.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> containing image data.</param>
    private void WriteEndChunk(Stream stream) => this.WriteChunk(stream, PngChunkType.End, null);

    /// <summary>
    /// Writes a chunk to the stream.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> to write to.</param>
    /// <param name="type">The type of chunk to write.</param>
    /// <param name="data">The <see cref="T:byte[]"/> containing data.</param>
    private void WriteChunk(Stream stream, PngChunkType type, Span<byte> data)
        => this.WriteChunk(stream, type, data, 0, data.Length);

    /// <summary>
    /// Writes a chunk of a specified length to the stream at the given offset.
    /// </summary>
    /// <param name="stream">The <see cref="Stream"/> to write to.</param>
    /// <param name="type">The type of chunk to write.</param>
    /// <param name="data">The <see cref="T:byte[]"/> containing data.</param>
    /// <param name="offset">The position to offset the data at.</param>
    /// <param name="length">The of the data to write.</param>
    private void WriteChunk(Stream stream, PngChunkType type, Span<byte> data, int offset, int length)
    {
        BinaryPrimitives.WriteInt32BigEndian(this.buffer, length);
        BinaryPrimitives.WriteUInt32BigEndian(this.buffer.AsSpan(4, 4), (uint)type);

        stream.Write(this.buffer, 0, 8);

        var crc = Crc32.Calculate(this.buffer.AsSpan(4, 4)); // Write the type buffer

        if ((!data.IsEmpty) && length > 0)
        {
            stream.Write(data, offset, length);

            crc = Crc32.Calculate(crc, data.Slice(offset, length));
        }

        BinaryPrimitives.WriteUInt32BigEndian(this.buffer, crc);

        stream.Write(this.buffer, 0, 4); // write the crc
    }

    /// <summary>
    /// Calculates the scanline length.
    /// </summary>
    /// <param name="width">The width of the row.</param>
    /// <returns>
    /// The <see cref="int"/> representing the length.
    /// </returns>
    private int CalculateScanlineLength(int width)
    {
        var mod = this.bitDepth == 16 ? 16 : 8;
        var scanlineLength = width * this.bitDepth * this.bytesPerPixel;

        var amount = scanlineLength % mod;
        if (amount != 0)
        {
            scanlineLength += mod - amount;
        }

        return scanlineLength / mod;
    }

    private void SwapScanlineBuffers()
    {
        var temp = this.previousScanline;
        this.previousScanline = this.currentScanline;
        this.currentScanline = temp;
    }

    private static void SwapSpans<T>(ref Span<T> a, ref Span<T> b)
    {
        var t = b;
        b = a;
        a = t;
    }
}