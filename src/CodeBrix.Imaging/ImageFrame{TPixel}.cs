// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CodeBrix.Imaging.Advanced;
using CodeBrix.Imaging.Memory;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging; //Was previously: namespace SixLabors.ImageSharp;

/// <summary>
/// Represents a pixel-specific image frame containing all pixel data and <see cref="ImageFrameMetadata"/>.
/// In case of animated formats like gif, it contains the single frame in a animation.
/// In all other cases it is the only frame of the image.
/// </summary>
/// <typeparam name="TPixel">The pixel format.</typeparam>
public sealed class ImageFrame<TPixel> : ImageFrame, IPixelSource<TPixel>
    where TPixel : unmanaged, IPixel<TPixel>
{
    /// <summary>
    /// The maximum allowable value for image width or height.
    /// This limit prevents integer overflow in area calculations (width * height)
    /// and guards against excessive memory allocation from unreasonable dimensions.
    /// </summary>
    internal const int MaxDimension = 65535;

    private bool isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class.
    /// </summary>
    /// <param name="configuration">The configuration which allows altering default behaviour or extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    internal ImageFrame(Configuration configuration, int width, int height)
        : this(configuration, width, height, new ImageFrameMetadata())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class.
    /// </summary>
    /// <param name="configuration">The configuration which allows altering default behaviour or extending the library.</param>
    /// <param name="size">The <see cref="Size"/> of the frame.</param>
    /// <param name="metadata">The metadata.</param>
    internal ImageFrame(Configuration configuration, Size size, ImageFrameMetadata metadata)
        : this(configuration, size.Width, size.Height, metadata)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class.
    /// </summary>
    /// <param name="configuration">The configuration which allows altering default behaviour or extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="metadata">The metadata.</param>
    internal ImageFrame(Configuration configuration, int width, int height, ImageFrameMetadata metadata)
        : this(configuration, width, height, metadata, AllocationOptions.Clean)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class, validating the size before any
    /// pixel memory is allocated.
    /// </summary>
    /// <param name="configuration">The configuration which allows altering default behaviour or extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="metadata">The metadata.</param>
    /// <param name="allocationOptions"><see cref="AllocationOptions.Clean"/> for zeroed pixels;
    /// <see cref="AllocationOptions.None"/> only when the caller overwrites every pixel before anyone can read the
    /// frame, because the memory may then hold whatever a previous user of pooled memory left in it.</param>
    internal ImageFrame(Configuration configuration, int width, int height, ImageFrameMetadata metadata, AllocationOptions allocationOptions)
        : base(configuration, width, height, metadata)
    {
        GuardSize(width, height);

        this.PixelBuffer = this.GetConfiguration().MemoryAllocator.Allocate2D<TPixel>(
            width,
            height,
            configuration.PreferContiguousImageBuffers,
            allocationOptions);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class.
    /// </summary>
    /// <param name="configuration">The configuration which allows altering default behaviour or extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="backgroundColor">The color to clear the image with.</param>
    internal ImageFrame(Configuration configuration, int width, int height, TPixel backgroundColor)
        : this(configuration, width, height, backgroundColor, new ImageFrameMetadata())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class.
    /// </summary>
    /// <param name="configuration">The configuration which allows altering default behaviour or extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="backgroundColor">The color to clear the image with.</param>
    /// <param name="metadata">The metadata.</param>
    internal ImageFrame(Configuration configuration, int width, int height, TPixel backgroundColor, ImageFrameMetadata metadata)
        : base(configuration, width, height, metadata)
    {
        Guard.MustBeGreaterThan(width, 0, nameof(width));
        Guard.MustBeGreaterThan(height, 0, nameof(height));
        Guard.MustBeLessThanOrEqualTo(width, MaxDimension, nameof(width));
        Guard.MustBeLessThanOrEqualTo(height, MaxDimension, nameof(height));

        this.PixelBuffer = this.GetConfiguration().MemoryAllocator.Allocate2D<TPixel>(
            width,
            height,
            configuration.PreferContiguousImageBuffers);
        this.Clear(backgroundColor);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class wrapping an existing buffer.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="memorySource">The memory source.</param>
    internal ImageFrame(Configuration configuration, int width, int height, MemoryGroup<TPixel> memorySource)
        : this(configuration, width, height, memorySource, new ImageFrameMetadata())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class wrapping an existing buffer.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <param name="width">The width of the image in pixels.</param>
    /// <param name="height">The height of the image in pixels.</param>
    /// <param name="memorySource">The memory source.</param>
    /// <param name="metadata">The metadata.</param>
    internal ImageFrame(Configuration configuration, int width, int height, MemoryGroup<TPixel> memorySource, ImageFrameMetadata metadata)
        : base(configuration, width, height, metadata)
    {
        Guard.MustBeGreaterThan(width, 0, nameof(width));
        Guard.MustBeGreaterThan(height, 0, nameof(height));
        Guard.MustBeLessThanOrEqualTo(width, MaxDimension, nameof(width));
        Guard.MustBeLessThanOrEqualTo(height, MaxDimension, nameof(height));

        this.PixelBuffer = new Buffer2D<TPixel>(memorySource, width, height);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageFrame{TPixel}" /> class.
    /// </summary>
    /// <param name="configuration">The configuration which allows altering default behaviour or extending the library.</param>
    /// <param name="source">The source.</param>
    internal ImageFrame(Configuration configuration, ImageFrame<TPixel> source)
        : base(configuration, source.Width, source.Height, source.Metadata.DeepClone())
    {
        Guard.NotNull(configuration, nameof(configuration));
        Guard.NotNull(source, nameof(source));

        this.PixelBuffer = this.GetConfiguration().MemoryAllocator.Allocate2D<TPixel>(
            source.PixelBuffer.Width,
            source.PixelBuffer.Height,
            configuration.PreferContiguousImageBuffers);
        try
        {
            source.PixelBuffer.FastMemoryGroup.CopyTo(this.PixelBuffer.FastMemoryGroup);
        }
        catch
        {
            // The new frame is never handed out, so release its memory here
            this.PixelBuffer.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    public Buffer2D<TPixel> PixelBuffer { get; private set; }

    /// <summary>
    /// Throws when a frame of the given size cannot exist: each side must be from 1 to <see cref="MaxDimension"/>.
    /// The checks and exceptions are the ones every frame constructor applies.
    /// </summary>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    internal static void GuardSize(int width, int height)
    {
        Guard.MustBeGreaterThan(width, 0, nameof(width));
        Guard.MustBeGreaterThan(height, 0, nameof(height));
        Guard.MustBeLessThanOrEqualTo(width, MaxDimension, nameof(width));
        Guard.MustBeLessThanOrEqualTo(height, MaxDimension, nameof(height));
    }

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
            this.VerifyCoords(x, y);
            return this.PixelBuffer.GetElementUnsafe(x, y);
        }

        [MethodImpl(InliningOptions.ShortMethod)]
        set
        {
            this.VerifyCoords(x, y);
            this.PixelBuffer.GetElementUnsafe(x, y) = value;
        }
    }

    /// <summary>
    /// Execute <paramref name="processPixels"/> to process image pixels in a safe and efficient manner.
    /// </summary>
    /// <param name="processPixels">The <see cref="PixelAccessorAction{TPixel}"/> defining the pixel operations.</param>
    public void ProcessPixelRows(PixelAccessorAction<TPixel> processPixels)
    {
        Guard.NotNull(processPixels, nameof(processPixels));

        this.PixelBuffer.FastMemoryGroup.IncreaseRefCounts();

        try
        {
            var accessor = new PixelAccessor<TPixel>(this.PixelBuffer);
            processPixels(accessor);
        }
        finally
        {
            this.PixelBuffer.FastMemoryGroup.DecreaseRefCounts();
        }
    }

    /// <summary>
    /// Execute <paramref name="processPixels"/> to process pixels of multiple image frames in a safe and efficient manner.
    /// </summary>
    /// <param name="frame2">The second image frame.</param>
    /// <param name="processPixels">The <see cref="PixelAccessorAction{TPixel, TPixel2}"/> defining the pixel operations.</param>
    /// <typeparam name="TPixel2">The pixel type of the second image frame.</typeparam>
    public void ProcessPixelRows<TPixel2>(
        ImageFrame<TPixel2> frame2,
        PixelAccessorAction<TPixel, TPixel2> processPixels)
        where TPixel2 : unmanaged, IPixel<TPixel2>
    {
        Guard.NotNull(frame2, nameof(frame2));
        Guard.NotNull(processPixels, nameof(processPixels));

        this.PixelBuffer.FastMemoryGroup.IncreaseRefCounts();
        frame2.PixelBuffer.FastMemoryGroup.IncreaseRefCounts();

        try
        {
            var accessor1 = new PixelAccessor<TPixel>(this.PixelBuffer);
            var accessor2 = new PixelAccessor<TPixel2>(frame2.PixelBuffer);
            processPixels(accessor1, accessor2);
        }
        finally
        {
            frame2.PixelBuffer.FastMemoryGroup.DecreaseRefCounts();
            this.PixelBuffer.FastMemoryGroup.DecreaseRefCounts();
        }
    }

    /// <summary>
    /// Execute <paramref name="processPixels"/> to process pixels of multiple image frames in a safe and efficient manner.
    /// </summary>
    /// <param name="frame2">The second image frame.</param>
    /// <param name="frame3">The third image frame.</param>
    /// <param name="processPixels">The <see cref="PixelAccessorAction{TPixel, TPixel2, TPixel3}"/> defining the pixel operations.</param>
    /// <typeparam name="TPixel2">The pixel type of the second image frame.</typeparam>
    /// <typeparam name="TPixel3">The pixel type of the third image frame.</typeparam>
    public void ProcessPixelRows<TPixel2, TPixel3>(
        ImageFrame<TPixel2> frame2,
        ImageFrame<TPixel3> frame3,
        PixelAccessorAction<TPixel, TPixel2, TPixel3> processPixels)
        where TPixel2 : unmanaged, IPixel<TPixel2>
        where TPixel3 : unmanaged, IPixel<TPixel3>
    {
        Guard.NotNull(frame2, nameof(frame2));
        Guard.NotNull(frame3, nameof(frame3));
        Guard.NotNull(processPixels, nameof(processPixels));

        this.PixelBuffer.FastMemoryGroup.IncreaseRefCounts();
        frame2.PixelBuffer.FastMemoryGroup.IncreaseRefCounts();
        frame3.PixelBuffer.FastMemoryGroup.IncreaseRefCounts();

        try
        {
            var accessor1 = new PixelAccessor<TPixel>(this.PixelBuffer);
            var accessor2 = new PixelAccessor<TPixel2>(frame2.PixelBuffer);
            var accessor3 = new PixelAccessor<TPixel3>(frame3.PixelBuffer);
            processPixels(accessor1, accessor2, accessor3);
        }
        finally
        {
            frame3.PixelBuffer.FastMemoryGroup.DecreaseRefCounts();
            frame2.PixelBuffer.FastMemoryGroup.DecreaseRefCounts();
            this.PixelBuffer.FastMemoryGroup.DecreaseRefCounts();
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
    /// Gets a reference to the pixel at the specified position.
    /// </summary>
    /// <param name="x">The x-coordinate of the pixel. Must be greater than or equal to zero and less than the width of the image.</param>
    /// <param name="y">The y-coordinate of the pixel. Must be greater than or equal to zero and less than the height of the image.</param>
    /// <returns>The <see typeparam="TPixel"/> at the specified position.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal ref TPixel GetPixelReference(int x, int y) => ref this.PixelBuffer[x, y];

    /// <summary>
    /// Copies the pixels to a <see cref="Buffer2D{TPixel}"/> of the same size.
    /// </summary>
    /// <param name="target">The target pixel buffer accessor.</param>
    internal void CopyTo(Buffer2D<TPixel> target)
    {
        if (this.Size() != target.Size())
        {
            throw new ArgumentException("ImageFrame<TPixel>.CopyTo(): target must be of the same size!", nameof(target));
        }

        this.PixelBuffer.FastMemoryGroup.CopyTo(target.FastMemoryGroup);
    }

    /// <summary>
    /// Switches the buffers used by the image and the pixelSource meaning that the Image will "own" the buffer from the pixelSource and the pixelSource will now own the Images buffer.
    /// </summary>
    /// <param name="pixelSource">The pixel source.</param>
    internal void SwapOrCopyPixelsBufferFrom(ImageFrame<TPixel> pixelSource)
    {
        Guard.NotNull(pixelSource, nameof(pixelSource));

        Buffer2D<TPixel>.SwapOrCopyContent(this.PixelBuffer, pixelSource.PixelBuffer);
        this.UpdateSize(this.PixelBuffer.Size());
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (this.isDisposed)
        {
            return;
        }

        if (disposing)
        {
            this.PixelBuffer?.Dispose();
            this.PixelBuffer = null;
        }

        this.isDisposed = true;
    }

    internal override void CopyPixelsTo<TDestinationPixel>(MemoryGroup<TDestinationPixel> destination)
    {
        if (typeof(TPixel) == typeof(TDestinationPixel))
        {
            this.PixelBuffer.FastMemoryGroup.TransformTo(destination, (s, d) =>
            {
                var d1 = MemoryMarshal.Cast<TDestinationPixel, TPixel>(d);
                s.CopyTo(d1);
            });
            return;
        }

        this.PixelBuffer.FastMemoryGroup.TransformTo(destination, (s, d)
            => PixelOperations<TPixel>.Instance.To(this.GetConfiguration(), s, d));
    }

    /// <inheritdoc/>
    public override string ToString() => $"ImageFrame<{typeof(TPixel).Name}>({this.Width}x{this.Height})";

    /// <summary>
    /// Clones the current instance.
    /// </summary>
    /// <returns>The <see cref="ImageFrame{TPixel}"/></returns>
    internal ImageFrame<TPixel> Clone() => this.Clone(this.GetConfiguration());

    /// <summary>
    /// Clones the current instance.
    /// </summary>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <returns>The <see cref="ImageFrame{TPixel}"/></returns>
    internal ImageFrame<TPixel> Clone(Configuration configuration) => new ImageFrame<TPixel>(configuration, this);

    /// <summary>
    /// Returns a copy of the image frame in the given pixel format.
    /// </summary>
    /// <typeparam name="TPixel2">The pixel format.</typeparam>
    /// <returns>The <see cref="ImageFrame{TPixel2}"/></returns>
    internal ImageFrame<TPixel2> CloneAs<TPixel2>()
        where TPixel2 : unmanaged, IPixel<TPixel2> => this.CloneAs<TPixel2>(this.GetConfiguration());

    /// <summary>
    /// Returns a copy of the image frame in the given pixel format.
    /// </summary>
    /// <typeparam name="TPixel2">The pixel format.</typeparam>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <returns>The <see cref="ImageFrame{TPixel2}"/></returns>
    internal ImageFrame<TPixel2> CloneAs<TPixel2>(Configuration configuration)
        where TPixel2 : unmanaged, IPixel<TPixel2>
    {
        if (typeof(TPixel2) == typeof(TPixel))
        {
            return this.Clone(configuration) as ImageFrame<TPixel2>;
        }

        var target = new ImageFrame<TPixel2>(configuration, this.Width, this.Height, this.Metadata.DeepClone());
        try
        {
            var operation = new RowIntervalOperation<TPixel2>(this.PixelBuffer, target.PixelBuffer, configuration);

            ParallelRowIterator.IterateRowIntervals(
                configuration,
                this.Bounds(),
                in operation);
        }
        catch
        {
            target.Dispose();
            throw;
        }

        return target;
    }

    /// <summary>
    /// Clears the bitmap.
    /// </summary>
    /// <param name="value">The value to initialize the bitmap with.</param>
    internal void Clear(TPixel value)
    {
        var group = this.PixelBuffer.FastMemoryGroup;

        if (value.Equals(default))
        {
            group.Clear();
        }
        else
        {
            group.Fill(value);
        }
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

    /// <summary>
    /// A <see langword="struct"/> implementing the clone logic for <see cref="ImageFrame{TPixel}"/>.
    /// </summary>
    private readonly struct RowIntervalOperation<TPixel2> : IRowIntervalOperation
        where TPixel2 : unmanaged, IPixel<TPixel2>
    {
        private readonly Buffer2D<TPixel> source;
        private readonly Buffer2D<TPixel2> target;
        private readonly Configuration configuration;

        [MethodImpl(InliningOptions.ShortMethod)]
        public RowIntervalOperation(
            Buffer2D<TPixel> source,
            Buffer2D<TPixel2> target,
            Configuration configuration)
        {
            this.source = source;
            this.target = target;
            this.configuration = configuration;
        }

        /// <inheritdoc/>
        [MethodImpl(InliningOptions.ShortMethod)]
        public void Invoke(in RowInterval rows)
        {
            for (var y = rows.Min; y < rows.Max; y++)
            {
                var sourceRow = this.source.DangerousGetRowSpan(y);
                var targetRow = this.target.DangerousGetRowSpan(y);
                PixelOperations<TPixel>.Instance.To(this.configuration, sourceRow, targetRow);
            }
        }
    }
}