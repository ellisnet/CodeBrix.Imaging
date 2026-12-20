using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.Metadata.Profiles.Icc;

namespace CodeBrix.Imaging.PixelFormats.Utils;

/// <summary>
/// Converts between image frames and <see cref="RawPixelBuffer"/> instances.
/// </summary>
internal static class RawPixelConverter
{
    //Fixes the alpha of one row of source pixels in place, so the row holds straight alpha
    private delegate void RowAlphaFix<TSource>(Span<TSource> row, PixelAlphaRepresentation alpha);

    /// <summary>
    /// Copies a frame into a new, tightly packed, straight-alpha buffer in the requested layout.
    /// </summary>
    /// <param name="frame">The frame to copy.</param>
    /// <param name="layout">The layout of the new buffer.</param>
    /// <param name="iccProfile">The ICC profile bytes to record, or null.</param>
    /// <returns>The new buffer.</returns>
    public static RawPixelBuffer FromFrame(ImageFrame frame, RawPixelLayout layout, byte[] iccProfile)
    {
        int bytesPerPixel = RawPixelBuffer.GetBytesPerPixel(layout);
        long length = (long)frame.Width * frame.Height * bytesPerPixel;
        if (length > Array.MaxLength)
        {
            throw new InvalidOperationException(
                $"A {frame.Width} x {frame.Height} image in {layout} needs {length} bytes, more than one array can hold.");
        }

        var pixels = new byte[length];
        switch (layout)
        {
            case RawPixelLayout.Rgba8888:
                CopyFrame<Rgba32>(frame, pixels);
                break;
            case RawPixelLayout.Bgra8888:
                CopyFrame<Bgra32>(frame, pixels);
                break;
            case RawPixelLayout.Rgba16161616:
                CopyFrame<Rgba64>(frame, pixels);
                break;
            default:
                CopyFrame<RgbaVector>(frame, pixels);
                break;
        }

        return new RawPixelBuffer(
            pixels,
            frame.Width,
            frame.Height,
            frame.Width * bytesPerPixel,
            layout,
            PixelAlphaRepresentation.Unassociated,
            iccProfile);
    }

    /// <summary>
    /// Creates an image from a buffer, converting to straight alpha and to <typeparamref name="TPixel"/>.
    /// </summary>
    /// <typeparam name="TPixel">The pixel type of the new image.</typeparam>
    /// <param name="configuration">The configuration of the new image.</param>
    /// <param name="buffer">The buffer to read.</param>
    /// <param name="expectedFormat">The format to record in the image's metadata, or null.</param>
    /// <returns>The new image.</returns>
    public static Image<TPixel> ToImage<TPixel>(Configuration configuration, RawPixelBuffer buffer, IImageFormat expectedFormat)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        //Every row below is written in full, so the library's own pixel types need no cleared memory first. The
        //conversion into a pixel type defined elsewhere is that type's code and might leave fields unwritten, so
        //such an image is created cleared as before.
        var metadata = new ImageMetadata(expectedFormat);
        Image<TPixel> image = typeof(TPixel).Assembly == typeof(RawPixelConverter).Assembly
            ? Image<TPixel>.CreateForFullOverwrite(configuration, buffer.Width, buffer.Height, metadata)
            : new Image<TPixel>(configuration, buffer.Width, buffer.Height, metadata);
        try
        {
            Buffer2D<TPixel> destination = image.Frames.RootFrame.PixelBuffer;
            switch (buffer.Layout)
            {
                case RawPixelLayout.Rgba8888 when typeof(TPixel) == typeof(Rgba32):
                case RawPixelLayout.Bgra8888 when typeof(TPixel) == typeof(Bgra32):
                    CopyRows8888(buffer, destination, false);
                    break;
                case RawPixelLayout.Bgra8888 when typeof(TPixel) == typeof(Rgba32):
                    CopyRows8888(buffer, destination, true);
                    break;
                case RawPixelLayout.Rgba8888:
                    CopyRows<Rgba32, TPixel>(configuration, buffer, destination, FixAlpha);
                    break;
                case RawPixelLayout.Bgra8888:
                    CopyRows<Bgra32, TPixel>(configuration, buffer, destination, FixAlpha);
                    break;
                case RawPixelLayout.Rgba16161616:
                    CopyRows<Rgba64, TPixel>(configuration, buffer, destination, FixAlpha);
                    break;
                default:
                    CopyRows<RgbaVector, TPixel>(configuration, buffer, destination, FixAlpha);
                    break;
            }

            if (buffer.IccProfile != null)
            {
                image.Metadata.IccProfile = new IccProfile((byte[])buffer.IccProfile.Clone());
            }

            return image;
        }
        catch
        {
            image.Dispose();
            throw;
        }
    }

    private static void CopyFrame<TDestination>(ImageFrame frame, byte[] pixels)
        where TDestination : unmanaged, IPixel<TDestination>
    {
        using var manager = new ByteMemoryManager<TDestination>(pixels);
        frame.CopyPixelsTo(MemoryGroup<TDestination>.Wrap(manager.Memory));
    }

    //Any layout into any pixel type, through a scratch row when the alpha needs fixing first
    private static void CopyRows<TSource, TPixel>(
        Configuration configuration,
        RawPixelBuffer buffer,
        Buffer2D<TPixel> destination,
        RowAlphaFix<TSource> fixAlpha)
        where TSource : unmanaged, IPixel<TSource>
        where TPixel : unmanaged, IPixel<TPixel>
    {
        int width = buffer.Width;
        int packedRowBytes = width * buffer.BytesPerPixel;
        bool straight = buffer.Alpha == PixelAlphaRepresentation.Unassociated;
        using IMemoryOwner<TSource> scratchOwner = straight ? null : configuration.MemoryAllocator.Allocate<TSource>(width);
        Span<TSource> scratch = straight ? default : scratchOwner.Memory.Span[..width];
        PixelOperations<TSource> operations = PixelOperations<TSource>.Instance;

        for (int y = 0; y < buffer.Height; y++)
        {
            var rowStart = (int)((long)y * buffer.RowBytes);
            ReadOnlySpan<TSource> row = MemoryMarshal.Cast<byte, TSource>(buffer.Pixels.AsSpan(rowStart, packedRowBytes));
            if (!straight)
            {
                row.CopyTo(scratch);
                fixAlpha(scratch, buffer.Alpha);
                row = scratch;
            }

            operations.To(configuration, row, destination.DangerousGetRowSpan(y));
        }
    }

    //Four 8-bit channels with alpha last into a pixel type with the same bytes (Rgba8888 into Rgba32, Bgra8888 into
    //Bgra32), or with red and blue swapped (Bgra8888 into Rgba32): each destination row is written once, straight
    //from the caller's bytes, which are only read
    private static void CopyRows8888<TPixel>(RawPixelBuffer buffer, Buffer2D<TPixel> destination, bool swapRedAndBlue)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        int packedRowBytes = buffer.Width * 4;
        for (int y = 0; y < buffer.Height; y++)
        {
            var rowStart = (int)((long)y * buffer.RowBytes);
            ReadOnlySpan<byte> source = buffer.Pixels.AsSpan(rowStart, packedRowBytes);
            Span<byte> target = MemoryMarshal.AsBytes(destination.DangerousGetRowSpan(y));
            switch (buffer.Alpha)
            {
                case PixelAlphaRepresentation.Associated:
                    UnpremultiplyRow8888(source, target, swapRedAndBlue);
                    break;
                case PixelAlphaRepresentation.None when !swapRedAndBlue:
                    CopyRowOpaque8888(source, target);
                    break;
                default:
                    if (swapRedAndBlue)
                    {
                        PixelConverter.FromBgra32.ToRgba32(source, target);
                    }
                    else
                    {
                        source.CopyTo(target);
                    }

                    if (buffer.Alpha == PixelAlphaRepresentation.None)
                    {
                        SetAlphaOpaque8888(target);
                    }

                    break;
            }
        }
    }

    //Copies a row of 4-byte pixels and sets each pixel's fourth (alpha) byte to 255 in the destination
    private static void CopyRowOpaque8888(ReadOnlySpan<byte> source, Span<byte> target)
    {
        target = target[..source.Length];
        ref byte sourceStart = ref MemoryMarshal.GetReference(source);
        ref byte targetStart = ref MemoryMarshal.GetReference(target);
        int done = 0;

        //The mask is written in byte order (255 in every fourth byte), so it holds on any endianness
        if (Vector256.IsHardwareAccelerated)
        {
            Vector256<byte> alpha = Vector256.Create(
                (byte)0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255,
                0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255);
            for (; done <= source.Length - Vector256<byte>.Count; done += Vector256<byte>.Count)
            {
                (Vector256.LoadUnsafe(ref sourceStart, (nuint)done) | alpha).StoreUnsafe(ref targetStart, (nuint)done);
            }
        }

        if (Vector128.IsHardwareAccelerated)
        {
            Vector128<byte> alpha = Vector128.Create((byte)0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255, 0, 0, 0, 255);
            for (; done <= source.Length - Vector128<byte>.Count; done += Vector128<byte>.Count)
            {
                (Vector128.LoadUnsafe(ref sourceStart, (nuint)done) | alpha).StoreUnsafe(ref targetStart, (nuint)done);
            }
        }

        //The rest (all of it without vector hardware): one block copy, then the alpha bytes
        Span<byte> rest = target[done..];
        source[done..].CopyTo(rest);
        SetAlphaOpaque8888(rest);
    }

    private static void SetAlphaOpaque8888(Span<byte> row)
    {
        for (int i = 3; i < row.Length; i += 4)
        {
            row[i] = byte.MaxValue;
        }
    }

    //Premultiplied 4-byte pixels (alpha last) to straight alpha, written straight into the destination; with
    //swapRedAndBlue the first and third bytes trade places, so BGRA becomes RGBA
    private static void UnpremultiplyRow8888(ReadOnlySpan<byte> source, Span<byte> target, bool swapRedAndBlue)
    {
        int first = swapRedAndBlue ? 2 : 0;
        int third = swapRedAndBlue ? 0 : 2;
        target = target[..source.Length];
        for (int i = 0; i < source.Length; i += 4)
        {
            byte alpha = source[i + 3];
            target[i + first] = Unpremultiply(source[i], alpha);
            target[i + 1] = Unpremultiply(source[i + 1], alpha);
            target[i + third] = Unpremultiply(source[i + 2], alpha);
            target[i + 3] = alpha;
        }
    }

    private static void FixAlpha(Span<Rgba32> row, PixelAlphaRepresentation alpha)
    {
        for (int i = 0; i < row.Length; i++)
        {
            ref Rgba32 p = ref row[i];
            if (alpha == PixelAlphaRepresentation.None)
            {
                p.A = byte.MaxValue;
            }
            else
            {
                p.R = Unpremultiply(p.R, p.A);
                p.G = Unpremultiply(p.G, p.A);
                p.B = Unpremultiply(p.B, p.A);
            }
        }
    }

    private static void FixAlpha(Span<Bgra32> row, PixelAlphaRepresentation alpha)
    {
        for (int i = 0; i < row.Length; i++)
        {
            ref Bgra32 p = ref row[i];
            if (alpha == PixelAlphaRepresentation.None)
            {
                p.A = byte.MaxValue;
            }
            else
            {
                p.R = Unpremultiply(p.R, p.A);
                p.G = Unpremultiply(p.G, p.A);
                p.B = Unpremultiply(p.B, p.A);
            }
        }
    }

    private static void FixAlpha(Span<Rgba64> row, PixelAlphaRepresentation alpha)
    {
        for (int i = 0; i < row.Length; i++)
        {
            ref Rgba64 p = ref row[i];
            if (alpha == PixelAlphaRepresentation.None)
            {
                p.A = ushort.MaxValue;
            }
            else
            {
                p.R = Unpremultiply(p.R, p.A);
                p.G = Unpremultiply(p.G, p.A);
                p.B = Unpremultiply(p.B, p.A);
            }
        }
    }

    private static void FixAlpha(Span<RgbaVector> row, PixelAlphaRepresentation alpha)
    {
        for (int i = 0; i < row.Length; i++)
        {
            ref RgbaVector p = ref row[i];
            if (alpha == PixelAlphaRepresentation.None)
            {
                p.A = 1f;
            }
            else if (p.A > 0f)
            {
                p.R /= p.A;
                p.G /= p.A;
                p.B /= p.A;
            }
            else
            {
                p.R = 0f;
                p.G = 0f;
                p.B = 0f;
            }
        }
    }

    //Premultiplied colour -> straight colour, rounded to nearest; a fully transparent pixel has no colour
    private static byte Unpremultiply(byte value, byte alpha)
        => alpha == 0 ? (byte)0 : (byte)Math.Min(byte.MaxValue, ((value * byte.MaxValue) + (alpha / 2)) / alpha);

    private static ushort Unpremultiply(ushort value, ushort alpha)
        => alpha == 0 ? (ushort)0 : (ushort)Math.Min(ushort.MaxValue, (((uint)value * ushort.MaxValue) + (uint)(alpha / 2)) / alpha);
}
