using System;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Memory;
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
        var image = new Image<TPixel>(configuration, buffer.Width, buffer.Height, expectedFormat);
        try
        {
            switch (buffer.Layout)
            {
                case RawPixelLayout.Rgba8888:
                    CopyRows<Rgba32, TPixel>(configuration, buffer, image, FixAlpha);
                    break;
                case RawPixelLayout.Bgra8888:
                    CopyRows<Bgra32, TPixel>(configuration, buffer, image, FixAlpha);
                    break;
                case RawPixelLayout.Rgba16161616:
                    CopyRows<Rgba64, TPixel>(configuration, buffer, image, FixAlpha);
                    break;
                default:
                    CopyRows<RgbaVector, TPixel>(configuration, buffer, image, FixAlpha);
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

    private static void CopyRows<TSource, TPixel>(
        Configuration configuration,
        RawPixelBuffer buffer,
        Image<TPixel> image,
        RowAlphaFix<TSource> fixAlpha)
        where TSource : unmanaged, IPixel<TSource>
        where TPixel : unmanaged, IPixel<TPixel>
    {
        int width = buffer.Width;
        int packedRowBytes = width * buffer.BytesPerPixel;
        bool straight = buffer.Alpha == PixelAlphaRepresentation.Unassociated;
        TSource[] scratch = straight ? null : new TSource[width];
        Buffer2D<TPixel> destination = image.Frames.RootFrame.PixelBuffer;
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
