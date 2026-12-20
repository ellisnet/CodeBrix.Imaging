using System;
using System.IO;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.PixelFormats.Utils;

namespace CodeBrix.Imaging;

/// <content>
/// Adds the hand-over of pixels to and from native graphics libraries through <see cref="RawPixelBuffer"/>.
/// </content>
public abstract partial class Image
{
    /// <summary>
    /// Copies the first frame into a new <see cref="RawPixelBuffer"/>: tightly packed rows, straight alpha, the
    /// requested layout, and the image's ICC profile when it has one (otherwise the frame's, which is where the TIFF
    /// decoder puts an embedded profile). Any pixel type converts to any layout.
    /// </summary>
    /// <param name="layout">The layout of the buffer; <see cref="RawPixelLayout.Rgba8888"/> unless more than 8 bits
    /// per channel must be kept.</param>
    /// <returns>A new buffer that owns its own copy of the pixels.</returns>
    /// <exception cref="ObjectDisposedException">The image has been disposed.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="layout"/> is not a defined value.</exception>
    /// <exception cref="InvalidOperationException">The image is too large for one array in that layout.</exception>
    public RawPixelBuffer ToRawPixelBuffer(RawPixelLayout layout = RawPixelLayout.Rgba8888)
        => this.ToRawPixelBuffer(0, layout);

    /// <summary>
    /// Copies one frame of the image (for example one frame of an animation) into a new <see cref="RawPixelBuffer"/>:
    /// tightly packed rows, straight alpha, the requested layout, and the image's ICC profile when it has one
    /// (otherwise that frame's, which is where the TIFF decoder puts an embedded profile).
    /// </summary>
    /// <param name="frameIndex">The index of the frame in <see cref="Frames"/>; 0 is the first frame.</param>
    /// <param name="layout">The layout of the buffer.</param>
    /// <returns>A new buffer that owns its own copy of the pixels.</returns>
    /// <exception cref="ObjectDisposedException">The image has been disposed.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="frameIndex"/> is not the index of a frame, or
    /// <paramref name="layout"/> is not a defined value.</exception>
    /// <exception cref="InvalidOperationException">The image is too large for one array in that layout.</exception>
    public RawPixelBuffer ToRawPixelBuffer(int frameIndex, RawPixelLayout layout = RawPixelLayout.Rgba8888)
    {
        this.EnsureNotDisposed();
        Guard.MustBeBetweenOrEqualTo(frameIndex, 0, this.Frames.Count - 1, nameof(frameIndex));
        RawPixelBuffer.GetBytesPerPixel(layout);

        ImageFrame frame = this.Frames[frameIndex];
        byte[] iccProfile = (this.Metadata.IccProfile ?? frame.Metadata.IccProfile)?.ToByteArray();
        return RawPixelConverter.FromFrame(frame, layout, iccProfile);
    }

    /// <summary>
    /// Decodes an image file in any supported format straight into a <see cref="RawPixelBuffer"/> of its first frame.
    /// </summary>
    /// <param name="path">The file path of the image.</param>
    /// <param name="layout">The layout of the buffer. For <see cref="RawPixelLayout.Rgba16161616"/> and
    /// <see cref="RawPixelLayout.RgbaF32"/> the image is decoded at 16-bit or float precision, so no sample bits the
    /// file holds are lost.</param>
    /// <returns>A new buffer with tightly packed rows, straight alpha and the file's ICC profile, if any.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="layout"/> is not a defined value.</exception>
    /// <exception cref="UnknownImageFormatException">The file is not in a supported format.</exception>
    /// <exception cref="InvalidImageContentException">The file content is invalid.</exception>
    public static RawPixelBuffer LoadRawPixelBuffer(string path, RawPixelLayout layout = RawPixelLayout.Rgba8888)
        => LoadRawPixelBuffer(Configuration.Default, path, layout);

    /// <summary>
    /// Decodes an image file in any supported format straight into a <see cref="RawPixelBuffer"/> of its first frame.
    /// </summary>
    /// <param name="configuration">The configuration that supplies the decoders and memory allocator.</param>
    /// <param name="path">The file path of the image.</param>
    /// <param name="layout">The layout of the buffer. For <see cref="RawPixelLayout.Rgba16161616"/> and
    /// <see cref="RawPixelLayout.RgbaF32"/> the image is decoded at 16-bit or float precision, so no sample bits the
    /// file holds are lost.</param>
    /// <returns>A new buffer with tightly packed rows, straight alpha and the file's ICC profile, if any.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="configuration"/> or <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="layout"/> is not a defined value.</exception>
    /// <exception cref="UnknownImageFormatException">The file is not in a supported format.</exception>
    /// <exception cref="InvalidImageContentException">The file content is invalid.</exception>
    public static RawPixelBuffer LoadRawPixelBuffer(Configuration configuration, string path, RawPixelLayout layout = RawPixelLayout.Rgba8888)
    {
        RawPixelBuffer.GetBytesPerPixel(layout);
        using Image image = layout switch
        {
            //Decode at high precision, so formats whose default decode is 8-bit (JPEG XL, TIFF, PBM) keep every bit
            RawPixelLayout.Rgba16161616 => Load<Rgba64>(configuration, path),
            RawPixelLayout.RgbaF32 => Load<RgbaVector>(configuration, path),
            _ => Load(configuration, path),
        };
        return image.ToRawPixelBuffer(layout);
    }

    /// <summary>
    /// Decodes an image stream in any supported format straight into a <see cref="RawPixelBuffer"/> of its first frame.
    /// </summary>
    /// <param name="stream">The stream holding the encoded image; read from its current position.</param>
    /// <param name="layout">The layout of the buffer. For <see cref="RawPixelLayout.Rgba16161616"/> and
    /// <see cref="RawPixelLayout.RgbaF32"/> the image is decoded at 16-bit or float precision, so no sample bits the
    /// file holds are lost.</param>
    /// <returns>A new buffer with tightly packed rows, straight alpha and the image's ICC profile, if any.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="layout"/> is not a defined value.</exception>
    /// <exception cref="UnknownImageFormatException">The stream is not in a supported format.</exception>
    /// <exception cref="InvalidImageContentException">The stream content is invalid.</exception>
    public static RawPixelBuffer LoadRawPixelBuffer(Stream stream, RawPixelLayout layout = RawPixelLayout.Rgba8888)
        => LoadRawPixelBuffer(Configuration.Default, stream, layout);

    /// <summary>
    /// Decodes an image stream in any supported format straight into a <see cref="RawPixelBuffer"/> of its first frame.
    /// </summary>
    /// <param name="configuration">The configuration that supplies the decoders and memory allocator.</param>
    /// <param name="stream">The stream holding the encoded image; read from its current position.</param>
    /// <param name="layout">The layout of the buffer. For <see cref="RawPixelLayout.Rgba16161616"/> and
    /// <see cref="RawPixelLayout.RgbaF32"/> the image is decoded at 16-bit or float precision, so no sample bits the
    /// file holds are lost.</param>
    /// <returns>A new buffer with tightly packed rows, straight alpha and the image's ICC profile, if any.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="configuration"/> or <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="layout"/> is not a defined value.</exception>
    /// <exception cref="UnknownImageFormatException">The stream is not in a supported format.</exception>
    /// <exception cref="InvalidImageContentException">The stream content is invalid.</exception>
    public static RawPixelBuffer LoadRawPixelBuffer(Configuration configuration, Stream stream, RawPixelLayout layout = RawPixelLayout.Rgba8888)
    {
        RawPixelBuffer.GetBytesPerPixel(layout);
        using Image image = layout switch
        {
            //Decode at high precision, so formats whose default decode is 8-bit (JPEG XL, TIFF, PBM) keep every bit
            RawPixelLayout.Rgba16161616 => Load<Rgba64>(configuration, stream),
            RawPixelLayout.RgbaF32 => Load<RgbaVector>(configuration, stream),
            _ => Load(configuration, stream),
        };
        return image.ToRawPixelBuffer(layout);
    }

    /// <summary>
    /// Creates an image from a <see cref="RawPixelBuffer"/>, for example pixels read back from a native graphics
    /// library. Padded rows, premultiplied alpha and opaque (alpha-less) buffers are all handled; the pixels are
    /// converted to straight alpha and to <typeparamref name="TPixel"/>, and the buffer's ICC profile, if any, becomes
    /// the image's.
    /// </summary>
    /// <param name="buffer">The pixels to copy.</param>
    /// <param name="expectedFormat">The format to record in the image's metadata, or <c>null</c>.</param>
    /// <typeparam name="TPixel">The pixel format of the new image.</typeparam>
    /// <returns>A new <see cref="Image{TPixel}"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="buffer"/> is null.</exception>
    public static Image<TPixel> LoadPixelData<TPixel>(RawPixelBuffer buffer, IImageFormat expectedFormat = null)
        where TPixel : unmanaged, IPixel<TPixel>
        => LoadPixelData<TPixel>(Configuration.Default, buffer, expectedFormat);

    /// <summary>
    /// Creates an image from a <see cref="RawPixelBuffer"/>, for example pixels read back from a native graphics
    /// library. Padded rows, premultiplied alpha and opaque (alpha-less) buffers are all handled; the pixels are
    /// converted to straight alpha and to <typeparamref name="TPixel"/>, and the buffer's ICC profile, if any, becomes
    /// the image's.
    /// </summary>
    /// <param name="configuration">The configuration of the new image.</param>
    /// <param name="buffer">The pixels to copy.</param>
    /// <param name="expectedFormat">The format to record in the image's metadata, or <c>null</c>.</param>
    /// <typeparam name="TPixel">The pixel format of the new image.</typeparam>
    /// <returns>A new <see cref="Image{TPixel}"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="configuration"/> or <paramref name="buffer"/> is null.</exception>
    public static Image<TPixel> LoadPixelData<TPixel>(Configuration configuration, RawPixelBuffer buffer, IImageFormat expectedFormat = null)
        where TPixel : unmanaged, IPixel<TPixel>
    {
        Guard.NotNull(configuration, nameof(configuration));
        Guard.NotNull(buffer, nameof(buffer));
        return RawPixelConverter.ToImage<TPixel>(configuration, buffer, expectedFormat);
    }
}
