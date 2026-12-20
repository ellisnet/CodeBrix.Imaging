// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Imaging.Advanced;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Metadata;
using CodeBrix.Imaging.PixelFormats;

namespace CodeBrix.Imaging; //Was previously: namespace SixLabors.ImageSharp;

/// <summary>
/// Encapsulates an image, which consists of the pixel data for a graphics image and its attributes.
/// For the non-generic <see cref="Image"/> type, the pixel type is only known at runtime.
/// <see cref="Image"/> is always implemented by a pixel-specific <see cref="Image{TPixel}"/> instance.
/// </summary>
public abstract partial class Image : IImage, IConfigurationProvider
{
    private bool isDisposed;

    private Size size;
    private readonly Configuration configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="Image"/> class.
    /// </summary>
    /// <param name="configuration">
    /// The configuration which allows altering default behaviour or extending the library.
    /// </param>
    /// <param name="pixelType">The <see cref="PixelTypeInfo"/>.</param>
    /// <param name="metadata">The <see cref="ImageMetadata"/>.</param>
    /// <param name="size">The <see cref="size"/>.</param>
    protected Image(Configuration configuration, PixelTypeInfo pixelType, ImageMetadata metadata, Size size)
    {
        this.configuration = configuration ?? Configuration.Default;
        this.PixelType = pixelType;
        this.size = size;
        this.Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Image"/> class.
    /// </summary>
    internal Image(
        Configuration configuration,
        PixelTypeInfo pixelType,
        ImageMetadata metadata,
        int width,
        int height)
        : this(configuration, pixelType, metadata, new Size(width, height))
    {
    }

    /// <summary>
    /// Gets the <see cref="ImageFrameCollection"/> implementing the public <see cref="Frames"/> property.
    /// </summary>
    protected abstract ImageFrameCollection NonGenericFrameCollection { get; }

    /// <inheritdoc/>
    public PixelTypeInfo PixelType { get; }

    /// <inheritdoc />
    public int Width => this.size.Width;

    /// <inheritdoc />
    public int Height => this.size.Height;

    /// <inheritdoc/>
    public ImageMetadata Metadata { get; }

    /// <inheritdoc />
    public IImageFormat Format => Metadata.ExpectedFormat;

    /// <inheritdoc />
    public double HorizontalResolution => Metadata?.HorizontalResolution
                                          ?? throw new InvalidOperationException(
                                              $"{nameof(HorizontalResolution)} value not available for this image.");

    /// <inheritdoc />
    public double VerticalResolution => Metadata?.VerticalResolution
                                        ?? throw new InvalidOperationException(
                                            $"{nameof(VerticalResolution)} value not available for this image.");

    /// <summary>
    /// Gets the frames of the image as (non-generic) <see cref="ImageFrameCollection"/>.
    /// </summary>
    public ImageFrameCollection Frames => this.NonGenericFrameCollection;

    /// <inheritdoc/>
    Configuration IConfigurationProvider.Configuration => this.configuration;

    /// <inheritdoc />
    public void Dispose()
    {
        if (this.isDisposed)
        {
            return;
        }

        this.Dispose(true);
        GC.SuppressFinalize(this);

        this.isDisposed = true;
    }

    /// <summary>
    /// Saves the image to the given stream using the given image encoder.
    /// </summary>
    /// <param name="stream">The stream to save the image to.</param>
    /// <param name="encoder">The encoder to save the image with.</param>
    /// <exception cref="ArgumentNullException">Thrown if the stream or encoder is null.</exception>
    /// <exception cref="ObjectDisposedException">The image has been disposed. Nothing is written in that case.</exception>
    public void Save(Stream stream, IImageEncoder encoder)
    {
        Guard.NotNull(stream, nameof(stream));
        Guard.NotNull(encoder, nameof(encoder));
        this.EnsureNotDisposed();

        this.AcceptVisitor(new EncodeVisitor(encoder, stream));
        this.UpdateExpectedFormat(encoder);
    }

    /// <summary>
    /// Saves the image to the given stream using the given image encoder.
    /// </summary>
    /// <param name="stream">The stream to save the image to.</param>
    /// <param name="encoder">The encoder to save the image with.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <exception cref="ArgumentNullException">Thrown if the stream or encoder is null.</exception>
    /// <exception cref="ObjectDisposedException">The image has been disposed. Nothing is written in that case.</exception>
    /// <exception cref="OperationCanceledException">
    /// <paramref name="cancellationToken"/> was canceled. When it is already canceled on entry, nothing is written.
    /// </exception>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    public async Task SaveAsync(Stream stream, IImageEncoder encoder, CancellationToken cancellationToken = default)
    {
        Guard.NotNull(stream, nameof(stream));
        Guard.NotNull(encoder, nameof(encoder));
        this.EnsureNotDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        await this.AcceptVisitorAsync(new EncodeVisitor(encoder, stream), cancellationToken).ConfigureAwait(false);
        this.UpdateExpectedFormat(encoder);
    }

    /// <summary>
    /// Returns a copy of the image in the given pixel format.
    /// </summary>
    /// <typeparam name="TPixel2">The pixel format.</typeparam>
    /// <returns>The <see cref="Image{TPixel2}"/></returns>
    public Image<TPixel2> CloneAs<TPixel2>()
        where TPixel2 : unmanaged, IPixel<TPixel2> => this.CloneAs<TPixel2>(this.GetConfiguration());

    /// <summary>
    /// Returns a copy of the image in the given pixel format.
    /// </summary>
    /// <typeparam name="TPixel2">The pixel format.</typeparam>
    /// <param name="configuration">The configuration providing initialization code which allows extending the library.</param>
    /// <returns>The <see cref="Image{TPixel2}"/>.</returns>
    public abstract Image<TPixel2> CloneAs<TPixel2>(Configuration configuration)
        where TPixel2 : unmanaged, IPixel<TPixel2>;

    /// <summary>
    /// Update the size of the image after mutation.
    /// </summary>
    /// <param name="size">The <see cref="Size"/>.</param>
    protected void UpdateSize(Size size) => this.size = size;

    /// <summary>
    /// Disposes the object and frees resources for the Garbage Collector.
    /// </summary>
    /// <param name="disposing">Whether to dispose of managed and unmanaged objects.</param>
    protected abstract void Dispose(bool disposing);

    /// <summary>
    /// Throws <see cref="ObjectDisposedException"/> if the image is disposed.
    /// </summary>
    internal void EnsureNotDisposed()
    {
        if (this.isDisposed)
        {
            ThrowObjectDisposedException(this.GetType());
        }
    }

    /// <summary>
    /// Updates the <see cref="ImageMetadata.ExpectedFormat"/> to match the format
    /// associated with the encoder that was used to save the image.
    /// </summary>
    /// <param name="encoder">The encoder that was used to save the image.</param>
    private void UpdateExpectedFormat(IImageEncoder encoder)
    {
        var format = this.GetConfiguration().ImageFormatsManager.FindFormatByEncoder(encoder);
        if (format != null)
        {
            this.Metadata.ExpectedFormat = format;
        }
    }

    /// <summary>
    /// Accepts a <see cref="IImageVisitor"/>.
    /// Implemented by <see cref="Image{TPixel}"/> invoking <see cref="IImageVisitor.Visit{TPixel}"/>
    /// with the pixel type of the image.
    /// </summary>
    /// <param name="visitor">The visitor.</param>
    internal abstract void Accept(IImageVisitor visitor);

    /// <summary>
    /// Accepts a <see cref="IImageVisitor"/>.
    /// Implemented by <see cref="Image{TPixel}"/> invoking <see cref="IImageVisitor.Visit{TPixel}"/>
    /// with the pixel type of the image.
    /// </summary>
    /// <param name="visitor">The visitor.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    internal abstract Task AcceptAsync(IImageVisitorAsync visitor, CancellationToken cancellationToken);

    [MethodImpl(InliningOptions.ColdPath)]
    private static void ThrowObjectDisposedException(Type type) => throw new ObjectDisposedException(type.Name);

    private class EncodeVisitor : IImageVisitor, IImageVisitorAsync
    {
        private readonly IImageEncoder encoder;

        private readonly Stream stream;

        public EncodeVisitor(IImageEncoder encoder, Stream stream)
        {
            this.encoder = encoder;
            this.stream = stream;
        }

        public void Visit<TPixel>(Image<TPixel> image)
            where TPixel : unmanaged, IPixel<TPixel> => this.encoder.Encode(image, this.stream);

        public Task VisitAsync<TPixel>(Image<TPixel> image, CancellationToken cancellationToken)
            where TPixel : unmanaged, IPixel<TPixel> => this.encoder.EncodeAsync(image, this.stream, cancellationToken);
    }
}