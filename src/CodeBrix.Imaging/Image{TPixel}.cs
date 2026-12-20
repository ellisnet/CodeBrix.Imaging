// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using CodeBrix.Imaging.Advanced;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.PixelFormats;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace CodeBrix.Imaging; //Was previously: namespace SixLabors.ImageSharp;

/// <summary>
/// Encapsulates an image, which consists of the pixel data for a graphics image and its attributes.
/// For generic <see cref="Image{TPixel}"/>-s the pixel type is known at compile time.
/// </summary>
/// <typeparam name="TPixel">The pixel format.</typeparam>
public sealed class Image<TPixel> : Image
    where TPixel : unmanaged, IPixel<TPixel>
{
    private readonly ImageFrameCollection<TPixel> frames;

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// with the height and the width of the image.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="expectedFormat">The expected format of the image.</param>
    public Image(Configuration configuration, int width, int height, IImageFormat expectedFormat = null)
        : this(configuration, width, height, new ImageMetadata(expectedFormat))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// with the height and the width of the image.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="backgroundColor">The color to initialize the pixels with.</param>
    /// <param name="expectedFormat">The expected format of the image.</param>
    public Image(Configuration configuration, int width, int height, TPixel backgroundColor, IImageFormat expectedFormat = null)
        : this(configuration, width, height, backgroundColor, new ImageMetadata(expectedFormat))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// with the height and the width of the image.
    /// </summary>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="backgroundColor">The color to initialize the pixels with.</param>
    /// <param name="expectedFormat">The expected format of the image.</param>
    public Image(int width, int height, TPixel backgroundColor, IImageFormat expectedFormat = null)
        : this(Configuration.Default, width, height, backgroundColor, new ImageMetadata(expectedFormat))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// with the height and the width of the image.
    /// </summary>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="expectedFormat">The expected format of the image.</param>
    public Image(int width, int height, IImageFormat expectedFormat = null)
        : this(Configuration.Default, width, height, expectedFormat)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// with the height and the width of the image.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="metadata">The image metadata.</param>
    internal Image(Configuration configuration, int width, int height, ImageMetadata metadata)
        : base(configuration, PixelTypeInfo.Create<TPixel>(), metadata, width, height)
    {
        this.frames = new ImageFrameCollection<TPixel>(this, width, height, default(TPixel));
    }

    /// <summary>
    /// Creates a one-frame image whose pixel memory is NOT initialized, for an import that overwrites every pixel
    /// before the image is handed to anyone. The size is validated before any memory is allocated, with the same
    /// checks and exceptions as the ordinary constructors; the pixels may hold whatever a previous user of pooled
    /// memory left in them, so a caller that fails before writing them all must dispose the image and rethrow.
    /// </summary>
    /// <param name="configuration">The configuration of the new image; not null.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="metadata">The image metadata.</param>
    /// <returns>The new image.</returns>
    internal static Image<TPixel> CreateForFullOverwrite(Configuration configuration, int width, int height, ImageMetadata metadata)
    {
        ImageFrame<TPixel>.GuardSize(width, height);

        Buffer2D<TPixel> pixels = configuration.MemoryAllocator.Allocate2D<TPixel>(
            width,
            height,
            configuration.PreferContiguousImageBuffers,
            AllocationOptions.None);
        try
        {
            return new Image<TPixel>(configuration, pixels.FastMemoryGroup, width, height, metadata);
        }
        catch
        {
            pixels.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// wrapping an external <see cref="Buffer2D{TPixel}"/> pixel bufferx.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="pixelBuffer">Pixel buffer.</param>
    /// <param name="metadata">The image metadata.</param>
    internal Image(
        Configuration configuration,
        Buffer2D<TPixel> pixelBuffer,
        ImageMetadata metadata)
        : this(configuration, pixelBuffer.FastMemoryGroup, pixelBuffer.Width, pixelBuffer.Height, metadata)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// wrapping an external <see cref="MemoryGroup{T}"/>.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="memoryGroup">The memory source.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="metadata">The image metadata.</param>
    internal Image(
        Configuration configuration,
        MemoryGroup<TPixel> memoryGroup,
        int width,
        int height,
        ImageMetadata metadata)
        : base(configuration, PixelTypeInfo.Create<TPixel>(), metadata, width, height)
    {
        this.frames = new ImageFrameCollection<TPixel>(this, width, height, memoryGroup);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}"/> class
    /// with the height and the width of the image.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="backgroundColor">The color to initialize the pixels with.</param>
    /// <param name="metadata">The image metadata.</param>
    internal Image(
        Configuration configuration,
        int width,
        int height,
        TPixel backgroundColor,
        ImageMetadata metadata)
        : base(configuration, PixelTypeInfo.Create<TPixel>(), metadata, width, height)
    {
        this.frames = new ImageFrameCollection<TPixel>(this, width, height, backgroundColor);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image{TPixel}" /> class
    /// with the height and the width of the image.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="metadata">The images metadata.</param>
    /// <param name="frames">The frames that will be owned by this image instance.</param>
    internal Image(
        Configuration configuration, 
        ImageMetadata metadata, 
        IEnumerable<ImageFrame<TPixel>> frames)
        : base(configuration, PixelTypeInfo.Create<TPixel>(), metadata, ValidateFramesAndGetSize(frames))
    {
        this.frames = new ImageFrameCollection<TPixel>(this, frames);
    }

    /// <inheritdoc />
    protected override ImageFrameCollection NonGenericFrameCollection => this.Frames;

    /// <summary>
    /// Gets the collection of image frames.
    /// </summary>
    public new ImageFrameCollection<TPixel> Frames
    {
        get
        {
            this.EnsureNotDisposed();
            return this.frames;
        }
    }

    /// <summary>
    /// Gets the root frame.
    /// </summary>
    private IPixelSource<TPixel> PixelSourceUnsafe => this.frames.RootFrameUnsafe;

    /// <summary>
    /// Gets or sets the pixel at the specified position.
    /// </summary>
    /// <param name="x">The x-coordinate of the pixel. Must be greater than or equal to zero and less than the width of the image.</param>
    /// <param name="y">The y-coordinate of the pixel. Must be greater than or equal to zero and less than the height of the image.</param>
    /// <returns>The <see typeparam="TPixel"/> at the specified position.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the provided (x,y) coordinates are outside the image boundary.</exception>
    public TPixel this[int x, int y]
    {
        [MethodImpl(InliningOptions.ShortMethod)]
        get
        {
            this.EnsureNotDisposed();

            this.VerifyCoords(x, y);
            return this.PixelSourceUnsafe.PixelBuffer.GetElementUnsafe(x, y);
        }

        [MethodImpl(InliningOptions.ShortMethod)]
        set
        {
            this.EnsureNotDisposed();

            this.VerifyCoords(x, y);
            this.PixelSourceUnsafe.PixelBuffer.GetElementUnsafe(x, y) = value;
        }
    }

    /// <summary>
    /// Execute <paramref name="processPixels"/> to process image pixels in a safe and efficient manner.
    /// </summary>
    /// <param name="processPixels">The <see cref="PixelAccessorAction{TPixel}"/> defining the pixel operations.</param>
    public void ProcessPixelRows(PixelAccessorAction<TPixel> processPixels)
    {
        Guard.NotNull(processPixels, nameof(processPixels));
        var buffer = this.Frames.RootFrame.PixelBuffer;
        buffer.FastMemoryGroup.IncreaseRefCounts();

        try
        {
            var accessor = new PixelAccessor<TPixel>(buffer);
            processPixels(accessor);
        }
        finally
        {
            buffer.FastMemoryGroup.DecreaseRefCounts();
        }
    }

    /// <summary>
    /// Execute <paramref name="processPixels"/> to process pixels of multiple images in a safe and efficient manner.
    /// </summary>
    /// <param name="image2">The second image.</param>
    /// <param name="processPixels">The <see cref="PixelAccessorAction{TPixel, TPixel2}"/> defining the pixel operations.</param>
    /// <typeparam name="TPixel2">The pixel type of the second image.</typeparam>
    public void ProcessPixelRows<TPixel2>(
        Image<TPixel2> image2,
        PixelAccessorAction<TPixel, TPixel2> processPixels)
        where TPixel2 : unmanaged, IPixel<TPixel2>
    {
        Guard.NotNull(image2, nameof(image2));
        Guard.NotNull(processPixels, nameof(processPixels));

        var buffer1 = this.Frames.RootFrame.PixelBuffer;
        var buffer2 = image2.Frames.RootFrame.PixelBuffer;

        buffer1.FastMemoryGroup.IncreaseRefCounts();
        buffer2.FastMemoryGroup.IncreaseRefCounts();

        try
        {
            var accessor1 = new PixelAccessor<TPixel>(buffer1);
            var accessor2 = new PixelAccessor<TPixel2>(buffer2);
            processPixels(accessor1, accessor2);
        }
        finally
        {
            buffer2.FastMemoryGroup.DecreaseRefCounts();
            buffer1.FastMemoryGroup.DecreaseRefCounts();
        }
    }

    /// <summary>
    /// Execute <paramref name="processPixels"/> to process pixels of multiple images in a safe and efficient manner.
    /// </summary>
    /// <param name="image2">The second image.</param>
    /// <param name="image3">The third image.</param>
    /// <param name="processPixels">The <see cref="PixelAccessorAction{TPixel, TPixel2, TPixel3}"/> defining the pixel operations.</param>
    /// <typeparam name="TPixel2">The pixel type of the second image.</typeparam>
    /// <typeparam name="TPixel3">The pixel type of the third image.</typeparam>
    public void ProcessPixelRows<TPixel2, TPixel3>(
        Image<TPixel2> image2,
        Image<TPixel3> image3,
        PixelAccessorAction<TPixel, TPixel2, TPixel3> processPixels)
        where TPixel2 : unmanaged, IPixel<TPixel2>
        where TPixel3 : unmanaged, IPixel<TPixel3>
    {
        Guard.NotNull(image2, nameof(image2));
        Guard.NotNull(image3, nameof(image3));
        Guard.NotNull(processPixels, nameof(processPixels));

        var buffer1 = this.Frames.RootFrame.PixelBuffer;
        var buffer2 = image2.Frames.RootFrame.PixelBuffer;
        var buffer3 = image3.Frames.RootFrame.PixelBuffer;

        buffer1.FastMemoryGroup.IncreaseRefCounts();
        buffer2.FastMemoryGroup.IncreaseRefCounts();
        buffer3.FastMemoryGroup.IncreaseRefCounts();

        try
        {
            var accessor1 = new PixelAccessor<TPixel>(buffer1);
            var accessor2 = new PixelAccessor<TPixel2>(buffer2);
            var accessor3 = new PixelAccessor<TPixel3>(buffer3);
            processPixels(accessor1, accessor2, accessor3);
        }
        finally
        {
            buffer3.FastMemoryGroup.DecreaseRefCounts();
            buffer2.FastMemoryGroup.DecreaseRefCounts();
            buffer1.FastMemoryGroup.DecreaseRefCounts();
        }
    }

    /// <summary>
    /// Copy image pixels to <paramref name="destination"/>.
    /// </summary>
    /// <param name="destination">The <see cref="Span{TPixel}"/> to copy image pixels to.</param>
    public void CopyPixelDataTo(Span<TPixel> destination) => this.GetPixelMemoryGroup().CopyTo(destination);

    /// <summary>
    /// Copy image pixels to <paramref name="destination"/>.
    /// </summary>
    /// <param name="destination">The <see cref="Span{T}"/> of <see cref="byte"/> to copy image pixels to.</param>
    public void CopyPixelDataTo(Span<byte> destination) => this.GetPixelMemoryGroup().CopyTo(MemoryMarshal.Cast<byte, TPixel>(destination));

    /// <summary>
    /// Gets the representation of the pixels as a <see cref="Memory{T}"/> in the source image's pixel format
    /// stored in row major order, if the backing buffer is contiguous.
    /// <para />
    /// To ensure the memory is contiguous, <see cref="Configuration.PreferContiguousImageBuffers"/> should be set
    /// to true, preferably on a non-global configuration instance (not <see cref="Configuration.Default"/>).
    /// <para />
    /// WARNING: Disposing or leaking the underlying image while still working with the <paramref name="memory"/>'s <see cref="Span{T}"/>
    /// might lead to memory corruption.
    /// </summary>
    /// <param name="memory">The <see cref="Memory{T}"/> referencing the image buffer.</param>
    /// <returns>The <see cref="bool"/> indicating the success.</returns>
    public bool DangerousTryGetSinglePixelMemory(out Memory<TPixel> memory)
    {
        var mg = this.GetPixelMemoryGroup();
        if (mg.Count > 1)
        {
            memory = default;
            return false;
        }

        memory = mg[0];
        return true;
    }

    /// <summary>
    /// Clones the current image
    /// </summary>
    /// <returns>Returns a new image with all the same metadata as the original.</returns>
    public Image<TPixel> Clone() => this.Clone(this.GetConfiguration());

    /// <summary>
    /// Clones the current image with the given configuration.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <returns>Returns a new <see cref="Image{TPixel}"/> with all the same pixel data as the original.</returns>
    public Image<TPixel> Clone(Configuration configuration)
    {
        this.EnsureNotDisposed();

        var clonedFrames = new ImageFrame<TPixel>[this.frames.Count];
        try
        {
            for (var i = 0; i < clonedFrames.Length; i++)
            {
                clonedFrames[i] = this.frames[i].Clone(configuration);
            }

            return new Image<TPixel>(configuration, this.Metadata.DeepClone(), clonedFrames);
        }
        catch
        {
            // Release the frames cloned so far (never the source's); the new image was not created
            DisposeFrames(clonedFrames);
            throw;
        }
    }

    /// <summary>
    /// Returns a copy of the image in the given pixel format.
    /// </summary>
    /// <typeparam name="TPixel2">The pixel format.</typeparam>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <returns>The <see cref="Image{TPixel2}"/>.</returns>
    public override Image<TPixel2> CloneAs<TPixel2>(Configuration configuration)
    {
        this.EnsureNotDisposed();

        var clonedFrames = new ImageFrame<TPixel2>[this.frames.Count];
        try
        {
            for (var i = 0; i < clonedFrames.Length; i++)
            {
                clonedFrames[i] = this.frames[i].CloneAs<TPixel2>(configuration);
            }

            return new Image<TPixel2>(configuration, this.Metadata.DeepClone(), clonedFrames);
        }
        catch
        {
            // Release the frames cloned so far (never the source's); the new image was not created
            DisposeFrames(clonedFrames);
            throw;
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            this.frames.Dispose();
        }
    }

    /// <inheritdoc/>
    public override string ToString() => $"Image<{typeof(TPixel).Name}>: {this.Width}x{this.Height}";

    /// <inheritdoc />
    internal override void Accept(IImageVisitor visitor)
    {
        this.EnsureNotDisposed();

        visitor.Visit(this);
    }

    /// <inheritdoc />
    internal override Task AcceptAsync(IImageVisitorAsync visitor, CancellationToken cancellationToken)
    {
        this.EnsureNotDisposed();

        return visitor.VisitAsync(this, cancellationToken);
    }

    /// <summary>
    /// Switches the buffers used by the image and the pixelSource meaning that the Image will "own" the buffer from the pixelSource and the pixelSource will now own the Images buffer.
    /// </summary>
    /// <param name="pixelSource">The pixel source.</param>
    internal void SwapOrCopyPixelsBuffersFrom(Image<TPixel> pixelSource)
    {
        Guard.NotNull(pixelSource, nameof(pixelSource));

        this.EnsureNotDisposed();

        var sourceFrames = pixelSource.Frames;
        for (var i = 0; i < this.frames.Count; i++)
        {
            this.frames[i].SwapOrCopyPixelsBufferFrom(sourceFrames[i]);
        }

        this.UpdateSize(pixelSource.Size());
    }

    //Disposes every frame created so far; the slots after a failure are still null
    private static void DisposeFrames<TFramePixel>(ImageFrame<TFramePixel>[] frames)
        where TFramePixel : unmanaged, IPixel<TFramePixel>
    {
        foreach (ImageFrame<TFramePixel> frame in frames)
        {
            frame?.Dispose();
        }
    }

    private static Size ValidateFramesAndGetSize(IEnumerable<ImageFrame<TPixel>> frames)
    {
        Guard.NotNull(frames, nameof(frames));

        var rootFrame = frames.FirstOrDefault();

        if (rootFrame == null)
        {
            throw new ArgumentException("Must not be empty.", nameof(frames));
        }

        var rootSize = rootFrame.Size();

        if (frames.Any(f => f.Size() != rootSize))
        {
            throw new ArgumentException("The provided frames must be of the same size.", nameof(frames));
        }

        return rootSize;
    }

    [MethodImpl(InliningOptions.ShortMethod)]
    private void VerifyCoords(int x, int y)
    {
        if ((uint)x >= (uint)this.Width)
        {
            ThrowArgumentOutOfRangeException(nameof(x));
        }

        if ((uint)y >= (uint)this.Height)
        {
            ThrowArgumentOutOfRangeException(nameof(y));
        }
    }

    [MethodImpl(InliningOptions.ColdPath)]
    private static void ThrowArgumentOutOfRangeException(string paramName)
    {
        throw new ArgumentOutOfRangeException(paramName);
    }
}