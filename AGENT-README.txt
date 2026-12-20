================================================================================
AGENT-README: CodeBrix.Imaging
A Guide for AI Coding Agents — CONSUMING the
CodeBrix.Imaging.ApacheLicenseForever NuGet package
================================================================================

OVERVIEW
========
CodeBrix.Imaging is a fully managed, cross-platform 2D image processing, font
handling and text rendering library for .NET. It loads, saves, converts,
resizes, transforms, filters, quantizes, composites and annotates raster
images, and it rasterizes TrueType/CFF text directly onto those images. It is
100% managed code: there are no native libraries to deploy and no
platform-specific packages to reference.

Target framework: .NET 10 or later. There is no multi-targeting; the assembly
is net10.0 only.

PROVENANCE — READ THIS BEFORE WRITING ANY CODE
----------------------------------------------
CodeBrix.Imaging is a fork of the Apache-2.0 licensed SixLabors.ImageSharp
and SixLabors.Fonts source, with additional CodeBrix-only APIs layered on
top. Every namespace was renamed:

    SixLabors.ImageSharp.*   ->   CodeBrix.Imaging.*
    SixLabors.Fonts.*        ->   CodeBrix.Imaging.Fonts.*

Do NOT write `using SixLabors...` anywhere, do NOT add the upstream NuGet
packages, and do NOT mix the two libraries in one project — the type names are
identical and the compiler will report ambiguous references.

Two things are NOT a straight copy of the upstream layout, and getting them
wrong is the single most common failure mode:

  * Text rendering lives in CodeBrix.Imaging.Fonts.Rendering, and DrawText is
    an extension method on Image / Image<TPixel> — NOT on the Mutate() context.
    See "TEXT AND FONT RENDERING" below.
  * This package has NO `CodeBrix.Imaging.Drawing` namespace. That namespace
    is real, but it belongs to a SEPARATE NuGet package: reference
    CodeBrix.Imaging.Drawing.ApacheLicenseForever (SkiaSharp-backed) to get
    it. Without that package referenced, `using CodeBrix.Imaging.Drawing;`
    does not compile. A fully managed companion,
    CodeBrix.Imaging.Drawing.NoSkia.ApacheLicenseForever, is published from
    the same repository and carries the same namespaces with no native
    dependency. Either one is a drawing-session API over a canvas, NOT a
    Mutate() shape API on an image -- see "WHAT THIS PACKAGE DOES NOT DO".

Source repository: https://github.com/ellisnet/CodeBrix.Imaging

================================================================================

INSTALLATION
============
NuGet PackageId:  CodeBrix.Imaging.ApacheLicenseForever
Root namespace:   CodeBrix.Imaging
License:          Apache-2.0
NuGet dependencies: none — the package depends only on the .NET base class
                  library.
Requirements:     .NET 10.0 or later. No native/OS packages, no runtime
                  identifiers, no extra deployment steps.
Trimming:         trim-clean - a fully trimmed publish (PublishTrimmed, and
                  Android Release builds) reports no trim warnings for this
                  assembly.

    dotnet add package CodeBrix.Imaging.ApacheLicenseForever

Or, in a .csproj (let NuGet resolve the newest version):

    <PackageReference Include="CodeBrix.Imaging.ApacheLicenseForever" />

IMPORTANT: the package id and the namespace differ. Reference
"CodeBrix.Imaging.ApacheLicenseForever"; write `using CodeBrix.Imaging;`.
There is no package named plain "CodeBrix.Imaging".

The package ships XML documentation (IntelliSense) alongside the assembly.

================================================================================

KEY NAMESPACES / USINGS
=======================
    CodeBrix.Imaging
        Image, Image<TPixel>, ImageFrame, ImageFrame<TPixel>,
        ImageFrameCollection, Color, Configuration, GraphicsOptions,
        PixelAccessor<TPixel>, and the primitives Point, PointF, Size, SizeF,
        Rectangle, RectangleF, ColorMatrix, DenseMatrix<T>, Rational,
        SignedRational, Number.
        Also carries the Save/SaveAs*/ToByteArray extension methods and the
        Get<Format>Metadata() extension methods.

    CodeBrix.Imaging.Processing
        Mutate(), Clone(), and EVERY processing operation extension method
        (Resize, Crop, Rotate, Flip, Grayscale, DrawImage, Quantize, Dither,
        BinaryThreshold, ...), plus ResizeOptions, ResizeMode,
        AnchorPositionMode, KnownResamplers, KnownQuantizers, KnownDitherings,
        KnownFilterMatrices, KnownEdgeDetectorKernels, AffineTransformBuilder,
        ProjectiveTransformBuilder, FlipMode, RotateMode, GrayscaleMode,
        ColorBlindnessMode, BinaryThresholdMode, TaperSide, TaperCorner.

    CodeBrix.Imaging.PixelFormats
        The pixel structs (Rgba32, Rgb24, Bgra32, L8, ...), IPixel<TPixel>,
        PixelOperations<TPixel>, PixelColorBlendingMode,
        PixelAlphaCompositionMode, PixelConversionModifiers,
        PixelAlphaRepresentation, RawPixelBuffer and RawPixelLayout (pixel
        hand-over to graphics libraries - see PIXEL ACCESS).

    CodeBrix.Imaging.Formats
        IImageFormat, IImageEncoder, IImageDecoder, ImageFormatManager,
        PixelTypeInfo.

    CodeBrix.Imaging.Formats.Bmp / .Gif / .Jpeg / .Pbm / .Png / .Tga / .Tiff
    CodeBrix.Imaging.Formats.Webp
        Per-format Format singleton, Encoder, Decoder and Metadata types.

    CodeBrix.Imaging.Formats.Jxl
        JxlFormat, JxlEncoder, JxlDecoder, JxlMetadata, JxlFrameMetadata, plus
        the JPEG XL-only APIs: JxlJpegTranscoder (lossless JPEG <-> JPEG XL),
        JxlAnimationReader/JxlAnimationFrame (streaming playback) and the raw
        plane API (JxlRawImage, JxlRawFrame, JxlRawPlane). See the
        "JPEG XL (.jxl)" section.

    CodeBrix.Imaging.Fonts
        Font, FontFamily, FontCollection, SystemFonts, FontStyle, FontMetrics,
        FontDescription, FontRectangle, TextOptions, TextMeasurer,
        TextRenderer, TextRun, TextShaper and ShapedGlyph (positioned glyphs
        for drawing text yourself), FontVariation, FontVariationAxis and
        FontNamedInstance (variable fonts), and the layout enums (TextAlignment,
        HorizontalAlignment, VerticalAlignment, LayoutMode, WordBreaking,
        TextDirection, TextJustification, KerningMode, HintingMode,
        ColorFontSupport, TextDecorations), plus the exception types
        FontException, FontFamilyNotFoundException, GlyphMissingException,
        InvalidFontFileException, InvalidFontTableException,
        MissingFontTableException.

    CodeBrix.Imaging.Fonts.Rendering
        TextRenderingExtensions — the DrawText(...) extension methods and the
        static MeasureText(...) helper.
        ImageGlyphRenderer<TPixel> (the scanline rasterizer).

    CodeBrix.Imaging.Metadata
        ImageMetadata, ImageFrameMetadata, PixelResolutionUnit,
        FrameDecodingMode.

    CodeBrix.Imaging.Metadata.Profiles.Exif   ExifProfile, ExifTag, ExifTag<T>,
                                              ExifParts, ExifDataType.
    CodeBrix.Imaging.Metadata.Profiles.Icc    IccProfile, IccProfileHeader.
    CodeBrix.Imaging.Metadata.Profiles.Iptc   IptcProfile, IptcTag, IptcValue.
    CodeBrix.Imaging.Metadata.Profiles.Xmp    XmpProfile.

    CodeBrix.Imaging.Helpers
        BmpFormatHelper, BmpIndexingMode — the CodeBrix-only 8bpp grayscale
        BMP export.

    CodeBrix.Imaging.Advanced
        AdvancedImageExtensions (DetectEncoder, AcceptVisitor,
        GetConfiguration, GetPixelMemoryGroup, DangerousGetPixelRowMemory),
        IImageVisitor, IImageVisitorAsync, ParallelExecutionSettings,
        ParallelRowIterator.

    CodeBrix.Imaging.Memory
        MemoryAllocator, MemoryAllocatorOptions, AllocationOptions,
        SimpleGcMemoryAllocator, Buffer2D<T>, IMemoryGroup<T>, RowInterval.

    CodeBrix.Imaging.ColorSpaces
    CodeBrix.Imaging.ColorSpaces.Conversion
        CieLab, CieLch, CieLchuv, CieLuv, CieXyy, CieXyz, Cmyk, Hsl, Hsv,
        HunterLab, LinearRgb, Lms, Rgb, YCbCr, ColorSpaceConverter,
        ColorSpaceConverterOptions, RgbWorkingSpaces, Illuminants.

    CodeBrix.Imaging.Processing.Processors.Quantization
        IQuantizer, QuantizerOptions, QuantizerConstants, OctreeQuantizer,
        WuQuantizer, PaletteQuantizer, WebSafePaletteQuantizer,
        WernerPaletteQuantizer.

    CodeBrix.Imaging.Processing.Processors.Dithering
        IDither, OrderedDither, ErrorDither.

    CodeBrix.Imaging.Diagnostics
        MemoryDiagnostics (leak detection for undisposed buffers).

    CodeBrix.Imaging.ViewTransforms
        ViewTransform (AgX / Apply entry points), ColorManagement (provider
        registry), IColorTransform, IColorManagementProvider,
        ViewTransformOptions, OutputBitDepth, AlphaOutput, DisplayEncoding.
    CodeBrix.Imaging.ViewTransforms.Film
        SceneLinearFilm, SceneLinearFilmLayout, FilmRowOrder, FilmAlpha.
    CodeBrix.Imaging.ViewTransforms.Agx
        AgxOptions, AgxParameters, AgxLook, AgxColorTransform,
        AgxColorManagementProvider.
    CodeBrix.Imaging.ViewTransforms.Providers
        ColorTransformRequest, ResolvedColorTransform, ColorTransformTag,
        ExternalProviderPolicy, ColorManagementCapabilities,
        ColorProviderInfo, ColorManagementException.
    CodeBrix.Imaging.ViewTransforms.Chains
        LutChain (a view transform built from stages), LutChainStage,
        MatrixStage, Log2ShaperStage, Lut1DStage, Lut3DStage, CdlStage,
        DisplayEncodingStage, LinearPrimaries, ColorTransformBaker,
        LutBakeOptions.
    CodeBrix.Imaging.ViewTransforms.Looks
        ColorLook, LookPlacement, LookColorTransform.
    CodeBrix.Imaging.ViewTransforms.Luts
        CubeLutFile (.cube read/write), CubeLut, Lut1D, Lut3D,
        LutInterpolation, LutLayer, LutComposer, LutComposerOptions.

COPY-PASTE USING BLOCKS
-----------------------
Most image work:

    using CodeBrix.Imaging;
    using CodeBrix.Imaging.PixelFormats;
    using CodeBrix.Imaging.Processing;

Add ONE of these when you construct an encoder/decoder explicitly or need a
format singleton:

    using CodeBrix.Imaging.Formats.Png;
    using CodeBrix.Imaging.Formats.Jpeg;
    using CodeBrix.Imaging.Formats.Bmp;
    using CodeBrix.Imaging.Formats.Gif;
    using CodeBrix.Imaging.Formats.Webp;
    using CodeBrix.Imaging.Formats.Tiff;
    using CodeBrix.Imaging.Formats.Tga;
    using CodeBrix.Imaging.Formats.Pbm;
    using CodeBrix.Imaging.Formats.Jxl;   // also JPEG transcoding and animation playback

Text rendering (BOTH lines are required):

    using CodeBrix.Imaging.Fonts;             // Font, SystemFonts, TextOptions
    using CodeBrix.Imaging.Fonts.Rendering;   // DrawText, MeasureText

Raw pixel import (from a native renderer):

    using CodeBrix.Imaging;
    using CodeBrix.Imaging.PixelFormats;
    using CodeBrix.Imaging.Formats.Png;       // for PngFormat.Instance

8bpp grayscale BMP export:

    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Helpers;           // BmpFormatHelper, BmpIndexingMode

Metadata:

    using CodeBrix.Imaging;                                   // Get*Metadata()
    using CodeBrix.Imaging.Metadata;
    using CodeBrix.Imaging.Metadata.Profiles.Exif;

================================================================================

SUPPORTED IMAGE FORMATS
=======================
Read and write, all registered in Configuration.Default:

    Format  Singleton             Encoder        Decoder        Metadata
    ------  --------------------  -------------  -------------  --------------
    BMP     BmpFormat.Instance    BmpEncoder     BmpDecoder     BmpMetadata
    GIF     GifFormat.Instance    GifEncoder     GifDecoder     GifMetadata +
                                                                GifFrameMetadata
    JPEG    JpegFormat.Instance   JpegEncoder    JpegDecoder    JpegMetadata
    PBM     PbmFormat.Instance    PbmEncoder     PbmDecoder     PbmMetadata
    PNG     PngFormat.Instance    PngEncoder     PngDecoder     PngMetadata
    TGA     TgaFormat.Instance    TgaEncoder     TgaDecoder     TgaMetadata
    TIFF    TiffFormat.Instance   TiffEncoder    TiffDecoder    TiffMetadata +
                                                                TiffFrameMetadata
    WebP    WebpFormat.Instance   WebpEncoder    WebpDecoder    WebpMetadata
    JPEG XL JxlFormat.Instance    JxlEncoder     JxlDecoder     JxlMetadata +
                                                                JxlFrameMetadata

JPEG XL (.jxl, image/jxl) supports lossy and lossless encoding, animation,
HDR and wide gamut, and byte-exact lossless JPEG transcoding; see the
"JPEG XL (.jxl)" section.

Each format singleton exposes `Name`, `DefaultMimeType`, `MimeTypes`,
`FileExtensions` and `DefaultFileExtension`, plus const `FormatName`,
`FormatMimeType` and `FormatDefaultExtension` fields (JpegFormat also has
`FormatAltName`).

On load the format is auto-detected from the byte signature. On save the
format is inferred from the file extension unless you pass an explicit
encoder.

================================================================================

CORE API REFERENCE
==================

1. CREATING IMAGES
------------------
`Image` is the abstract, pixel-type-agnostic base; `Image<TPixel>` is the
concrete generic. Both implement IDisposable.

    public Image(int width, int height, IImageFormat expectedFormat = null)
    public Image(int width, int height, TPixel backgroundColor,
                 IImageFormat expectedFormat = null)
    public Image(Configuration configuration, int width, int height,
                 IImageFormat expectedFormat = null)
    public Image(Configuration configuration, int width, int height,
                 TPixel backgroundColor, IImageFormat expectedFormat = null)

    using var blank  = new Image<Rgba32>(800, 600);
    using var red    = new Image<Rgba32>(800, 600, new Rgba32(255, 0, 0, 255));
    using var scoped = new Image<Rgba32>(Configuration.Default, 800, 600);

Properties on Image (and therefore on Image<TPixel>):

    int Width, int Height
    PixelTypeInfo PixelType            // .BitsPerPixel, .AlphaRepresentation
    ImageMetadata Metadata
    IImageFormat Format
    double HorizontalResolution, VerticalResolution
    ImageFrameCollection Frames        // ImageFrameCollection<TPixel> on the
                                       // generic type (a `new` member)

Cloning and pixel-type conversion:

    public Image<TPixel> Clone()
    public Image<TPixel> Clone(Configuration configuration)
    public Image<TPixel2> CloneAs<TPixel2>()
    public abstract Image<TPixel2> CloneAs<TPixel2>(Configuration configuration)

    using var original = Image.Load("photo.jpg");     // Image (non-generic)
    using var rgba     = original.CloneAs<Rgba32>();  // Image<Rgba32>

ALWAYS dispose images (`using`). They own pooled buffers. Dispose() is
idempotent — calling it twice does not throw.

2. LOADING IMAGES
-----------------
`Image.Load` has overloads for file paths, streams, byte arrays and
ReadOnlySpan<byte>, in generic and non-generic form, with optional
Configuration, optional explicit IImageDecoder, and an optional
`out IImageFormat format`. Async variants exist for path and stream sources.

From a file path:

    public static Image Load(string path)
    public static Image Load(string path, out IImageFormat format)
    public static Image Load(string path, IImageDecoder decoder)
    public static Image Load(Configuration configuration, string path)
    public static Image Load(Configuration configuration, string path,
                             out IImageFormat format)
    public static Image Load(Configuration configuration, string path,
                             IImageDecoder decoder)
    public static Image<TPixel> Load<TPixel>(string path)
    public static Image<TPixel> Load<TPixel>(string path, out IImageFormat format)
    public static Image<TPixel> Load<TPixel>(string path, IImageDecoder decoder)
    public static Image<TPixel> Load<TPixel>(Configuration configuration, string path)
    public static Image<TPixel> Load<TPixel>(Configuration configuration, string path,
                                             out IImageFormat format)
    public static Image<TPixel> Load<TPixel>(Configuration configuration, string path,
                                             IImageDecoder decoder)
    public static Task<Image> LoadAsync(string path,
                                        CancellationToken cancellationToken = default)
    public static Task<Image> LoadAsync(string path, IImageDecoder decoder,
                                        CancellationToken cancellationToken = default)
    public static Task<Image<TPixel>> LoadAsync<TPixel>(string path,
                                        CancellationToken cancellationToken = default)
    public static Task<Image<TPixel>> LoadAsync<TPixel>(string path,
                                        IImageDecoder decoder,
                                        CancellationToken cancellationToken = default)

From a stream (same shapes, plus Configuration overloads):

    public static Image Load(Stream stream)
    public static Image Load(Stream stream, out IImageFormat format)
    public static Image Load(Stream stream, IImageDecoder decoder)
    public static Image Load(Configuration configuration, Stream stream)
    public static Task<Image> LoadAsync(Stream stream,
                                        CancellationToken cancellationToken = default)
    public static Task<Image> LoadAsync(Configuration configuration, Stream stream,
                                        CancellationToken cancellationToken = default)
    public static Image<TPixel> Load<TPixel>(Stream stream)
    public static Task<Image<TPixel>> LoadAsync<TPixel>(Stream stream,
                                        CancellationToken cancellationToken = default)

From bytes:

    public static Image Load(byte[] data)
    public static Image Load(byte[] data, out IImageFormat format)
    public static Image Load(byte[] data, IImageDecoder decoder)
    public static Image Load(ReadOnlySpan<byte> data)
    public static Image Load(ReadOnlySpan<byte> data, out IImageFormat format)
    public static Image Load(ReadOnlySpan<byte> data, IImageDecoder decoder)
    public static Image<TPixel> Load<TPixel>(byte[] data)
    public static Image<TPixel> Load<TPixel>(ReadOnlySpan<byte> data)

Examples:

    using var a = Image.Load("photo.jpg");                       // Image
    using var b = Image.Load<Rgba32>("photo.jpg");               // Image<Rgba32>
    using var c = Image.Load("photo.png", out var fmt);          // fmt.Name == "PNG"
    await using var s = File.OpenRead("photo.webp");
    using var d = await Image.LoadAsync(s);

    // Force a specific decoder and its options:
    using var e = Image.Load("frames.gif",
        new GifDecoder { DecodingMode = FrameDecodingMode.First });

3. SAVING IMAGES
----------------
On the Image instance (both overloads are instance methods, not extensions):

    public void Save(Stream stream, IImageEncoder encoder)
    public Task SaveAsync(Stream stream, IImageEncoder encoder,
                          CancellationToken cancellationToken = default)

Extension methods in CodeBrix.Imaging (ImageExtensions):

    public static void Save(this Image source, string path)
    public static void Save(this Image source, string path, IImageEncoder encoder)
    public static void Save(this Image source, Stream stream, IImageFormat format)
    public static Task SaveAsync(this Image source, string path,
                          CancellationToken cancellationToken = default)
    public static Task SaveAsync(this Image source, string path, IImageEncoder encoder,
                          CancellationToken cancellationToken = default)
    public static Task SaveAsync(this Image source, Stream stream, IImageFormat format,
                          CancellationToken cancellationToken = default)
    public static string ToBase64String(this Image source, IImageFormat format)
    public static byte[] ToByteArray(this Image source, IImageFormat format)
    public static byte[] ToByteArray(this Image source, IImageEncoder encoder)
    public static Task<byte[]> ToByteArrayAsync(this Image source, IImageFormat format,
                          CancellationToken cancellationToken = default)
    public static Task<byte[]> ToByteArrayAsync(this Image source, IImageEncoder encoder,
                          CancellationToken cancellationToken = default)

Per-format shorthands (also in CodeBrix.Imaging) — SaveAsBmp, SaveAsGif,
SaveAsJpeg, SaveAsJxl, SaveAsPbm, SaveAsPng, SaveAsTga, SaveAsTiff, SaveAsWebp,
each with an Async twin, and each with four shapes:

    SaveAsPng(this Image source, string path)
    SaveAsPng(this Image source, string path, PngEncoder encoder)
    SaveAsPng(this Image source, Stream stream)
    SaveAsPng(this Image source, Stream stream, PngEncoder encoder)
    SaveAsPngAsync(this Image source, string path)
    SaveAsPngAsync(this Image source, string path, CancellationToken cancellationToken)
    SaveAsPngAsync(this Image source, string path, PngEncoder encoder,
                   CancellationToken cancellationToken = default)
    SaveAsPngAsync(this Image source, Stream stream,
                   CancellationToken cancellationToken = default)
    SaveAsPngAsync(this Image source, Stream stream, PngEncoder encoder,
                   CancellationToken cancellationToken = default)

Examples:

    image.Save("out.png");                        // encoder chosen by extension
    image.Save("out.jpg", new JpegEncoder { Quality = 85 });
    image.Save(stream, new PngEncoder());         // instance method
    image.Save(stream, PngFormat.Instance);       // format -> default encoder
    await image.SaveAsync(stream, new WebpEncoder(), cancellationToken);
    image.SaveAsJxl("out.jxl", new JxlEncoder { Lossless = true });
    byte[] png = image.ToByteArray(PngFormat.Instance);
    string dataPayload = image.ToBase64String(JpegFormat.Instance);

`Save(path)` throws NotSupportedException if the extension is not one of the
supported formats. Use `DetectEncoder` to test first.

A save checks the image and the cancellation token before it writes
anything. Saving a disposed image throws ObjectDisposedException, and a token
that is already canceled throws OperationCanceledException; in both cases a
path save neither creates nor truncates the file, and a stream save writes
nothing (the built-in encoders' Encode/EncodeAsync, called directly, behave
the same way). A failure part-way through encoding can still leave a partial
file - there is no atomic replace, so write to a temporary file and move it
into place if you need one. Metadata.ExpectedFormat changes only after a
successful save.

4. FORMAT DETECTION AND IDENTIFICATION
--------------------------------------
    public static IImageFormat DetectFormat(string filePath)
    public static IImageFormat DetectFormat(Stream stream)
    public static IImageFormat DetectFormat(byte[] data)
    public static IImageFormat DetectFormat(ReadOnlySpan<byte> data)
    public static IImageFormat DetectFormat(Configuration configuration, ...)
                                            // a Configuration-first overload
                                            // of each of the four above
    public static Task<IImageFormat> DetectFormatAsync(Stream stream,
                                        CancellationToken cancellationToken = default)
    public static Task<IImageFormat> DetectFormatAsync(Configuration configuration,
                                        Stream stream,
                                        CancellationToken cancellationToken = default)

    public static IImageInfo Identify(string filePath)
    public static IImageInfo Identify(string filePath, out IImageFormat format)
    public static IImageInfo Identify(Stream stream)
    public static IImageInfo Identify(Stream stream, out IImageFormat format)
    public static IImageInfo Identify(byte[] data)
    public static IImageInfo Identify(byte[] data, out IImageFormat format)
    public static IImageInfo Identify(Configuration configuration, string filePath,
                                      out IImageFormat format)
    public static IImageInfo Identify(Configuration configuration, Stream stream)
    public static IImageInfo Identify(Configuration configuration, Stream stream,
                                      out IImageFormat format)
    public static IImageInfo Identify(Configuration configuration, byte[] data,
                                      out IImageFormat format)
    public static Task<IImageInfo> IdentifyAsync(string filePath,
                                        CancellationToken cancellationToken = default)
    public static Task<IImageInfo> IdentifyAsync(Stream stream,
                                        CancellationToken cancellationToken = default)

IImageInfo exposes Width, Height, PixelType, Metadata, Format,
HorizontalResolution, VerticalResolution. The extension methods
`info.Size()` and `info.Bounds()` (in CodeBrix.Imaging) return Size and
Rectangle.

    using var stream = File.OpenRead("unknown");
    var format = Image.DetectFormat(stream);      // reads only the header;
                                                  // null if unrecognised;
                                                  // the position is put back
    var info = Image.Identify(stream);            // reads only the header
    Console.WriteLine($"{format.Name} {info.Width}x{info.Height}");
    stream.Position = 0;                          // REQUIRED — see below
    using var image = Image.Load(stream);

STREAM POSITION: with the default configuration
`Configuration.ReadOrigin` is `ReadOrigin.Current`, so every Load/Identify/
DetectFormat starts reading at the stream's CURRENT position, and detection
judges only the bytes from that position on. Load and Identify leave the
stream advanced. DetectFormat on a seekable stream puts the position back
where it was. DetectFormatAsync reads only the header and then leaves the
stream at its end (a seekable stream by seeking, a forward-only stream by
reading it to the end). Reset `stream.Position = 0` after Identify or Load
before reading the same stream again, or set
`configuration.ReadOrigin = ReadOrigin.Begin` on your own Configuration and
the library will rewind seekable streams for you. Non-seekable streams (an
HTTP request body, for instance) are buffered internally, so they work
without either step — but only once.

Also useful (CodeBrix.Imaging.Advanced):

    public static IImageEncoder DetectEncoder(this Image source, string filePath)

    var encoder = image.DetectEncoder("out.png");   // -> PngEncoder
    // throws NotSupportedException for an unknown extension,
    // ArgumentNullException for a null path.

5. LOADING FROM RAW PIXEL DATA
------------------------------
IMPORTANT: unlike the upstream library, `LoadPixelData` in CodeBrix.Imaging
REQUIRES a fourth argument — the IImageFormat the resulting image should be
associated with. Passing only three arguments is a compile error (CS1501).

    public static Image<TPixel> LoadPixelData<TPixel>(
        TPixel[] data, int width, int height, IImageFormat expectedFormat)
    public static Image<TPixel> LoadPixelData<TPixel>(
        ReadOnlySpan<TPixel> data, int width, int height, IImageFormat expectedFormat)
    public static Image<TPixel> LoadPixelData<TPixel>(
        byte[] data, int width, int height, IImageFormat expectedFormat)
    public static Image<TPixel> LoadPixelData<TPixel>(
        ReadOnlySpan<byte> data, int width, int height, IImageFormat expectedFormat)
    // plus a Configuration-first overload of each of the four above.

    byte[] rgba = GetPixels();          // R,G,B,A,R,G,B,A ... row-major
    using var image = Image.LoadPixelData<Rgba32>(rgba, 800, 600,
                                                  PngFormat.Instance);
    image.Save("out.png", new PngEncoder());

The `expectedFormat` argument sets `image.Metadata.ExpectedFormat`; it does
NOT restrict what you may later save as.

BGRA SOURCE DATA (PDFium, Direct2D, Cairo, GDI+, ...) — CodeBrix-only API:

    public static Image<Rgba32> LoadPixelDataFromBgra(
        byte[] data, int width, int height, IImageFormat expectedFormat)
    public static Image<Rgba32> LoadPixelDataFromBgra(
        ReadOnlySpan<byte> data, int width, int height, IImageFormat expectedFormat)
    public static Image<Rgba32> LoadPixelDataFromBgra(
        Configuration configuration, byte[] data, int width, int height,
        IImageFormat expectedFormat)
    public static Image<Rgba32> LoadPixelDataFromBgra(
        Configuration configuration, ReadOnlySpan<byte> data, int width, int height,
        IImageFormat expectedFormat)

It always returns Image<Rgba32> and reorders the channels straight into the
image buffer, with no intermediate array. The reordering uses the portable
.NET vector shuffle (256-bit or 128-bit, whichever the runtime accelerates on
the machine, so x64, ARM64 and other architectures run the same assembly),
with scalar code for the remainder or when no vector support is available.

    using var page = Image.LoadPixelDataFromBgra(bgra, 2550, 3300,
                                                 PngFormat.Instance);

6. WRAPPING EXISTING MEMORY (ZERO-COPY)
---------------------------------------
`Image.WrapMemory` builds an Image<TPixel> over memory you already own; the
image does not copy and does not free the buffer.

    public static Image<TPixel> WrapMemory<TPixel>(
        Memory<TPixel> pixelMemory, int width, int height, IImageFormat expectedFormat)
    public static Image<TPixel> WrapMemory<TPixel>(
        IMemoryOwner<TPixel> pixelMemoryOwner, int width, int height,
        IImageFormat expectedFormat)
    public static Image<TPixel> WrapMemory<TPixel>(
        Memory<byte> byteMemory, int width, int height, IImageFormat expectedFormat)
    public static Image<TPixel> WrapMemory<TPixel>(
        IMemoryOwner<byte> byteMemoryOwner, int width, int height,
        IImageFormat expectedFormat)
    public static unsafe Image<TPixel> WrapMemory<TPixel>(
        void* pointer, int width, int height, IImageFormat expectedFormat)
    // each also has a (Configuration, ..., ImageMetadata) and a
    // (Configuration, ..., IImageFormat) overload.

The buffer must be exactly width * height pixels and must stay alive and
unmoved for the lifetime of the image.

================================================================================

ENCODER AND DECODER OPTIONS
===========================
Every encoder is a settable POCO implementing IImageEncoder; construct it with
an object initializer and pass it to Save/SaveAs*. Every decoder implements
IImageDecoder (and IImageInfoDetector) and is passed to Load.

PngEncoder (CodeBrix.Imaging.Formats.Png)
    PngBitDepth? BitDepth                  Bit1 | Bit2 | Bit4 | Bit8 | Bit16
    PngColorType? ColorType                Grayscale | Rgb | Palette |
                                           GrayscaleWithAlpha | RgbWithAlpha
    PngFilterMethod? FilterMethod          None | Sub | Up | Average | Paeth |
                                           Adaptive
    PngCompressionLevel CompressionLevel   Level0..Level9, plus the aliases
                                           NoCompression, BestSpeed,
                                           DefaultCompression (= Level6),
                                           BestCompression. Default:
                                           DefaultCompression.
    int TextCompressionThreshold           default 1024
    float? Gamma
    IQuantizer Quantizer                   used when ColorType is Palette
    byte Threshold                         default byte.MaxValue
    PngInterlaceMode? InterlaceMethod      None | Adam7
    PngChunkFilter? ChunkFilter            None | ExcludePhysicalChunk |
                                           ExcludeGammaChunk |
                                           ExcludeExifChunk |
                                           ExcludeTextChunks |
                                           ExcludeIccProfileChunk | ExcludeAll
    bool IgnoreMetadata
    PngTransparentColorMode TransparentColorMode    Preserve | Clear

    image.Save("out.png", new PngEncoder
    {
        ColorType = PngColorType.Palette,
        BitDepth = PngBitDepth.Bit8,
        CompressionLevel = PngCompressionLevel.BestCompression,
        Quantizer = KnownQuantizers.Wu,
        ChunkFilter = PngChunkFilter.ExcludeAll
    });

    Metadata.IccProfile (or, when that is null, the first frame's
    Frames.RootFrame.Metadata.IccProfile) is written as an iCCP chunk right
    after IHDR (so it precedes PLTE and IDAT), but only when its colour space
    suits the colour type written: a GRAY profile for Grayscale and
    GrayscaleWithAlpha, an RGB profile for Rgb, RgbWithAlpha and Palette. Any
    other profile is left out of that file (the image's metadata is not
    changed). ChunkFilter = ExcludeIccProfileChunk,
    ExcludeAll or IgnoreMetadata leaves it out; the other Exclude* flags do
    not. No sRGB chunk is
    written, and gAMA only for a positive gamma. TransparentColorMode.Clear
    turns a pixel into transparent black only when its alpha is zero at the
    precision written: with 16-bit output an alpha of 1 in 65535 is kept.
    PngTextData with a null LanguageTag or TranslatedKeyword is written with
    that field empty.

PngDecoder      bool IgnoreMetadata
    An iCCP chunk is read into Metadata.IccProfile by Load and Identify
    (unless IgnoreMetadata). The profile only describes the pixels; nothing
    is converted. An invalid, duplicate (only the first counts), misplaced
    (before IHDR, or after PLTE or IDAT) or oversized (more than 50,000,000
    bytes inflated) profile is ignored, and so is one whose colour space
    contradicts the IHDR colour type (anything but GRAY for colour types 0
    and 4, anything but RGB for 2, 3 and 6); the image still decodes. A
    truncated zTXt or iTXt chunk is skipped rather than
    failing the load.

JpegEncoder (CodeBrix.Imaging.Formats.Jpeg)
    int? Quality                           1..100; null = keep the source
                                           image's JpegMetadata.Quality
    JpegColorType? ColorType               YCbCrRatio420 | YCbCrRatio444 |
                                           Luminance | Rgb
    Explicit CMYK/4:2:2/4:1:1/4:1:0 requests throw NotSupportedException before
    output; unknown enum values throw ArgumentOutOfRangeException. With a null
    option, unsupported source metadata falls back to a supported representation.
    Grayscale and RGB write only the single quantization table they use.
    The ICC profile written is Metadata.IccProfile, or when that is null the
    first frame's, and only when it suits the components written: a GRAY
    profile for Luminance (one component), an RGB profile for the
    three-component types (YCbCr holds RGB data). Any other profile is left
    out of that file; the image's metadata is not changed.

    image.Save("out.jpg", new JpegEncoder
    {
        Quality = 90,
        ColorType = JpegColorType.YCbCrRatio444
    });

JpegDecoder     bool IgnoreMetadata
    CMYK/YCCK with a supported CMYK ICC profile converts through the managed CMS
    to sRGB. The decoded RGB buffer does not retain an incompatible CMYK profile;
    Identify retains the original profile. IgnoreMetadata uses the existing
    unprofiled conversion. JPEG chroma upsampling uses nearest-neighbor sample
    replication, corresponding to libjpeg's -nosmooth option; default libjpeg
    smoothing can produce different pixels on subsampled color edges.

GifEncoder (CodeBrix.Imaging.Formats.Gif)
    IQuantizer Quantizer                            default KnownQuantizers.Octree
    GifColorTableMode? ColorTableMode               Global | Local
    IPixelSamplingStrategy GlobalPixelSamplingStrategy
                                           default DefaultPixelSamplingStrategy;
                                           ExtensivePixelSamplingStrategy also
                                           ships

GifDecoder
    bool IgnoreMetadata                             default false
    FrameDecodingMode DecodingMode                  All | First (default All)
    uint MaxFrames                                  default uint.MaxValue —
                                                    a hard cap that protects
                                                    against decompression-bomb
                                                    GIFs

WebpEncoder (CodeBrix.Imaging.Formats.Webp)
    WebpFileFormatType? FileFormat         Lossless | Lossy
    int Quality                            default 75
    WebpEncodingMethod Method              Level0/Fastest .. Level6/BestQuality,
                                           default Default (= Level4)
    bool UseAlphaCompression                default true
    int EntropyPasses                       default 1
    int SpatialNoiseShaping                 default 50
    int FilterStrength                      default 60
    WebpTransparentColorMode TransparentColorMode   Clear | Preserve
    bool NearLossless
    int NearLosslessQuality                 default 100

WebpDecoder     bool IgnoreMetadata

BmpEncoder (CodeBrix.Imaging.Formats.Bmp)
    BmpBitsPerPixel? BitsPerPixel          Pixel1 | Pixel4 | Pixel8 | Pixel16 |
                                           Pixel24 | Pixel32
    bool SupportTransparency
    IQuantizer Quantizer                   used for the indexed bit depths

BmpDecoder
    RleSkippedPixelHandling RleSkippedPixelHandling  Black | Transparent |
                                                     FirstColorOfPalette

TiffEncoder (CodeBrix.Imaging.Formats.Tiff)
    TiffBitsPerPixel? BitsPerPixel         Bit1 | Bit4 | Bit6 | Bit8 | Bit10 |
                                           Bit12 | Bit14 | Bit16 | Bit24 |
                                           Bit30 | Bit36 | Bit42 | Bit48
    TiffCompression? Compression           None | Ccitt1D | CcittGroup3Fax |
                                           CcittGroup4Fax | Lzw | Jpeg |
                                           Deflate | PackBits | ... (see
                                           CodeBrix.Imaging.Formats.Tiff.Constants)
    DeflateCompressionLevel? CompressionLevel   Level0..Level9 with the same
                                           aliases as PNG
                                           (CodeBrix.Imaging.Compression.Zlib)
    TiffPhotometricInterpretation? PhotometricInterpretation
    TiffPredictor? HorizontalPredictor     None | Horizontal | FloatingPoint
    IQuantizer Quantizer

TiffDecoder
    bool IgnoreMetadata
    FrameDecodingMode DecodingMode         All | First

    A TIFF may start part-way through a seekable stream: Load and Identify
    take its offsets relative to the stream position they start at, and a save
    into a seekable stream that is not at position 0 writes a self-contained
    TIFF whose offsets count from its own header (the same bytes as a save at
    position 0). A TIFF that an older build of this library wrote at a
    non-zero stream position counts its offsets from the start of the stream;
    it still loads from that same position through a fallback - when the
    header-relative read fails, the decoder reads the file once more with
    absolute offsets, and if both fail it reports the header-relative error
    (so a bad file at a non-zero position is parsed twice; a file that reads
    correctly is parsed once). The encoder writes classic TIFF; BigTIFF is
    read only. An embedded ICC profile is read into each frame's metadata
    (image.Frames[i].Metadata.IccProfile). image.Metadata.IccProfile is set
    too, to a copy, only when every decoded frame carries a profile and they
    are all byte-identical (always so for a single page); when pages differ,
    or some are untagged, it stays null and each frame keeps its own.
    Identify applies the same rule to the directories a decode would read
    (all of them, or only the first with FrameDecodingMode.First). The
    encoder writes a profile on every page: image.Metadata.IccProfile when
    it is set, otherwise that frame's own Metadata.IccProfile, and only when
    it suits the photometric interpretation written (GRAY for BlackIsZero
    and WhiteIsZero, RGB for Rgb and PaletteColor); any other profile is
    left out of that page. JPEG-compressed strips are decoded with the
    caller's Configuration and cancellation token.

TgaEncoder (CodeBrix.Imaging.Formats.Tga)
    TgaBitsPerPixel? BitsPerPixel          Pixel8 | Pixel16 | Pixel24 | Pixel32
    TgaCompression Compression             None | RunLength (default RunLength)

PbmEncoder (CodeBrix.Imaging.Formats.Pbm)
    PbmEncoding? Encoding                  Plain | Binary
    PbmColorType? ColorType                BlackAndWhite | Grayscale | Rgb
    PbmComponentType? ComponentType        Bit | Byte | Short

TgaDecoder and PbmDecoder take no options.

PBM / PGM / PPM (Netpbm P1-P6) rules:
  * Binary 16-bit samples (maxval above 255, ComponentType Short) are read
    and written most significant byte first, as the Netpbm specification
    requires, on every machine. See COMMON PITFALLS for 16-bit files written
    by older builds of this library.
  * Samples are scaled to the full 8-bit range (maxval up to 255) or 16-bit
    range (maxval above 255) as they are read: with T = 255 or 65535,
    scaled = (value * T + maxval / 2) / maxval in integer arithmetic (nearest,
    an exact half rounds up). A value above maxval is clamped to T; maxval 255
    and 65535 are exact identities.
  * Binary (P4-P6) files: the single byte after the last header number ends
    the header, and everything after it is raster, even bytes that look like
    whitespace or a '#'. Each P4 row is padded to whole bytes (leftmost pixel
    in the most significant bit, 1 = black).
  * Plain (P1-P3) files: P1 bits need no whitespace between them, and output
    wraps lines so none is longer than 70 characters.
  * Identify reports BitsPerPixel 24 or 48 for PPM, 8 or 16 for PGM, and 8
    for PBM (black and white is held as one byte per pixel).
  * A maxval outside 1..65535, a zero width or height, a malformed header
    number and a truncated binary raster throw InvalidImageContentException.
    A truncated plain raster still loads; the pixels never read keep the
    image's initial value.
  * Image.Load (non-generic) returns an 8-bit Rgb24 image; use
    Image.Load<Rgb48> or Image.Load<L16> (or LoadRawPixelBuffer with a
    16-bit layout) to keep 16-bit samples.

JxlEncoder (CodeBrix.Imaging.Formats.Jxl) — full detail in "JPEG XL (.jxl)"
    bool Lossless                          default false (lossy)
    float Distance                         default 1; 0 = lossless; up to 25
                                           (larger = smaller, lower quality)
    int? Quality                           0..100; overrides Distance;
                                           100 = lossless
    int Effort                             1..10, default 7; higher = smaller
                                           and much slower (see PERFORMANCE)
    bool AllowExpertEffort                 required for lossless Effort 11
    JxlProgressiveMode Progressive         None | Dc | Ac | Full (default None)
    bool? Modular                          null = automatic; true forces lossy
                                           Modular instead of VarDCT
    JxlTransparentColorMode TransparentColorMode   Preserve (default) | Clear
    float PhotonNoiseIso                   0 = off; simulated film grain
    bool NoiseModeling                     default false
    bool? Patches, Dots                    null = automatic by effort/distance
    int Resampling                         1 (default) | 2 | 4 | 8
    int FasterDecoding                     0..4, default 0
    bool? UseContainer                     null = container only when needed
    bool CompressMetadataBoxes             default true (Brotli)
    int BrotliEffort                       0..11, default 6
    JxlColorEncodingInfo ColorEncoding     null (default) = sRGB/gray, or the
                                           image's ICC profile; when set it
                                           wins over the profile (which is
                                           then not written); set
                                           JxlColorEncodingInfo.LinearSrgb for
                                           libjxl's linear-float convention
                                           (see COLOR, ICC AND HDR)

JxlDecoder
    bool IgnoreMetadata
    bool ApplyOrientation                  default true
    JxlTargetColor TargetColor             Auto (default) | Original | Srgb
                                           | LinearSrgb
    float TargetDisplayLuminance           0 (default) keeps the HDR range
    FrameDecodingMode DecodingMode         All | First (default All)
    uint MaxFrames                         default uint.MaxValue
    bool RenderSpotColors                  default true
    bool Coalesce                          default true (DecodeRaw only)
    long MaxPixels / MaxTotalPixels        default 100 million each
    long MaxDecodedPixels                  default one billion
    uint MaxCodedFrames                    default 10,000
    long MaxModularBytes                   default 2 GiB
    long MaxMetadataBytes                  default 64 MiB

================================================================================

RESIZE AND GEOMETRIC TRANSFORMS
===============================
All of these are extension methods on IImageProcessingContext in
CodeBrix.Imaging.Processing, i.e. they are used inside Mutate()/Clone().

MUTATE vs CLONE — the distinction that matters
----------------------------------------------
    public static void Mutate(this Image source,
                              Action<IImageProcessingContext> operation)
    public static void Mutate<TPixel>(this Image<TPixel> source,
                              Action<IImageProcessingContext> operation)
    public static void Mutate<TPixel>(this Image<TPixel> source,
                              Configuration configuration,
                              Action<IImageProcessingContext> operation)
    public static void Mutate<TPixel>(this Image<TPixel> source,
                              params IImageProcessor[] operations)

    public static Image Clone(this Image source,
                              Action<IImageProcessingContext> operation)
    public static Image<TPixel> Clone<TPixel>(this Image<TPixel> source,
                              Action<IImageProcessingContext> operation)
    public static Image<TPixel> Clone<TPixel>(this Image<TPixel> source,
                              Configuration configuration,
                              Action<IImageProcessingContext> operation)
    public static Image<TPixel> Clone<TPixel>(this Image<TPixel> source,
                              params IImageProcessor[] operations)

`Mutate` returns void and edits the receiver in place. `Clone` returns a NEW
image (which you must dispose) and leaves the receiver untouched. A Clone
given a Configuration builds the result with that configuration's allocator
and limits in every case, so a CreateSandboxed configuration bounds the clone
too, and result.GetConfiguration() is the configuration you passed. If the
operation throws, the partly built clone is released. Use Clone when you need
thumbnails or variants beside the original:

    using var original  = Image.Load("photo.jpg");
    using var thumbnail = original.Clone(x => x.Resize(200, 200));
    // original still has its full size

RESIZE
------
    Resize(int width, int height)
    Resize(int width, int height, bool compand)
    Resize(int width, int height, IResampler sampler)
    Resize(int width, int height, IResampler sampler, bool compand)
    Resize(Size size)
    Resize(Size size, bool compand)
    Resize(Size size, IResampler sampler, bool compand)
    Resize(int width, int height, IResampler sampler,
           Rectangle targetRectangle, bool compand)
    Resize(int width, int height, IResampler sampler,
           Rectangle sourceRectangle, Rectangle targetRectangle, bool compand)
    Resize(ResizeOptions options)

Passing 0 for one dimension preserves aspect ratio for that axis.

ResizeOptions (class, CodeBrix.Imaging.Processing):
    ResizeMode Mode                 default ResizeMode.Crop
    AnchorPositionMode Position     default AnchorPositionMode.Center
    PointF? CenterCoordinates
    Size Size
    IResampler Sampler              default KnownResamplers.Bicubic
    bool Compand                    default false
    Rectangle? TargetRectangle
    bool PremultiplyAlpha           default true
    Color PadColor

ResizeMode:        Crop, Pad, BoxPad, Max, Min, Stretch, Manual
AnchorPositionMode: Center, Top, Bottom, Left, Right, TopLeft, TopRight,
                   BottomRight, BottomLeft

KnownResamplers (static IResampler properties):
    Bicubic, Box, CatmullRom, Hermite, Lanczos2, Lanczos3, Lanczos5, Lanczos8,
    MitchellNetravali, NearestNeighbor, Robidoux, RobidouxSharp, Spline,
    Triangle, Welch

    image.Mutate(x => x.Resize(new ResizeOptions
    {
        Size = new Size(400, 400),
        Mode = ResizeMode.Pad,
        Position = AnchorPositionMode.Center,
        PadColor = Color.White,
        Sampler = KnownResamplers.Lanczos3
    }));

CROP, PAD AND ORIENTATION
-------------------------
    Crop(int width, int height)                     // from the top-left
    Crop(Rectangle cropRectangle)
    EntropyCrop()
    EntropyCrop(float threshold)
    Pad(int width, int height)                      // pads to a canvas size
    Pad(int width, int height, Color color)
    Flip(FlipMode flipMode)                         // None | Horizontal | Vertical
    Rotate(RotateMode rotateMode)                   // None | Rotate90 |
                                                    // Rotate180 | Rotate270
    Rotate(float degrees)                           // arbitrary angle, expands the canvas
    RotateFlip(RotateMode rotateMode, FlipMode flipMode)
    AutoOrient()                                    // applies the EXIF Orientation tag
    Skew(float degreesX, float degreesY)
    Skew(float degreesX, float degreesY, IResampler sampler)
    Swizzle<TSwizzler>(TSwizzler swizzler)          // TSwizzler : struct, ISwizzler

Rotate(90/180/270 as a float) and RotateMode.Rotate90/270 swap width and
height. Rotate(float) with an arbitrary angle grows the canvas to fit the
rotated bounds.

ARBITRARY TRANSFORMS
--------------------
    Transform(AffineTransformBuilder builder)
    Transform(AffineTransformBuilder builder, IResampler sampler)
    Transform(Rectangle sourceRectangle, AffineTransformBuilder builder,
              IResampler sampler)
    Transform(Rectangle sourceRectangle, Matrix3x2 transform,
              Size targetDimensions, IResampler sampler)
    Transform(ProjectiveTransformBuilder builder)
    Transform(ProjectiveTransformBuilder builder, IResampler sampler)
    Transform(Rectangle sourceRectangle, ProjectiveTransformBuilder builder,
              IResampler sampler)
    Transform(Rectangle sourceRectangle, Matrix4x4 transform,
              Size targetDimensions, IResampler sampler)

AffineTransformBuilder (2D affine, builds a Matrix3x2) — every method returns
the builder so calls chain, and each has a Prepend* and an Append* form:

    PrependRotationDegrees(float) / AppendRotationDegrees(float)
    PrependRotationDegrees(float, Vector2 origin) / Append...
    PrependRotationRadians(float) / AppendRotationRadians(float)
    PrependRotationRadians(float, Vector2 origin) / Append...
    PrependScale(float) / PrependScale(SizeF) / PrependScale(Vector2)
    AppendScale(float)  / AppendScale(SizeF)  / AppendScale(Vector2)
    PrependSkewDegrees(float x, float y) / ...(float, float, Vector2 origin)
    PrependSkewRadians(float x, float y) / ...(float, float, Vector2 origin)
    AppendSkewDegrees(...) / AppendSkewRadians(...)
    PrependTranslation(PointF) / PrependTranslation(Vector2)
    AppendTranslation(PointF)  / AppendTranslation(Vector2)
    PrependMatrix(Matrix3x2) / AppendMatrix(Matrix3x2)
    Matrix3x2 BuildMatrix(Size sourceSize)
    Matrix3x2 BuildMatrix(Rectangle sourceRectangle)

ProjectiveTransformBuilder (perspective, builds a Matrix4x4) has the same
Prepend/Append scale, skew, rotation, translation and matrix methods, plus:

    PrependTaper(TaperSide side, TaperCorner corner, float fraction)
    AppendTaper(TaperSide side, TaperCorner corner, float fraction)
    Matrix4x4 BuildMatrix(Size sourceSize)
    Matrix4x4 BuildMatrix(Rectangle sourceRectangle)

    TaperSide:   Left, Top, Right, Bottom
    TaperCorner: LeftOrTop, RightOrBottom, Both

    var builder = new AffineTransformBuilder()
        .AppendRotationDegrees(15f)
        .AppendScale(new SizeF(1.2f, 1.2f))
        .AppendTranslation(new PointF(20, 0));
    image.Mutate(x => x.Transform(builder, KnownResamplers.Bicubic));

Transform throws DegenerateTransformException
(CodeBrix.Imaging.Processing.Processors.Transforms) if the composed matrix
collapses the image to zero area.

================================================================================

IMAGE PROCESSING OPERATIONS
===========================
All operations below are IImageProcessingContext extension methods in
CodeBrix.Imaging.Processing, used inside Mutate()/Clone(). Almost every one
also has a `Rectangle rectangle` overload that restricts the effect to a
sub-region — those are listed once here rather than repeated per method.

COLOUR AND TONE FILTERS
-----------------------
    BlackWhite()                            BlackWhite(Rectangle)
    Grayscale()                             Grayscale(float amount)
    Grayscale(GrayscaleMode mode)           Grayscale(GrayscaleMode, float amount)
                                            (+ Rectangle overloads of all four)
    Invert()                                Invert(Rectangle)
    Sepia()                                 Sepia(float amount)
    Kodachrome()                            Polaroid()      Lomograph()
    Brightness(float amount)                // 1.0 = unchanged
    Contrast(float amount)                  // 1.0 = unchanged
    Saturate(float amount)                  // 1.0 = unchanged, 0 = greyscale
    Lightness(float amount)
    Hue(float degrees)
    Opacity(float amount)                   // 0..1
    ColorBlindness(ColorBlindnessMode mode)
    Filter(ColorMatrix matrix)              // arbitrary 5x4 colour matrix

    GrayscaleMode:      Bt709 (default), Bt601
    ColorBlindnessMode: Achromatomaly, Achromatopsia, Deuteranomaly,
                        Deuteranopia, Protanomaly, Protanopia, Tritanomaly,
                        Tritanopia

NOTE: the method is `Saturate`, not "Saturation".

KnownFilterMatrices (static, CodeBrix.Imaging.Processing) exposes the same
matrices for use with Filter(...):
    AchromatomalyFilter, AchromatopsiaFilter, DeuteranomalyFilter,
    DeuteranopiaFilter, ProtanomalyFilter, ProtanopiaFilter,
    TritanomalyFilter, TritanopiaFilter, BlackWhiteFilter, KodachromeFilter,
    LomographFilter, PolaroidFilter
and factory methods:
    CreateBrightnessFilter(float), CreateContrastFilter(float),
    CreateGrayscaleBt601Filter(float), CreateGrayscaleBt709Filter(float),
    CreateHueFilter(float), CreateInvertFilter(float),
    CreateOpacityFilter(float), CreateSaturateFilter(float),
    CreateLightnessFilter(float), CreateSepiaFilter(float)

    image.Mutate(x => x.Filter(KnownFilterMatrices.CreateSaturateFilter(1.4f)));

BLUR, SHARPEN AND CONVOLUTION
-----------------------------
    GaussianBlur()                    GaussianBlur(float sigma)
    GaussianSharpen()                 GaussianSharpen(float sigma)
    BoxBlur()                         BoxBlur(int radius)
    BokehBlur()                       BokehBlur(int radius, int components, float gamma)
    DetectEdges()                     // Sobel by default, grayscale = true
    DetectEdges(EdgeDetectorKernel kernel[, bool grayscale])
    DetectEdges(EdgeDetector2DKernel kernel[, bool grayscale])
    DetectEdges(EdgeDetectorCompassKernel kernel[, bool grayscale])

KnownEdgeDetectorKernels (CodeBrix.Imaging.Processing):
    EdgeDetector2DKernel:      Kayyali, Prewitt, RobertsCross, Scharr, Sobel
    EdgeDetectorKernel:        Laplacian3x3, Laplacian5x5, LaplacianOfGaussian
    EdgeDetectorCompassKernel: Kirsch, Robinson

    image.Mutate(x => x.DetectEdges(KnownEdgeDetectorKernels.Scharr, false));

EFFECTS
-------
    OilPaint()                        OilPaint(Rectangle)
    Pixelate()                        Pixelate(int size)
    Vignette()                        Vignette(Color)     Vignette(GraphicsOptions)
    Glow()                            Glow(Color)         Glow(float radius)
                                      Glow(GraphicsOptions)
    ProcessPixelRowsAsVector4(PixelRowOperation rowOperation)
    ProcessPixelRowsAsVector4(PixelRowOperation rowOperation,
                              PixelConversionModifiers modifiers)
    ProcessPixelRowsAsVector4(PixelRowOperation<Point> rowOperation)
    (+ Rectangle and modifier overloads of each)

    delegate void PixelRowOperation(Span<Vector4> span);
    delegate void PixelRowOperation<in T>(Span<Vector4> span, T value);

ProcessPixelRowsAsVector4 is the supported hook for a custom per-pixel effect
that still participates in the Mutate pipeline:

    image.Mutate(x => x.ProcessPixelRowsAsVector4(row =>
    {
        for (var i = 0; i < row.Length; i++)
        {
            row[i] = new Vector4(row[i].Z, row[i].Y, row[i].X, row[i].W);
        }
    }));

NORMALIZATION
-------------
    HistogramEqualization()
    HistogramEqualization(HistogramEqualizationOptions options)

HistogramEqualizationOptions:
    HistogramEqualizationMethod Method   Global (default) |
                                         AdaptiveTileInterpolation |
                                         AdaptiveSlidingWindow
    int LuminanceLevels                  default 256
    bool ClipHistogram                   default false
    int ClipLimit                        default 350
    int NumberOfTiles                    default 8

================================================================================

QUANTIZATION, DITHERING AND BINARIZATION
========================================

QUANTIZE
--------
    Quantize()                                   // KnownQuantizers.Octree
    Quantize(IQuantizer quantizer)
    Quantize(Rectangle rectangle)
    Quantize(IQuantizer quantizer, Rectangle rectangle)

KnownQuantizers (static IQuantizer, CodeBrix.Imaging.Processing):
    Octree   — adaptive octree palette (the default)
    Wu       — Xiaolin Wu's colour quantizer, usually the best quality
    WebSafe  — the fixed 216-colour web-safe palette
    Werner   — Werner's Nomenclature of Colours palette

Quantizer types (CodeBrix.Imaging.Processing.Processors.Quantization):
    OctreeQuantizer(), OctreeQuantizer(QuantizerOptions)
    WuQuantizer(), WuQuantizer(QuantizerOptions)
    PaletteQuantizer(ReadOnlyMemory<Color> palette)
    PaletteQuantizer(ReadOnlyMemory<Color> palette, QuantizerOptions options)
    WebSafePaletteQuantizer, WernerPaletteQuantizer
    All expose `QuantizerOptions Options { get; }` and
    `IQuantizer<TPixel> CreatePixelSpecificQuantizer<TPixel>(Configuration)`
    plus a (Configuration, QuantizerOptions) overload of the same.

QuantizerOptions:
    IDither Dither      default QuantizerConstants.DefaultDither
                        (= KnownDitherings.FloydSteinberg); set to null to
                        disable dithering
    float DitherScale   0..1
    int MaxColors       1..256

QuantizerConstants: MinColors = 1, MaxColors = 256, MinDitherScale = 0,
MaxDitherScale = 1, DefaultDither.

    image.Mutate(x => x.Quantize(new WuQuantizer(new QuantizerOptions
    {
        MaxColors = 64,
        Dither = KnownDitherings.Bayer8x8,
        DitherScale = 0.75f
    })));

    Color[] brand = { Color.Black, Color.White, Color.ParseHex("#1E88E5") };
    image.Mutate(x => x.Quantize(new PaletteQuantizer(brand)));

DITHER
------
    Dither()                                     // KnownDitherings.Bayer8x8
    Dither(IDither dither)
    Dither(IDither dither, float ditherScale)
    Dither(IDither dither, ReadOnlyMemory<Color> palette)
    Dither(IDither dither, float ditherScale, ReadOnlyMemory<Color> palette)
    (+ a Rectangle overload of each)

KnownDitherings (static IDither, CodeBrix.Imaging.Processing):
    Ordered:         Bayer2x2, Ordered3x3, Bayer4x4, Bayer8x8, Bayer16x16
    Error-diffusion: Atkinson, Burks, FloydSteinberg, JarvisJudiceNinke,
                     Sierra2, Sierra3, SierraLite, StevensonArce, Stucki

Built-in palettes usable as the `palette` argument:
    Color.WebSafePalette, Color.WernerPalette  (both ReadOnlyMemory<Color>)

BINARIZATION
------------
    BinaryThreshold(float threshold)                          // 0..1
    BinaryThreshold(float threshold, BinaryThresholdMode mode)
    BinaryThreshold(float threshold, Color upperColor, Color lowerColor)
    BinaryThreshold(float threshold, Color upperColor, Color lowerColor,
                    BinaryThresholdMode mode)
    (+ a Rectangle overload of each)

    BinaryDither(IDither dither)
    BinaryDither(IDither dither, Color upperColor, Color lowerColor)
    (+ Rectangle overloads; defaults are Color.White / Color.Black)

    AdaptiveThreshold()
    AdaptiveThreshold(float thresholdLimit)
    AdaptiveThreshold(Color upper, Color lower)
    AdaptiveThreshold(Color upper, Color lower, float thresholdLimit)
    AdaptiveThreshold(Color upper, Color lower, Rectangle rectangle)
    AdaptiveThreshold(Color upper, Color lower, float thresholdLimit,
                      Rectangle rectangle)

    BinaryThresholdMode: Luminance (default), Saturation, MaxChroma

    image.Mutate(x => x.BinaryThreshold(0.5f, BinaryThresholdMode.Luminance));

================================================================================

COMPOSITING AND OVERLAYS
========================

DRAWIMAGE — compositing one image onto another
----------------------------------------------
    DrawImage(Image image, float opacity)
    DrawImage(Image image, PixelColorBlendingMode colorBlending, float opacity)
    DrawImage(Image image, PixelColorBlendingMode colorBlending,
              PixelAlphaCompositionMode alphaComposition, float opacity)
    DrawImage(Image image, GraphicsOptions options)
    DrawImage(Image image, Point location, float opacity)
    DrawImage(Image image, Point location, PixelColorBlendingMode colorBlending,
              float opacity)
    DrawImage(Image image, Point location, PixelColorBlendingMode colorBlending,
              PixelAlphaCompositionMode alphaComposition, float opacity)
    DrawImage(Image image, Point location, GraphicsOptions options)

    using var background = Image.Load("bg.png");
    using var logo       = Image.Load("logo.png");
    background.Mutate(x => x.DrawImage(logo, new Point(20, 20), 0.85f));

PixelColorBlendingMode and PixelAlphaCompositionMode live in
CodeBrix.Imaging.PixelFormats.

BACKGROUND, GLOW AND VIGNETTE
-----------------------------
    BackgroundColor(Color color)
    BackgroundColor(Color color, Rectangle rectangle)
    BackgroundColor(GraphicsOptions options, Color color)
    BackgroundColor(GraphicsOptions options, Color color, Rectangle rectangle)

BackgroundColor fills the transparent areas underneath the existing pixels —
use it to flatten an image with alpha before saving to JPEG (which has no
alpha channel):

    image.Mutate(x => x.BackgroundColor(Color.White));
    image.Save("flat.jpg", new JpegEncoder { Quality = 90 });

GraphicsOptions (CodeBrix.Imaging) controls blending for the overlay
operations:
    bool Antialias                                  default true
    int AntialiasSubpixelDepth
    float BlendPercentage                           0..1
    PixelColorBlendingMode ColorBlendingMode        default Normal
    PixelAlphaCompositionMode AlphaCompositionMode  default SrcOver

Defaults can be set per pipeline or per configuration:

    context.SetGraphicsOptions(o => o.Antialias = false);
    configuration.SetGraphicsOptions(new GraphicsOptions { BlendPercentage = 0.5f });
    var current = context.GetGraphicsOptions();

================================================================================

PIXEL ACCESS
============
Three levels, cheapest-to-safest first.

1. THE INDEXER (simple, per-pixel, bounds-checked)
--------------------------------------------------
`Image<TPixel>` and `ImageFrame<TPixel>` both expose:

    public TPixel this[int x, int y] { get; set; }

    using var image = new Image<Rgba32>(64, 64);
    image[10, 20] = new Rgba32(255, 0, 0, 255);
    var pixel = image[10, 20];

The indexer is only on the GENERIC type. If you have a non-generic `Image`,
call `CloneAs<Rgba32>()` (or load with `Image.Load<Rgba32>`) first.

2. PROCESSPIXELROWS (fast, row-at-a-time, safe)
-----------------------------------------------
    public void ProcessPixelRows(PixelAccessorAction<TPixel> processPixels)
    public void ProcessPixelRows<TPixel2>(Image<TPixel2> image2,
                          PixelAccessorAction<TPixel, TPixel2> processPixels)
    public void ProcessPixelRows<TPixel2, TPixel3>(Image<TPixel2> image2,
                          Image<TPixel3> image3,
                          PixelAccessorAction<TPixel, TPixel2, TPixel3> processPixels)

The same three methods exist on ImageFrame<TPixel>.

    public ref struct PixelAccessor<TPixel>
    {
        public int Width { get; }
        public int Height { get; }
        public Span<TPixel> GetRowSpan(int rowIndex);
    }

    image.ProcessPixelRows(accessor =>
    {
        for (var y = 0; y < accessor.Height; y++)
        {
            var row = accessor.GetRowSpan(y);
            for (var x = 0; x < row.Length; x++)
            {
                row[x].A = 128;
            }
        }
    });

The buffer is pinned for the duration of the callback. Do NOT let the
PixelAccessor or any Span escape the callback, and do not resize the image
inside it.

3. BULK COPY AND DANGEROUS ACCESS
---------------------------------
    public void CopyPixelDataTo(Span<TPixel> destination)
    public void CopyPixelDataTo(Span<byte> destination)
    public bool DangerousTryGetSinglePixelMemory(out Memory<TPixel> memory)

    // CodeBrix.Imaging.Processing:
    public static Buffer2D<ulong> CalculateIntegralImage<TPixel>(
        this Image<TPixel> source)

    // CodeBrix.Imaging.Advanced:
    public static Memory<TPixel> DangerousGetPixelRowMemory<TPixel>(
        this Image<TPixel> source, int rowIndex)
    public static Memory<TPixel> DangerousGetPixelRowMemory<TPixel>(
        this ImageFrame<TPixel> source, int rowIndex)
    public static IMemoryGroup<TPixel> GetPixelMemoryGroup<TPixel>(
        this Image<TPixel> source)

`DangerousTryGetSinglePixelMemory` succeeds only when the backing buffer is
contiguous; set `Configuration.PreferContiguousImageBuffers = true` (on a
non-global Configuration instance, not Configuration.Default) before loading
if you need that. Disposing or leaking the image while still holding the
returned Memory/Span can corrupt memory.
`DangerousGetPixelRowMemory` throws ArgumentOutOfRangeException for an
out-of-range row index.

4. HANDING PIXELS TO A GRAPHICS LIBRARY (RawPixelBuffer)
-------------------------------------------------------
To give decoded pixels to a native graphics library - Skia through
CodeBrix.GraphicsCore or SkiaSharp, a GPU texture upload, a UI framework's
bitmap - use RawPixelBuffer (namespace CodeBrix.Imaging.PixelFormats). It is
plain bytes plus everything needed to read them correctly, so the three usual
mistakes (wrong alpha type, assuming the image is one contiguous block, losing
the colour profile) cannot happen. CodeBrix.Imaging itself has no dependency
on any graphics library.

    // Out of Imaging (instance methods on Image / Image<TPixel>):
    public RawPixelBuffer ToRawPixelBuffer(
        RawPixelLayout layout = RawPixelLayout.Rgba8888)        // first frame
    public RawPixelBuffer ToRawPixelBuffer(int frameIndex,
        RawPixelLayout layout = RawPixelLayout.Rgba8888)        // any frame
    // Decode any supported format straight to a buffer (first frame):
    public static RawPixelBuffer Image.LoadRawPixelBuffer(string path,
        RawPixelLayout layout = RawPixelLayout.Rgba8888)
    public static RawPixelBuffer Image.LoadRawPixelBuffer(Stream stream,
        RawPixelLayout layout = RawPixelLayout.Rgba8888)
    //   (both also with a leading Configuration parameter)

    // Back into Imaging (padded rows, premultiplied or opaque pixels):
    public static Image<TPixel> Image.LoadPixelData<TPixel>(
        RawPixelBuffer buffer, IImageFormat expectedFormat = null)
    //   (also with a leading Configuration parameter)

    public sealed class RawPixelBuffer
    {
        public RawPixelBuffer(byte[] pixels, int width, int height,
            int rowBytes, RawPixelLayout layout,
            PixelAlphaRepresentation alpha, byte[] iccProfile = null)
        public byte[] Pixels { get; }        // used as given, not copied
        public int Width { get; }
        public int Height { get; }
        public int RowBytes { get; }         // stride; row y at y * RowBytes
        public int BytesPerPixel { get; }    // 4, 8 or 16
        public RawPixelLayout Layout { get; }
        public PixelAlphaRepresentation Alpha { get; }
        public byte[] IccProfile { get; }    // null = sRGB
        public static int GetBytesPerPixel(RawPixelLayout layout)
    }

A buffer made by CodeBrix.Imaging always has tightly packed rows (RowBytes =
Width * BytesPerPixel, top row first, even when the image is stored in
several memory blocks), straight alpha (PixelAlphaRepresentation.Unassociated)
and the ICC profile bytes: image.Metadata.IccProfile, or when that is null
the exported frame's Metadata.IccProfile, or null when neither has one (the
samples are then sRGB).
Any pixel type converts to any layout; a type with no alpha comes out opaque.
The buffer owns its own copy of the pixels. A PNG, JPEG, WebP, TIFF or JPEG
XL file with an embedded profile, and a view transform's Display P3 output,
give a buffer that carries the profile.

ToRawPixelBuffer copies the pixels as they are and always labels them
Unassociated; it never inspects the values to guess. Pixels you know are
premultiplied (for example view-transform output made with
AlphaOutput.Premultiplied) must be handed over through a RawPixelBuffer you
construct with PixelAlphaRepresentation.Associated (see VIEW TRANSFORMS).

The RawPixelLayout member names are Skia's SKColorType names, so the mapping
is one-to-one:

    RawPixelLayout  channels in memory         Imaging type  SKColorType
    Rgba8888        R,G,B,A 8-bit (0..255)     Rgba32        Rgba8888
    Bgra8888        B,G,R,A 8-bit (0..255)     Bgra32        Bgra8888
    Rgba16161616    R,G,B,A 16-bit (0..65535)  Rgba64        Rgba16161616
    RgbaF32         R,G,B,A float (0..1)       RgbaVector    RgbaF32

    PixelAlphaRepresentation   SKAlphaType
    Unassociated (straight)    Unpremul
    Associated (premultiplied) Premul
    None (opaque)              Opaque

Multi-byte channels are in the machine's native byte order, as Skia expects.
Use Rgba8888 unless more than 8 bits per channel must survive (16-bit PNG,
TIFF or PBM/PGM/PPM, HDR JPEG XL): then Rgba16161616 or RgbaF32.
LoadRawPixelBuffer decodes at the precision of the layout you ask for: with
Rgba16161616 it decodes as Rgba64 and with RgbaF32 as RgbaVector, so 16-bit
and float sources keep every bit (the temporary decoded image then takes 8
or 16 bytes per pixel for each decoded frame); the 8-bit layouts use the
format's default decode. ToRawPixelBuffer can only hand on what the image
holds: the non-generic Image.Load returns an 8-bit image for TIFF, PBM and
JPEG XL files, so load those with Image.Load<Rgba64> (or
Image.Load<RgbaVector>) first when the extra precision matters.

Into CodeBrix.GraphicsCore (namespace CodeBrix.GraphicsCore.Skia; the same
code works with SkiaSharp):

    RawPixelBuffer px = Image.LoadRawPixelBuffer("scan.tiff");
    var info = new SKImageInfo(px.Width, px.Height, SKColorType.Rgba8888,
        SKAlphaType.Unpremul,
        px.IccProfile == null ? null : SKColorSpace.CreateIcc(px.IccProfile));
    using SKImage image = SKImage.FromPixelCopy(info, px.Pixels, px.RowBytes);

This is also how a GraphicsCore application shows formats Skia cannot decode
itself: TIFF, TGA, PBM and JPEG XL. EXIF orientation is not applied (Skia's
own decoders do not apply it either); call image.Mutate(x => x.AutoOrient())
before ToRawPixelBuffer when it matters.

Back from Skia (pixels read from a surface are usually premultiplied, and a
bitmap's rows may be padded):

    var back = new RawPixelBuffer(bitmap.Bytes, bitmap.Width, bitmap.Height,
        bitmap.RowBytes, RawPixelLayout.Rgba8888,
        PixelAlphaRepresentation.Associated);
    using Image<Rgba32> copy = Image.LoadPixelData<Rgba32>(back);

LoadPixelData converts premultiplied pixels to straight alpha (rounded to
nearest; a fully transparent pixel becomes 0,0,0,0), forces alpha to opaque
for PixelAlphaRepresentation.None, skips row padding, converts to TPixel, and
sets the buffer's ICC profile on the image. The RawPixelBuffer constructor
throws ArgumentNullException for null pixels, ArgumentOutOfRangeException for
a non-positive size, a row shorter than Width * BytesPerPixel or an undefined
layout/alpha value, and ArgumentException when the array is too short.

================================================================================

PIXEL FORMATS
=============
`Image<TPixel>` is generic over the pixel structs below, all in
CodeBrix.Imaging.PixelFormats and all implementing IPixel<TPixel> (most also
IPackedVector<TPacked>). This is far more than the Rgba32/Rgb24 pair most code
uses — pick the narrowest one that carries the data you actually have.

8-BIT-PER-CHANNEL COLOUR
    Rgba32     32 bpp  R,G,B,A byte order. The default and the one most APIs
                       (LoadPixelDataFromBgra, ImageGlyphRenderer) work in.
    Rgb24      24 bpp  R,G,B — no alpha, 25% less memory than Rgba32.
    Bgra32     32 bpp  B,G,R,A — binary compatible with
                       System.Drawing.Imaging.PixelFormat.Format32bppArgb, so
                       it round-trips through LockBits buffers byte for byte.
    Bgr24      24 bpp  B,G,R.
    Argb32     32 bpp  A,R,G,B.
    Abgr32     32 bpp  A,B,G,R.
    Byte4      32 bpp  four raw bytes 0..255 (not normalized colour).

GREYSCALE AND ALPHA-ONLY
    L8          8 bpp  single 8-bit luminance.
    L16        16 bpp  single 16-bit luminance.
    La16       16 bpp  8-bit luminance + 8-bit alpha.
    La32       32 bpp  16-bit luminance + 16-bit alpha.
    A8          8 bpp  alpha only.

16-BIT-PER-CHANNEL AND HDR
    Rgb48      48 bpp  three 16-bit channels.
    Rgba64     64 bpp  four 16-bit channels.
    Rg32       32 bpp  two 16-bit normalized channels.
    RgbaVector 128 bpp four 32-bit floats, unpacked; the widest-gamut option.
    HalfSingle  16 bpp one 16-bit float.
    HalfVector2 32 bpp two 16-bit floats.
    HalfVector4 64 bpp four 16-bit floats.

PACKED / LOW-BIT-DEPTH
    Bgr565     16 bpp  5-6-5.
    Bgra4444   16 bpp  4-4-4-4.
    Bgra5551   16 bpp  5-5-5-1.
    Rgba1010102 32 bpp 10-10-10-2.

SIGNED / NON-COLOUR DATA
    NormalizedByte2, NormalizedByte4     signed normalized -1..1, 8 bit
    NormalizedShort2, NormalizedShort4   signed normalized -1..1, 16 bit
    Short2, Short4                       signed 16-bit integers

Every struct offers the same shape (shown for Rgba32):

    public Rgba32(byte r, byte g, byte b)
    public Rgba32(byte r, byte g, byte b, byte a)
    public Rgba32(float r, float g, float b, float a = 1)
    public Rgba32(Vector3 vector)
    public Rgba32(Vector4 vector)
    public Rgba32(uint packed)
    public byte R, G, B, A;                       // public mutable fields
    public uint PackedValue { get; set; }
    public uint Rgba { get; set; }
    public Rgb24 Rgb { get; set; }
    public static Rgba32 ParseHex(string hex)
    public static bool TryParseHex(string hex, out Rgba32 result)
    public readonly string ToHex()
    public void FromVector4(Vector4) / public readonly Vector4 ToVector4()
    public void FromScaledVector4(Vector4) / ToScaledVector4()
    public void FromRgba32/FromBgra32/FromArgb32/FromAbgr32/FromRgb24/
                FromBgr24/FromL8/FromL16/FromLa16/FromLa32/FromRgb48/
                FromRgba64/FromBgra5551(...)
    public static implicit operator Color(Rgba32)
    public static implicit operator Rgba32(Color)

Converting between pixel formats is a whole-image Clone:

    using var wide   = Image.Load<Rgba64>("scan.tiff");
    using var narrow = wide.CloneAs<Rgb24>();

Pixel type metadata at runtime:

    PixelTypeInfo info = image.PixelType;
    int bpp = info.BitsPerPixel;                       // 32 for Rgba32
    PixelAlphaRepresentation? a = info.AlphaRepresentation;

================================================================================

COLOR API
=========
`Color` (CodeBrix.Imaging) is a pixel-format-independent colour value.

    public static Color FromRgba(byte r, byte g, byte b, byte a)
    public static Color FromRgb(byte r, byte g, byte b)
    public static Color FromArgb(int argb)
    public static Color FromArgb(int r, int g, int b)
    public static Color FromArgb(int a, int r, int g, int b)
    public static Color FromArgb(int a, Color c)
    public static Color FromPixel<TPixel>(TPixel pixel)
    public static Color ParseHex(string hex)
    public static bool TryParseHex(string hex, out Color result)
    public static Color Parse(string input)
    public static bool TryParse(string input, out Color result)
    public Color WithAlpha(float alpha)            // 0..1, returns a new value
    public string ToHex()
    public TPixel ToPixel<TPixel>()
    public static void ToPixel<TPixel>(Configuration configuration,
                                       ReadOnlySpan<Color> source,
                                       Span<TPixel> destination)
    public static explicit operator Vector4(Color)
    public static explicit operator Color(Vector4)

Hex parsing accepts 3, 4, 6 or 8 hex digits, with or without a leading '#'.
3/4-digit forms are expanded (F0A -> FF00AA), 6-digit forms get an opaque
alpha appended.

    Color.ParseHex("#FF0000");   // opaque red
    Color.ParseHex("0000FF");    // opaque blue
    Color.ParseHex("FFF");       // opaque white
    Color.ParseHex("#00FF00FF"); // opaque green (RGBA order)

`Color.Parse` first tries the W3C named colours (case-INSENSITIVE) and
falls back to hex parsing, so both of these work:

    Color.Parse("Red");
    Color.Parse("rebeccapurple");   // any named colour, any casing
    Color.Parse("#336699");

Color declares a constant for every W3C named colour (AliceBlue ...
YellowGreen, including Transparent and RebeccaPurple) — all of them
resolvable by Color.Parse — plus `Color.Empty` (fully transparent black),
which is a constant only and is NOT in the name lookup. There are also two
ready-made palettes:

    ReadOnlyMemory<Color> Color.WebSafePalette
    ReadOnlyMemory<Color> Color.WernerPalette

Color and the pixel structs interconvert freely:

    Rgba32 px = Color.Red;                      // implicit
    Color   c = new Rgba32(0, 128, 255, 255);   // implicit
    Bgra32 b  = Color.Red.ToPixel<Bgra32>();

================================================================================

COLOR SPACES
============
CodeBrix.Imaging.ColorSpaces provides the strongly typed colour-space structs
CieLab, CieLch, CieLchuv, CieLuv, CieXyy, CieXyz, Cmyk, Hsl, Hsv, HunterLab,
LinearRgb, Lms, Rgb and YCbCr, plus Illuminants and RgbWorkingSpaces.

`ColorSpaceConverter` (CodeBrix.Imaging.ColorSpaces.Conversion) converts
between all of them, with ToCieLab, ToCieLch, ToCieLchuv, ToCieLuv, ToCieXyy,
ToCieXyz, ToCmyk, ToHsl, ToHsv, ToHunterLab, ToLinearRgb, ToLms, ToRgb and
ToYCbCr overloads for each source type.

    public ColorSpaceConverter()
    public ColorSpaceConverter(ColorSpaceConverterOptions options)

ColorSpaceConverterOptions:
    CieXyz WhitePoint, TargetLuvWhitePoint, TargetLabWhitePoint,
           TargetHunterLabWhitePoint
    RgbWorkingSpace TargetRgbWorkingSpace
    IChromaticAdaptation ChromaticAdaptation      default VonKriesChromaticAdaptation
    Matrix4x4 LmsAdaptationMatrix

    var converter = new ColorSpaceConverter();
    var lab = converter.ToCieLab(new Rgb(0.2f, 0.5f, 0.9f));

Companding helpers (SRgbCompanding, GammaCompanding, LCompanding,
Rec709Companding, Rec2020Companding) live in
CodeBrix.Imaging.ColorSpaces.Companding.

================================================================================

TEXT AND FONT RENDERING
=======================
READ THIS FIRST. Two rules decide whether your code compiles:

  1. The using directives are
         using CodeBrix.Imaging.Fonts;            // Font, SystemFonts, TextOptions
         using CodeBrix.Imaging.Fonts.Rendering;  // DrawText, MeasureText
     Text rendering is NOT under a `CodeBrix.Imaging.Drawing` namespace.
     That namespace is not part of this package; it ships in the separate
     CodeBrix.Imaging.Drawing NuGet packages and does not do text rendering.

  2. DrawText is an extension method ON THE IMAGE, not on the Mutate()
     processing context:
         image.DrawText("hello", font, Color.White, 10f, 10f);      // CORRECT
         image.Mutate(x => x.DrawText(...));                        // WRONG —
                                                                    // does not compile

DRAWTEXT OVERLOADS (TextRenderingExtensions)
--------------------------------------------
    public static Image DrawText(this Image image, string text, Font font,
        Color color, Vector2 location, bool forceMonoColor = false)
    public static Image DrawText(this Image image, string text, Font font,
        Color color, float x, float y, bool forceMonoColor = false)
    public static Image DrawText(this Image image, string text,
        TextOptions options, Color color)

    public static Image<TPixel> DrawText<TPixel>(this Image<TPixel> image,
        string text, Font font, TPixel color, Vector2 location,
        bool forceMonoColor = false)
    public static Image<TPixel> DrawText<TPixel>(this Image<TPixel> image,
        string text, Font font, TPixel color, float x, float y,
        bool forceMonoColor = false)
    public static Image<TPixel> DrawText<TPixel>(this Image<TPixel> image,
        string text, TextOptions options, TPixel color)
    public static Image<TPixel> DrawText<TPixel>(this Image<TPixel> image,
        string text, Font font, Color color, Vector2 location,
        bool forceMonoColor = false)
    public static Image<TPixel> DrawText<TPixel>(this Image<TPixel> image,
        string text, TextOptions options, Color color)

Every overload returns the same image instance so calls chain. `text` that is
null or empty is a no-op; a null image or null font/options throws
ArgumentNullException. The non-generic Image overloads recover the pixel type
internally through the visitor pattern, so you do not need to know it.

`forceMonoColor` only matters for colour fonts (COLR/CPAL, e.g. an emoji
font): false (the default) renders the font's own glyph colours, true forces
the colour you passed.

MEASURING
---------
    // Plain static methods on TextRenderingExtensions, NOT extension methods:
    // call TextRenderingExtensions.MeasureText(text, font).
    public static FontRectangle MeasureText(string text, Font font)
    public static FontRectangle MeasureText(string text, TextOptions options)

    // CodeBrix.Imaging.Fonts.TextMeasurer — the full measurement API:
    public static FontRectangle Measure(string text, TextOptions options)
    public static FontRectangle Measure(ReadOnlySpan<char> text, TextOptions options)
    public static FontRectangle MeasureBounds(string text, TextOptions options)
    public static FontRectangle MeasureBounds(ReadOnlySpan<char> text,
                                              TextOptions options)
    public static bool TryMeasureCharacterDimensions(string text,
        TextOptions options, out GlyphBounds[] characterBounds)
    public static bool TryMeasureCharacterBounds(string text,
        TextOptions options, out GlyphBounds[] characterBounds)
    public static int CountLines(string text, TextOptions options)

`Measure` returns the advance-based size; `MeasureBounds` returns the tight
ink bounds. FontRectangle is a readonly struct with X, Y, Width, Height,
Location, Size, Left, Top, Right, Bottom, IsEmpty, plus Empty, FromLTRB,
Center, Intersect, Inflate, Union, Transform, Contains and Deconstruct.

FONTS
-----
SystemFonts (static, CodeBrix.Imaging.Fonts):
    public static IReadOnlySystemFontCollection Collection { get; }
    public static IEnumerable<FontFamily> Families { get; }
    public static FontFamily Get(string name)
    public static FontFamily Get(string fontFamily, CultureInfo culture)
    public static bool TryGet(string fontFamily, out FontFamily family)
    public static bool TryGet(string fontFamily, CultureInfo culture,
                              out FontFamily family)
    public static Font CreateFont(string name, float size)
    public static Font CreateFont(string name, float size, FontStyle style)
    public static Font CreateFont(string name, CultureInfo culture, float size)
    public static Font CreateFont(string name, CultureInfo culture, float size,
                                  FontStyle style)
    public static IEnumerable<FontFamily> GetByCulture(CultureInfo culture)

FontCollection (embed your own fonts — the reliable option):
    public FontCollection()
    public FontFamily Add(string path)
    public FontFamily Add(string path, out FontDescription description)
    public FontFamily Add(Stream stream)
    public FontFamily Add(Stream stream, out FontDescription description)
    public FontFamily Add(string path, CultureInfo culture)
    public FontFamily Add(Stream stream, CultureInfo culture)
    public IEnumerable<FontFamily> AddCollection(string path)     // .ttc
    public IEnumerable<FontFamily> AddCollection(Stream stream)
    public FontFamily Get(string name)
    public FontFamily Get(string name, CultureInfo culture)
    public bool TryGet(string name, out FontFamily family)
    public IEnumerable<FontFamily> GetByCulture(CultureInfo culture)
    public bool UseLegacyEmptyGlyphLayout { get; init; }  // see EMPTY GLYPHS
    // extension methods (CodeBrix.Imaging.Fonts):
    public static FontCollection AddSystemFonts(this FontCollection collection)
    public static FontCollection AddSystemFonts(this FontCollection collection,
                                                Predicate<FontMetrics> match)

FontFamily:
    public string Name { get; }
    public CultureInfo Culture { get; }
    public Font CreateFont(float size)
    public Font CreateFont(float size, FontStyle style)
    public IEnumerable<FontStyle> GetAvailableStyles()
    public bool TryGetPaths(out IEnumerable<string> paths)
    public static FontFamily GetFontByName(string name)

Font:
    public Font(FontFamily family, float size)
    public Font(FontFamily family, float size, FontStyle style)
    public Font(string name, float size, FontStyle style)
    public Font(Font prototype, float size)                  // prototype pattern
    public Font(Font prototype, FontStyle style)
    public Font(Font prototype, float size, FontStyle style)
    public FontFamily Family { get; }
    public string Name { get; }
    public float Size { get; }
    public FontMetrics FontMetrics { get; }
    public bool IsBold / IsItalic / IsUnderline / IsStrikeout { get; }
    public bool IsColorFont { get; }
    public ColorFontFormat ColorFormat { get; }
    public bool TryGetPath(out string path)
    public IEnumerable<Glyph> GetGlyphs(CodePoint codePoint,
                                        ColorFontSupport support)
    public IEnumerable<Glyph> GetGlyphs(CodePoint codePoint,
                                        TextAttributes textAttributes,
                                        ColorFontSupport support)

    // Variable fonts (see VARIABLE FONTS below):
    public Font(FontFamily family, float size, FontStyle style,
                IEnumerable<FontVariation> variations)
    public Font(Font prototype, IEnumerable<FontVariation> variations)
    public IReadOnlyList<FontVariation> Variations { get; }   // as given
    public IReadOnlyList<FontVariationAxis> VariationAxes { get; }
    public IReadOnlyList<FontNamedInstance> NamedInstances { get; }

    // One glyph by id (see SHAPED GLYPHS below):
    public bool TryGetGlyphMetrics(ushort glyphId, out GlyphMetrics metrics)
    public bool RenderGlyphOutline(ushort glyphId, IGlyphRenderer renderer,
                                   Vector2 origin, float dpi)

FontMetrics (font units): UnitsPerEm, Ascender, Descender, LineGap,
LineHeight, AdvanceWidthMax, AdvanceHeightMax, XHeight, CapHeight,
Underline/Strikeout position and size, Subscript*/Superscript* sizes and
offsets, ItalicAngle, Description, plus VariationAxes, NamedInstances and
Variations (the axis values an instance was made at; empty otherwise).
XHeight and CapHeight come from the OS/2 table and are zero when the font
does not record them.

    (ColorFontFormat is in CodeBrix.Imaging.Fonts; CodePoint is in
     CodeBrix.Imaging.Fonts.Unicode.)

FontStyle is a [Flags] enum: Regular, Bold, Italic, BoldItalic, Underline,
Strikeout.

Supported font files: TrueType (.ttf), CFF/Type2 and CFF2 outlines (.otf),
variable fonts of both outline kinds (any instance, see VARIABLE FONTS),
colour (COLR/CPAL) fonts, WOFF and WOFF2, and TrueType collections (.ttc)
via AddCollection.

EMPTY GLYPHS (SPACES) AND THE LEGACY LAYOUT SWITCH
--------------------------------------------------
An empty glyph - the space, the no-break space, thin spaces and any other
glyph without an outline - has NO INK: a zero box at its origin, with its
advance and side bearing from the font's horizontal metrics. It never raises
the line and adds nothing to MeasureBounds or its character bounds beyond a
zero-height strip, one advance wide, on the baseline (as CFF fonts always
did). Layout is the same whatever the font was asked for before.

Earlier versions laid out empty glyphs of TrueType fonts differently and in
an ORDER-DEPENDENT way: the first empty glyph a font resolved got the box of
glyph 0 (.notdef), every later one the font's whole bounding box. With a font
whose bounding box reaches above its ascender (Roboto), a line containing
such a glyph dropped by that difference (0.128 em for Roboto: about 2 px at
16 pt, 6 px at 48 pt), and MeasureBounds / Measure / character bounds of
text with spaces were inflated. Which texts were affected depended on the
history of the font object.

    // Reproduces the layout of earlier versions (for output pinned with them):
    var fonts = new FontCollection { UseLegacyEmptyGlyphLayout = true };
    var family = fonts.Add("fonts/Roboto-Regular.ttf");

UseLegacyEmptyGlyphLayout (FontCollection, init-only, default false) applies
to every font that collection loads (Add, AddCollection, AddSystemFonts - a
legacy collection loads its own copies of the system fonts). It is a property
of the collection, not of TextOptions, because the old behaviour lived in
per-font state that every call shares: with it, output is identical to the
earlier versions, including the order dependence, provided the same calls
are made in the same order. It cannot be set on SystemFonts; use
new FontCollection { UseLegacyEmptyGlyphLayout = true }.AddSystemFonts().
CFF fonts are unaffected either way, and variation instances always use the
current rule.

MIGRATION NOTE for consumers that compare rendered or measured text against
stored output: with the current default, rendered PIXELS of text whose only
empty glyph is the ordinary space are unchanged in practice (the space was
the font's first empty glyph). What changes: MeasureBounds, Measure and
character bounds of text containing spaces (now ink only), and the baseline
of text in which a font met a second kind of empty glyph (no-break or thin
space, tab, ...) - it now sits where a fresh font put it. Re-baseline those
references, or create the collection with UseLegacyEmptyGlyphLayout = true
to keep them.

VARIABLE FONTS
--------------
A variable font loaded the usual way is drawn at its DEFAULT instance and
behaves exactly like a static font: nothing changes unless you ask for an
instance. Ask for one by giving axis values when you create the Font:

    var family = new FontCollection().Add("fonts/Roboto.ttf");   // variable
    foreach (var axis in family.CreateFont(12).VariationAxes)
        Console.WriteLine(axis);              // "wght 100..900 (default 400)"

    var bold = new Font(family, 24, FontStyle.Regular,
        new[] { FontVariation.Weight(700) });
    var condensedLight = new Font(bold, new[] {
        FontVariation.Weight(300), FontVariation.Width(80) });
    var display = new Font(family, 24, FontStyle.Regular,
        new[] { new FontVariation("opsz", 48) });

    image.DrawText("Bold from a variable font", bold, Color.Black, 10, 10);

FontVariation (readonly struct): Tag (four printable ASCII characters,
validated), Value in the axis's own user units - the numbers the font's
documentation and CSS font-variation-settings use (wght 700, wdth 87.5),
NOT normalized -1..1 values. Helpers: Weight (wght), Width (wdth),
Slant (slnt), Italic (ital), OpticalSize (opsz).
FontVariationAxis: Tag, Name (from the font's name table), MinValue,
DefaultValue, MaxValue, IsHidden, Clamp(value).
FontNamedInstance: Name (e.g. "Bold"), PostScriptName (may be null),
Coordinates - pass them straight to new Font(prototype, coordinates).

Rules:
  * Values outside an axis's range are clamped to it; tags the font has no
    axis for are ignored; a later value for the same tag wins; axes you leave
    out keep their default. Font.Variations is what you passed,
    Font.FontMetrics.Variations what was applied.
  * A non-variable font, or values that land on the default instance, give
    exactly the font without variations (the very same FontMetrics object).
  * Instances are cached per font and per resulting coordinates, so creating
    many Font objects at the same axis values is cheap.
  * Everything uses the instance: outlines, advances and side bearings
    (HVAR, or the glyph's phantom points), font-wide metrics (MVAR: ascender,
    descender, line gap, x-height, cap height, underline, strikeout,
    sub/superscript), kerning and mark positioning (GPOS VariationIndex
    deltas from the GDEF variation store), measuring (TextMeasurer), layout,
    TextShaper and DrawText. Vertical advances take VVAR deltas when the font
    has vertical metrics.
  * Axis values are normalized with the font's avar table, as the OpenType
    specification describes. TrueType outlines take gvar deltas (including
    the interpolation of untouched points and composite component offsets);
    CFF2 outlines evaluate blend/vsindex against the font's variation store.
  * The prototype constructors (new Font(font, size), new Font(font, style),
    new Font(font, size, style)) keep the prototype's variations.

Limits:
  * Instances are drawn UNHINTED: any HintingMode other than None is ignored
    for an instance (the hinting programs are written for the default
    outlines, and 'cvar' is not applied). The default instance hints as
    before.
  * GSUB/GPOS FeatureVariations (glyph swaps at given axis ranges) are not
    applied: the default substitutions are used at every instance.
  * COLR v1 variable paint values are not varied (the layer glyphs' outlines
    are), and avar version 2's extra mapping is not read.
  * In a WOFF2 file, composite glyphs keep their default outline at an
    instance (their advances still vary); simple glyphs vary normally.
  * Advances, side bearings, kerning and font-wide metrics are rounded to
    whole font units, as GlyphMetrics and FontMetrics store integers;
    outline points keep their fractional positions.
  * Fallback fonts (TextOptions.FallbackFontFamilies) are used at their
    default instance. Give a TextRun its own varied Font to vary a range.
  * Instances lay out empty glyphs with the current rule even in a
    collection created with UseLegacyEmptyGlyphLayout.

TEXTOPTIONS — LAYOUT CONTROL
----------------------------
    public TextOptions(Font font)
    public TextOptions(TextOptions options)          // copy constructor

    Font Font                                  { get; set; }
    IReadOnlyList<FontFamily> FallbackFontFamilies   default empty
    float Dpi
    float TabWidth
    HintingMode HintingMode                    None | HintY | HintXY
    float LineSpacing
    Vector2 Origin                             default Vector2.Zero
    float WrappingLength                       default -1 (no wrapping)
    WordBreaking WordBreaking                  Normal | BreakAll | KeepAll
    TextDirection TextDirection                LeftToRight | RightToLeft |
                                               Auto (default)
    TextAlignment TextAlignment                Start | End | Center
    TextJustification TextJustification        None | InterWord | InterCharacter
    HorizontalAlignment HorizontalAlignment    Left | Right | Center
    VerticalAlignment VerticalAlignment        Top | Center | Bottom
    LayoutMode LayoutMode                      HorizontalTopBottom |
                                               HorizontalBottomTop |
                                               VerticalLeftRight |
                                               VerticalRightLeft
    KerningMode KerningMode                    Normal | None | Auto
    ColorFontSupport ColorFontSupport          None | MicrosoftColrFormat
                                               (default MicrosoftColrFormat)
    IReadOnlyList<Tag> FeatureTags             OpenType feature tags; Tag is in
                                               CodeBrix.Imaging.Fonts
                                               .Tables.AdvancedTypographic
    IReadOnlyList<TextRun> TextRuns            per-range font/decoration

TextRun (mixed formatting inside one string):
    int Start, int End
    Font Font
    TextAttributes TextAttributes
    TextDecorations TextDecorations            None | Underline | Strikeout |
                                               Overline
    public ReadOnlySpan<char> Slice(ReadOnlySpan<char> text)

Start and End are grapheme indices, and End is EXCLUSIVE ("ab" with one run
Start = 0, End = 1 covers only "a"). Graphemes no run covers - before,
between or after the runs, however few - use TextOptions.Font, as does a run
whose Font is null. Where runs overlap, the later-starting run wins (for
equal Start, the later run in the list). Runs that start at or after the end
of the text are ignored; a run with End <= Start or a negative index throws
ArgumentOutOfRangeException. Measuring and rendering never change the runs,
so one TextOptions (with its runs) can be reused for any text.
GlyphRendererParameters.TextRun is your own run object, or a copy of the same
type with the same data when layout had to fill in its font or trim it.

GLYPH FALLBACK: if any codepoint is missing from the primary Font, layout
retries the whole string against each family in
`TextOptions.FallbackFontFamilies`, in order, at the same size and style,
until one run completes. Codepoints still unresolved after that render as the
font's glyph 0 (.notdef). Set FallbackFontFamilies explicitly for multi-script
or emoji text — there is no automatic system-wide fallback.

    var options = new TextOptions(font)
    {
        Origin = new Vector2(20, 20),
        WrappingLength = 400,
        TextAlignment = TextAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        WordBreaking = WordBreaking.Normal,
        FallbackFontFamilies = new[] { emojiFamily }
    };
    image.DrawText("hello \U0001F600 world", options, Color.Black);

LOW-LEVEL RENDERING
-------------------
`TextRenderer` drives any IGlyphRenderer, and `ImageGlyphRenderer<TPixel>`
(CodeBrix.Imaging.Fonts.Rendering) is the built-in one that rasterizes onto an
Image<TPixel>:

    public TextRenderer(IGlyphRenderer renderer)
    public static void RenderTextTo(IGlyphRenderer renderer, string text,
                                    TextOptions options)
    public static void RenderTextTo(IGlyphRenderer renderer,
                                    ReadOnlySpan<char> text, TextOptions options)
    public void RenderText(string text, TextOptions options)

    public ImageGlyphRenderer(Image<TPixel> image, TPixel color)

Outlines are filled with the NON-ZERO WINDING rule (so a glyph counter — the
hole in an 'o' — comes from an oppositely-wound contour), and coverage is
alpha-blended over the destination.

SHAPED GLYPHS AND SINGLE-GLYPH OUTLINES (TextShaper)
----------------------------------------------------
For drawing text yourself (a glyph atlas, a GPU renderer), shape once and
then fetch each distinct glyph's outline by font and glyph id:

    public static IReadOnlyList<ShapedGlyph> TextShaper.ShapeText(
        string text, TextOptions options)              // also ReadOnlySpan<char>

ShapedGlyph (readonly struct), in layout order:
    Font Font            the font the glyph belongs to: the run's font, or the
                         fallback font that supplied it
    ushort GlyphId       index into Font (0 = .notdef)
    float X, Y           the glyph origin in pixels, y DOWN, unrounded, in the
                         TextOptions.Origin space: pen position on the
                         baseline plus any GPOS placement - exactly where
                         TextRenderer/DrawText draws that glyph
    float AdvanceX/Y     advance in pixels, including kerning
    float BaselineY      the line's baseline (Y - BaselineY = vertical
                         placement relative to the baseline)
    int StringIndex      UTF-16 index of the first character of the cluster
    CodePoint CodePoint  the character the glyph was laid out for
    GlyphType GlyphType  Standard | Fallback (no glyph for the character) |
                         ColrLayer (colour layers share one position)
    bool IsNotDef        GlyphId == 0
    int LineIndex        0 for the first line laid out
    Vector2 Scale        pixels per font unit the glyph is drawn at:
                         Size * Dpi / (72 * UnitsPerEm), except in a
                         Subscript/Superscript TextRun, where it is smaller
                         (and may differ between x and y)

It uses the same layout as DrawText and TextMeasurer: GSUB substitutions,
kerning (TextOptions.KerningMode), mark positioning, TextOptions.FeatureTags,
bidi, wrapping, alignment, fallback fonts, Dpi (pixels = points * Dpi / 72)
and variation instances. New lines produce no glyphs. There is no letter
spacing option in TextOptions.

    var options = new TextOptions(font) { KerningMode = KerningMode.Normal };
    foreach (var g in TextShaper.ShapeText("Typography", options))
    {
        if (!atlas.Contains(g.Font, g.GlyphId))
        {
            g.Font.TryGetGlyphMetrics(g.GlyphId, out var m);   // font units
            g.Font.RenderGlyphOutline(g.GlyphId, myRecorder,
                                      Vector2.Zero, options.Dpi);
        }
        DrawFromAtlas(g.Font, g.GlyphId, g.X, g.Y);
    }

Font.RenderGlyphOutline(glyphId, renderer, origin, dpi) sends one glyph's
UNHINTED outline to an IGlyphRenderer: BeginGlyph, then per contour
BeginFigure / MoveTo / LineTo / QuadraticBezierTo (TrueType) or
CubicBezierTo (CFF/CFF2) / EndFigure, then EndGlyph. Coordinates are pixels,
y down, glyph origin at `origin`, scale Size * dpi / (72 * UnitsPerEm) per
font unit - so a Font whose Size is FontMetrics.UnitsPerEm, drawn at dpi 72,
gives font units with y negated. It returns false when the font has no such
glyph id. GlyphRendererParameters.CodePoint is U+FFFD (there is no source
character); colour layers are not expanded. It always draws at the Font's
own size: for a glyph whose ShapedGlyph.Scale differs (sub/superscript),
scale its points by Scale / (Size * dpi / (72 * UnitsPerEm)) about the
origin.
Font.TryGetGlyphMetrics(glyphId, out GlyphMetrics) gives that glyph's
AdvanceWidth/Height, Left/Right/Top/BottomSideBearing, Width, Height and
UnitsPerEm, in font units. Font-wide metrics (UnitsPerEm, Ascender,
Descender, LineGap, CapHeight, XHeight) are on Font.FontMetrics.

================================================================================

IMAGE METADATA AND PROFILES
===========================
`image.Metadata` is an ImageMetadata (CodeBrix.Imaging.Metadata);
`image.Frames[i].Metadata` is an ImageFrameMetadata.

ImageMetadata:
    double HorizontalResolution { get; set; }        // default 96
    double VerticalResolution { get; set; }          // default 96
    PixelResolutionUnit ResolutionUnits { get; set; } // default PixelsPerInch
    ExifProfile ExifProfile { get; set; }
    XmpProfile  XmpProfile  { get; set; }
    IccProfile  IccProfile  { get; set; }
    IptcProfile IptcProfile { get; set; }
    IImageFormat ExpectedFormat { get; set; }
    TFormatMetadata GetFormatMetadata<TFormatMetadata>(
        IImageFormat<TFormatMetadata> key)
    ImageMetadata DeepClone()
    const double DefaultHorizontalResolution = 96
    const double DefaultVerticalResolution = 96
    const PixelResolutionUnit DefaultPixelResolutionUnits = PixelsPerInch

ImageFrameMetadata: ExifProfile, XmpProfile, IccProfile, IptcProfile,
DeepClone(), GetFormatMetadata<TFormatMetadata, TFormatFrameMetadata>(...).

Any profile property may be null — always null-check before reading.

PER-FORMAT METADATA
-------------------
Extension methods in the CodeBrix.Imaging namespace (the returned types live
in the per-format namespaces):

    metadata.GetPngMetadata()   -> PngMetadata
    metadata.GetJpegMetadata()  -> JpegMetadata
    metadata.GetGifMetadata()   -> GifMetadata
    metadata.GetBmpMetadata()   -> BmpMetadata
    metadata.GetWebpMetadata()  -> WebpMetadata
    metadata.GetTiffMetadata()  -> TiffMetadata
    metadata.GetTgaMetadata()   -> TgaMetadata
    metadata.GetPbmMetadata()   -> PbmMetadata
    metadata.GetJxlMetadata()   -> JxlMetadata
    frameMetadata.GetGifMetadata()  -> GifFrameMetadata
    frameMetadata.GetTiffMetadata() -> TiffFrameMetadata
    frameMetadata.GetJxlMetadata()  -> JxlFrameMetadata

PngMetadata:  BitDepth, ColorType, InterlaceMethod, Gamma, TransparentRgb24,
              TransparentRgb48, TransparentL8, TransparentL16, HasTransparency,
              IList<PngTextData> TextData
JpegMetadata: int Quality, JpegColorType? ColorType
GifMetadata:  ushort RepeatCount (default 1), GifColorTableMode ColorTableMode,
              int GlobalColorTableLength, IList<string> Comments
GifFrameMetadata: int ColorTableLength, int FrameDelay (hundredths of a
              second), GifDisposalMethod DisposalMethod
JxlMetadata:  int BitsPerSample, int ExponentBitsPerSample (non-zero = float),
              bool IsAnimated, uint TicksPerSecondNumerator/Denominator
              (default 100/1), uint LoopCount (0 = forever), int? FrameCount,
              bool HasContainer, bool HasJpegReconstruction,
              float IntensityTarget (nits, default 255), int Level (5 or 10),
              int Orientation, byte[] Jumbf
JxlFrameMetadata: uint Duration (ticks), string Name, uint Timecode,
              bool IsKeyframe, crop/blend/reference fields (layer details,
              mainly meaningful from DecodeRaw)
TiffMetadata: ByteOrder, TiffFormatType FormatType (Default | BigTIFF; set
              when a BigTIFF is read - the encoder always writes classic TIFF)
TiffFrameMetadata: BitsPerPixel, BitsPerSample, Compression,
              PhotometricInterpretation, Predictor
TgaMetadata:  TgaBitsPerPixel BitsPerPixel, byte AlphaChannelBits

ImageMetadata.DeepClone, Image.Clone and CloneAs copy every format-metadata
value above along with the rest of the metadata.

EXIF
----
ExifProfile (CodeBrix.Imaging.Metadata.Profiles.Exif):

    public ExifProfile()
    public ExifProfile(byte[] data)
    public ExifParts Parts { get; set; }         // None | IfdTags | ExifTags |
                                                 // GpsTags | All
    public IReadOnlyList<ExifTag> InvalidTags { get; }
    public IExifValue<TValueType> GetValue<TValueType>(ExifTag<TValueType> tag)
    public void SetValue<TValueType>(ExifTag<TValueType> tag, TValueType value)
    public bool RemoveValue(ExifTag tag)
    public byte[] ToByteArray()
    public ExifProfile DeepClone()
    public Image CreateThumbnail()
    public Image<TPixel> CreateThumbnail<TPixel>()

Tags are strongly typed static properties on `ExifTag`, over 250 of them,
grouped by value type so that SetValue/GetValue are type-checked:

    ExifTag<string>   — ImageDescription, Make, Model, Software, DateTime,
                        Artist, Copyright, DocumentName, DateTimeOriginal,
                        DateTimeDigitized, LensMake, LensModel, SerialNumber,
                        ImageUniqueID, OwnerName, GPSLatitudeRef,
                        GPSLongitudeRef, GPSDateStamp, ...
    ExifTag<ushort>   — Compression, PhotometricInterpretation, Orientation,
                        SamplesPerPixel, ResolutionUnit, YCbCrPositioning,
                        Rating, ExposureProgram, ...
    ExifTag<Rational> — XResolution, YResolution, ExposureTime, FNumber,
                        ApertureValue, FocalLength, DigitalZoomRatio,
                        GPSAltitude, GPSSpeed, ...
    plus ExifTag<byte>, ExifTag<byte[]>, ExifTag<uint>, ExifTag<uint[]>,
    ExifTag<ushort[]>, ExifTag<double[]>, ExifTag<SignedRational>,
    ExifTag<SignedRational[]>, ExifTag<Number>, ExifTag<Number[]>,
    ExifTag<EncodedString>.

    using var image = Image.Load("photo.jpg");
    var exif = image.Metadata.ExifProfile ??= new ExifProfile();
    exif.SetValue(ExifTag.Copyright, "Copyright (c) 2026 Contoso");
    exif.SetValue(ExifTag.Artist, "A. Photographer");
    var model = exif.GetValue(ExifTag.Model)?.Value;
    exif.RemoveValue(ExifTag.GPSLatitude);
    image.Save("tagged.jpg");

`InvalidTags` lists tags that could not be parsed from a malformed source;
truncated or corrupt EXIF blocks are tolerated rather than throwing.

XMP
---
XmpProfile (CodeBrix.Imaging.Metadata.Profiles.Xmp):

    public XmpProfile()
    public XmpProfile(byte[] data)
    public XDocument GetDocument()          // null if there is no data
    public byte[] ToByteArray()
    public XmpProfile DeepClone()

ICC
---
IccProfile (CodeBrix.Imaging.Metadata.Profiles.Icc):

    public IccProfile()
    public IccProfile(byte[] data)
    public IccProfileHeader Header { get; set; }
    public IccTagDataEntry[] Entries { get; }
    public bool CheckIsValid()
    public byte[] ToByteArray()
    public IccProfile DeepClone()
    public static IccProfileId CalculateHash(byte[] data)

Also present: IccProfileHeader, IccTagDataEntry and the ICC enum/tag-entry
families under CodeBrix.Imaging.Metadata.Profiles.Icc. Entries lists one
entry per tag-table entry, each with its own TagSignature, even when several
tags share one data element (rTRC/gTRC/bTRC often do). For a profile built
from bytes, ToByteArray returns those bytes unchanged.

Which codecs carry ICC profiles: the PNG (iCCP), JPEG, WebP, TIFF and JPEG
XL decoders set ImageMetadata.IccProfile. The PNG decoder ignores a profile
whose colour space contradicts IHDR. The TIFF decoder sets each frame's
ImageFrameMetadata.IccProfile and sets ImageMetadata.IccProfile only when
every frame carries the same profile; otherwise the profiles stay on their
frames. The PNG, JPEG, TIFF and JPEG XL encoders write
ImageMetadata.IccProfile; PNG and JPEG, which write one frame, fall back to
the first frame's profile when the image has none, and TIFF falls back to
each page's own frame profile. The WebP encoder does not
write one, and BMP, GIF, TGA and PBM carry none. Only the JPEG XL codec (see
COLOR, ICC AND HDR) and CMYK JPEG decoding convert pixels for a profile;
everywhere else the profile is carried as metadata and the pixels are left
as they are.

Per-frame profiles: ToRawPixelBuffer(frameIndex) carries the image's profile,
or when there is none that frame's own; CloneFrame and ExportFrame give the
new image the frame's own profile when the source has no image-level one. A
profile you set on image.Metadata.IccProfile always wins over the frames'.

Encoders never write a profile that contradicts the samples they write: PNG,
JPEG and TIFF leave out a profile whose colour space (header bytes 16-19)
does not suit the output colour type (GRAY for grayscale, RGB for colour and
indexed); JPEG XL leaves out a profile that is neither RGB nor GRAY, and a
GRAY profile when the samples are not neutral (red, green and blue differ
somewhere), writing the samples as they are. The image's metadata is never
changed by this, and no pixels are converted.

Stale profiles: a profile describes samples in one colour model. After you
change an image's colour model (grayscale pixels edited to colour, or the
other way round, or samples converted to another colour space), set
image.Metadata.IccProfile (and any frame's Metadata.IccProfile) to a profile
that describes the new samples, or to null for sRGB. The encoders' omission
rule above avoids writing a contradictory file, but only a correct profile
keeps the colours right.

IPTC
----
IptcProfile (CodeBrix.Imaging.Metadata.Profiles.Iptc):

    public IptcProfile()
    public IptcProfile(byte[] data)
    public byte[] Data { get; }
    public List<IptcValue> GetValues(IptcTag tag)
    public void SetValue(IptcTag tag, string value, bool strict = true)
    public void SetValue(IptcTag tag, Encoding encoding, string value,
                         bool strict = true)
    public void SetDateTimeValue(IptcTag tag, DateTimeOffset dateTimeOffset)
    public bool RemoveValue(IptcTag tag)
    public bool RemoveValue(IptcTag tag, string value)
    public void SetEncoding(Encoding encoding)
    public void UpdateData()
    public IptcProfile DeepClone()

IptcTag covers the IIM record-2 set: RecordVersion, ObjectType, Name,
EditStatus, Urgency, SubjectReference, Category, SupplementalCategories,
Keywords, LocationCode, LocationName, ReleaseDate, SpecialInstructions,
CreatedDate, CreatedTime, OriginatingProgram, Byline, City, Country,
Headline, Credit, Source, CopyrightNotice, Caption, and the rest.

Call `UpdateData()` after mutating values if you intend to read `Data`
directly.

================================================================================

FRAMES AND ANIMATION
====================
Every image has at least one frame. `image.Frames` is an
ImageFrameCollection (ImageFrameCollection<TPixel> on Image<TPixel>).

    public abstract int Count { get; }
    public ImageFrame RootFrame { get; }         // ImageFrame<TPixel> on the generic
    public ImageFrame this[int index] { get; }
    public ImageFrame AddFrame(ImageFrame source)
    public ImageFrame InsertFrame(int index, ImageFrame source)
    public abstract void RemoveFrame(int index)
    public abstract void MoveFrame(int sourceIndex, int destinationIndex)
    public abstract int IndexOf(ImageFrame frame)
    public abstract bool Contains(ImageFrame frame)
    public ImageFrame CreateFrame()
    public ImageFrame CreateFrame(Color backgroundColor)
    public Image ExportFrame(int index)          // REMOVES the frame and
                                                 // returns it as a new Image
    public Image CloneFrame(int index)           // COPIES the frame; the
                                                 // collection is unchanged
    public IEnumerator<ImageFrame> GetEnumerator()

On ImageFrameCollection<TPixel> the same members are re-declared with
`ImageFrame<TPixel>` / `Image<TPixel>` return types, plus:

    public ImageFrame<TPixel> AddFrame(ReadOnlySpan<TPixel> source)
    public ImageFrame<TPixel> AddFrame(TPixel[] source)
    public ImageFrame<TPixel> CreateFrame(TPixel backgroundColor)

ExportFrame vs CloneFrame is the sharp edge: ExportFrame REMOVES the frame
from the source image and hands it to you as a standalone Image; CloneFrame
copies it and leaves the collection intact. RemoveFrame (and therefore
ExportFrame) throws InvalidOperationException("Cannot remove last frame.") if
only one frame is left. The new image gets a copy of the source image's
metadata; when the source has no image-level ICC profile, the new image's
Metadata.IccProfile is a copy of that frame's own profile (if any), so a page
of a multipage TIFF keeps its own profile when extracted.

    using var gif = Image.Load<Rgba32>("animated.gif");
    Console.WriteLine($"{gif.Frames.Count} frames");
    for (var i = 0; i < gif.Frames.Count; i++)
    {
        using var frame = gif.Frames.CloneFrame(i);   // Image<Rgba32>
        frame.Save($"frame-{i:D3}.png");
    }

Building an animated GIF — the per-frame delay lives on the frame's GIF
metadata, and the loop count on the image's GIF metadata:

    using var animation = new Image<Rgba32>(200, 200);
    animation.Metadata.GetGifMetadata().RepeatCount = 0;   // 0 = loop forever
    animation.Frames.RootFrame.Metadata.GetGifMetadata().FrameDelay = 10;

    foreach (var source in frameImages)
    {
        var added = animation.Frames.AddFrame(source.Frames.RootFrame);
        added.Metadata.GetGifMetadata().FrameDelay = 10;   // hundredths of a second
        added.Metadata.GetGifMetadata().DisposalMethod =
            GifDisposalMethod.RestoreToBackground;
    }
    animation.SaveAsGif("animation.gif");

Animated JPEG XL works the same way: Image.Load returns one full canvas per
displayed frame, and saving a multi-frame image as .jxl writes an animation.
Frame durations are JxlFrameMetadata.Duration ticks at
JxlMetadata.TicksPerSecondNumerator/Denominator (default 100 per second);
JxlMetadata.LoopCount 0 loops forever. An image without JPEG XL metadata that
was loaded from an animated GIF keeps its GIF delays and repeat count when
saved as .jxl. For playback without holding every frame in memory, use
JxlAnimationReader (see "JPEG XL (.jxl)").

To decode only the first frame of a multi-frame GIF, TIFF or JPEG XL, set
`DecodingMode = FrameDecodingMode.First` on GifDecoder / TiffDecoder /
JxlDecoder, or cap MaxFrames on GifDecoder / JxlDecoder.

ImageFrame<TPixel> itself exposes Width, Height, Metadata, PixelBuffer, the
[x, y] indexer, ProcessPixelRows, CopyPixelDataTo and
DangerousTryGetSinglePixelMemory — the same pixel-access surface as the image.

================================================================================

8BPP GRAYSCALE BMP EXPORT (CodeBrix-only)
=========================================
`BmpFormatHelper` (CodeBrix.Imaging.Helpers) writes any image as an 8-bit
indexed grayscale BMP. This exists for document-imaging pipelines, scanner
integrations and legacy systems that demand 8bpp indexed BMPs — the standard
BmpEncoder path produces 24/32bpp output.

    using CodeBrix.Imaging.Helpers;

    // Stream targets
    public static void ExportAs8bppGrayscaleBmpFormat(this Image image,
        Stream stream, BmpIndexingMode indexingMode = BmpIndexingMode.Normal)
    public static void ExportAs8bppGrayscaleBmpFormat(this Image image,
        Stream stream, ColorMatrix colorMatrix,
        BmpIndexingMode indexingMode = BmpIndexingMode.Normal)
    public static Task ExportAs8bppGrayscaleBmpFormatAsync(this Image image,
        Stream stream, BmpIndexingMode indexingMode = BmpIndexingMode.Normal)
    public static Task ExportAs8bppGrayscaleBmpFormatAsync(this Image image,
        Stream stream, BmpIndexingMode indexingMode,
        CancellationToken cancellationToken)
    public static Task ExportAs8bppGrayscaleBmpFormatAsync(this Image image,
        Stream stream, ColorMatrix colorMatrix,
        BmpIndexingMode indexingMode = BmpIndexingMode.Normal)
    public static Task ExportAs8bppGrayscaleBmpFormatAsync(this Image image,
        Stream stream, ColorMatrix colorMatrix, BmpIndexingMode indexingMode,
        CancellationToken cancellationToken)

    // File-path targets
    public static void ExportAs8bppGrayscaleBmpFormat(this Image image,
        string path, BmpIndexingMode indexingMode = BmpIndexingMode.Normal)
    public static void ExportAs8bppGrayscaleBmpFormat(this Image image,
        string path, ColorMatrix colorMatrix,
        BmpIndexingMode indexingMode = BmpIndexingMode.Normal)
    public static Task ExportAs8bppGrayscaleBmpFormatAsync(this Image image,
        string path, BmpIndexingMode indexingMode = BmpIndexingMode.Normal,
        CancellationToken cancellationToken = default)
    public static Task ExportAs8bppGrayscaleBmpFormatAsync(this Image image,
        string path, ColorMatrix colorMatrix,
        BmpIndexingMode indexingMode = BmpIndexingMode.Normal,
        CancellationToken cancellationToken = default)

BmpIndexingMode:
    Normal (0, the default)
        256-entry linear grayscale palette; index 0 = black, 255 = white. Each
        pixel's computed gray value maps straight to its palette index.
    SystemDrawingCompatible (1)
        224-entry GDI+ halftone palette with empirically matched
        quantization, so the bytes match what System.Drawing produced for
        Format8bppIndexed.

Pre-defined weighting matrices (public static readonly ColorMatrix on
BmpFormatHelper):
    DefaultGrayscaleColorMatrix   R=0.3,    G=0.59,   B=0.11
                                  (the default; matches
                                  System.Drawing.Imaging.ColorMatrix)
    Bt601GrayscaleColorMatrix     R=0.299,  G=0.587,  B=0.114  (ITU-R BT.601;
                                  matches GrayscaleMode.Bt601)
    Bt709GrayscaleColorMatrix     R=0.2126, G=0.7152, B=0.0722 (ITU-R BT.709;
                                  matches GrayscaleMode.Bt709)

A custom ColorMatrix controls only how the RGB channels are weighted into a
single intensity — the output is ALWAYS grayscale, never colour.

These are EXPORT methods, not Save methods: they bypass the encoder pipeline,
do NOT update `Metadata.ExpectedFormat`, and leave the in-memory image
unchanged. Argument validation throws ArgumentNullException for a null image
or stream, ArgumentException for a non-writable stream or an undefined
BmpIndexingMode. Like Save, the file-path methods check the image (and the
async ones the cancellation token) before they create the file: a disposed
image throws ObjectDisposedException and an already-canceled token throws
OperationCanceledException, and an existing file is left untouched.

    using var image = Image.Load("scan.jpg");
    await image.ExportAs8bppGrayscaleBmpFormatAsync("scan-8bpp.bmp");

    using var ms = new MemoryStream();
    await image.ExportAs8bppGrayscaleBmpFormatAsync(ms,
        BmpIndexingMode.SystemDrawingCompatible);
    byte[] bmpBytes = ms.ToArray();

================================================================================

JPEG XL (.jxl)
==============
JPEG XL is registered in Configuration.Default for the .jxl extension and the
image/jxl MIME type, so Image.Load, Image.Identify, Save("x.jxl") and SaveAsJxl
work like every other format. Everything is in CodeBrix.Imaging.Formats.Jxl
(the SaveAsJxl and GetJxlMetadata extensions are in CodeBrix.Imaging).

Beyond ordinary load/save, JPEG XL adds: lossless and lossy encoding, animation
(with a streaming playback reader), HDR and wide-gamut color with managed ICC
conversion, byte-exact lossless JPEG transcoding, and a raw plane API for
integer/float samples, extra channels and layers.

QUICK START
-----------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Jxl;

    using var image = Image.Load("photo.jxl");     // format auto-detected
    image.Save("photo.png");

    using var source = Image.Load("input.png");
    source.Save("default.jxl");                    // lossy: Distance 1, Effort 7
    source.SaveAsJxl("exact.jxl", new JxlEncoder { Lossless = true });
    source.SaveAsJxl("smaller.jxl", new JxlEncoder { Quality = 75 });
    source.SaveAsJxl("fast.jxl", new JxlEncoder { Effort = 3 });

    IImageInfo info = Image.Identify("animation.jxl");   // header scan only
    JxlMetadata jxl = info.Metadata.GetJxlMetadata();
    Console.WriteLine($"{info.Width}x{info.Height}, {jxl.FrameCount} frames, "
        + $"{jxl.BitsPerSample}-bit, animated: {jxl.IsAnimated}");

DECODING (JxlDecoder)
---------------------
Image.Identify reads raw codestreams and containers, reports size and
precision, and scans frame tables without decoding pixels.
Metadata.GetJxlMetadata().FrameCount counts display frames, excluding previews
and hidden reference layers. Embedded original ICC, Exif, XMP and JUMBF
metadata are preserved; Brotli-compressed metadata boxes are supported.

Image.Load supports Modular and VarDCT reconstruction, restoration filters,
channel upsampling, XYB-to-sRGB, reference patches, splines, deterministic
noise, low-frequency reference frames, cropped-layer composition and
animation; it returns one full canvas per displayed frame. DecodingMode and
MaxFrames limit displayed frames; RenderSpotColors controls display painting.
Floating-point RgbaVector output retains values outside 0..1. The decoder
leaves the caller's stream open, and forward-only (non-seekable) input is
supported.

Pass a configured decoder explicitly to change options:

    var decoder = new JxlDecoder
    {
        TargetColor = JxlTargetColor.Srgb,   // convert wide-gamut/HDR to sRGB
        TargetDisplayLuminance = 255,        // tone-map HDR for an SDR display
        MaxPixels = 50_000_000,              // reject larger canvases early
    };
    using var image = Image.Load<Rgba32>("hdr-photo.jxl", decoder);

Resource limits (all checked before the corresponding allocation; exceeding
one rejects the input with an exception). The defaults suit untrusted input;
raise them explicitly for trusted, larger images and animations:

    ApplyOrientation      default true; dimensions and pixels use the display
                          orientation.
    MaxPixels             100 million: canvas or frame size.
    MaxTotalPixels        100 million across frames retained by Image.Load or
                          DecodeRaw (each full canvas when coalescing, each
                          layer otherwise).
    MaxDecodedPixels      one billion across all decoded frames, including
                          hidden/reference work; normal frames count the larger
                          of layer and canvas. Patch destinations additionally
                          count their clipped area at coded color resolution,
                          with at least one pixel charged per target.
    MaxCodedFrames        10,000, including previews and hidden frames; also
                          bounds Identify.
    MaxModularBytes       2 GiB of simultaneous integer-plane storage per
                          frame, shared across parallel Modular workspaces
                          (also inside VarDCT, whose coefficients use about
                          12 bytes per pixel; the default admits any canvas
                          within MaxPixels). It excludes compressed data,
                          floating-point rendering and retained output;
                          allocator limits and MaxPixels still bound
                          individual plane allocations.
    MaxMetadataBytes      64 MiB of retained metadata.

Streaming animation (JxlAnimationReader) uses a bounded queue instead of
MaxTotalPixels; work and frame budgets reset per playback pass.

COLOR, ICC AND HDR
------------------
JxlDecoder.TargetColor is Auto (sRGB for XYB-coded images, original
otherwise), Original, Srgb or LinearSrgb. Original output keeps the embedded
ICC profile or synthesizes one for an enumerated encoding. Srgb output converts
pixels and drops the profile. LinearSrgb output converts pixels to linear light
(sRGB primaries, D65, linear transfer) and attaches a synthesized linear-sRGB
ICC profile (none when IgnoreMetadata is set); use RgbaVector, a Half type or
a 16-bit type with it, since 8-bit linear samples lose shadow detail. The
managed CMS supports RGB/gray matrices, sampled and parametric curves,
A2B/B2A LUTs, Lab PCS, CMYK and PQ/HLG CICP profiles. CMYK
display pixels default to sRGB; use DecodeRaw for original CMYK including its
K plane. LUT color conversion applies XYZ scaling at the PCS boundary and
honors legacy lut16Type Lab encodings and XYZ input matrices. The undefined
legacy lut8Type XYZ case retains unit scaling; use a 16-bit LUT for an
unambiguous XYZ profile.

LINEAR FLOATS (libjxl's convention, opt-in). Imaging's own rule is that pixel
samples are in the encoding of the image's color profile - sRGB when there is
none, floating-point RgbaVector included. So by default an Image<RgbaVector>
is written as a float JXL tagged with the sRGB transfer curve, and lossless
decoding with TargetColor = Auto gives the same sRGB-encoded floats back.
libjxl instead treats float buffers as linear sRGB. To follow libjxl, opt in
on both sides; the defaults never change:

    // Samples are linear light: write them unchanged, tagged as linear.
    new JxlEncoder { Lossless = true, ColorEncoding = JxlColorEncodingInfo.LinearSrgb }
        .Encode(linearImage, stream);

    // Get linear values back from any JXL (sRGB, wide-gamut, HDR or linear).
    var decoder = new JxlDecoder { TargetColor = JxlTargetColor.LinearSrgb };
    using var image = decoder.Decode<RgbaVector>(Configuration.Default, stream, token);

JxlEncoder.ColorEncoding takes any enumerated encoding (JxlColorEncodingInfo:
white point, primaries, transfer function such as 8=linear, 13=sRGB, 16=PQ,
18=HLG) and works for every pixel type, lossless or lossy; it only describes
the samples and never converts them. It is read when encoding starts (later
changes to the object do not affect an encode in progress), and it applies to
Encode/EncodeAsync only (EncodeRaw uses JxlRawImageEncoding.ColorEncoding,
which follows the same rules). An explicit ColorEncoding takes precedence over
an ICC profile the image carries: the file is tagged with the enumerated
encoding, the profile is neither checked nor written, and nothing is
converted (the profile is assumed to describe the same samples); the output
is the same as for the image without its profile. Leave ColorEncoding null to
keep the profile's tagging. An image decoded with LinearSrgb carries a linear
ICC profile, so re-encoding it with the default encoder keeps it correctly
tagged.

TargetDisplayLuminance defaults to zero, preserving the source HDR range. Set
it to a display peak in nits (for example, 255) with sRGB or linear-sRGB
output to apply PQ tone mapping or HLG display adaptation and gamut mapping.
Original-color output is unaffected by this setting; RgbaVector can retain
unclamped HDR values.

RAW DECODING (DecodeRaw)
------------------------
JxlDecoder.DecodeRaw returns owned typed planes including every extra channel.
Dispose the JxlRawImage when finished. Untransformed integer planes retain
exact integers through 31 bits; rendering that requires fractional arithmetic
returns floating-point planes. Raw spot and associated alpha channels remain
separate. GetIntegerRowSpan/GetFloatRowSpan expose the corresponding sample
type without an implicit conversion.

Coalesce=false applies only to DecodeRaw: it exposes all coded layers, their
original crop bounds and blend metadata in coded orientation. Coalesced raw
images use ApplyOrientation. Raw Coalesce=false with TargetColor=Auto
preserves the coded color representation of each layer.

    using var stream = File.OpenRead("layers.jxl");
    using JxlRawImage raw = new JxlDecoder { Coalesce = false }
        .DecodeRaw(Configuration.Default, stream);
    foreach (JxlRawFrame frame in raw.Frames)
    {
        JxlFrameMetadata layer = frame.Metadata;   // crop, blending, duration
        foreach (JxlRawPlane plane in frame.Planes)
        {
            if (plane.SampleType == JxlSampleType.Integer)
            {
                ReadOnlySpan<int> row = plane.GetIntegerRowSpan(0);
            }
            else
            {
                ReadOnlySpan<float> row = plane.GetFloatRowSpan(0);
            }
        }
    }

LOSSLESS JPEG TRANSCODING (JxlJpegTranscoder)
---------------------------------------------
JpegToJxl recompresses an existing JPEG without decoding it to pixels (no
generation loss), usually making it smaller; JxlToJpeg restores
the ORIGINAL JPEG file byte for byte. JxlMetadata.HasJpegReconstruction tells
you whether a .jxl file can be turned back into its JPEG.

    using (var jpeg = File.OpenRead("photo.jpg"))
    using (var jxl = File.Create("photo.jxl"))
    {
        JxlJpegTranscoder.JpegToJxl(jpeg, jxl);
    }

    using (var jxl = File.OpenRead("photo.jxl"))
    using (var jpeg = File.Create("restored.jpg"))   // identical to photo.jpg
    {
        JxlJpegTranscoder.JxlToJpeg(jxl, jpeg);
    }

JpegToJxl preserves original JPEG bytes through coefficient recompression and
jbrd metadata. It supports 8-bit sequential/progressive Huffman JPEGs with one
or three components, including restart markers and original padding.
JxlJpegTranscodeOptions controls Effort (default 7), expert effort 11,
MaxPixels (100 million), MaxInputBytes (512 MiB) and MaxScans (500). The scan
limit is checked before coefficient parsing or pixel fallback. Unsupported
JPEG coding processes throw NotSupportedException by default.
AllowPixelFallback=true explicitly allows decoding supported JPEGs to pixels
and encoding those pixels losslessly; that fallback cannot reconstruct the
original JPEG file. Unrepresentable final DC coefficients, too many
quantization/Huffman table definitions, and reconstruction trailer/reset-point
limits fail with NotSupportedException before output, or use the explicitly
enabled pixel fallback. Invalid used quantizers and invalid Huffman codes
remain errors. Working storage is admitted against the configuration's
MemoryAllocator limit before output; it grows with the JPEG's coefficient
content, not just its pixel count. Both streams stay open and can be
forward-only. The coefficient path never renders pixels.

JxlToJpeg reconstructs the original JPEG bytes from a container carrying jbrd
data, without rendering pixels. It supports sequential/progressive scans,
restart markers, original quantization/Huffman tables, padding, APP/COM
markers, split ICC segments, Exif, XMP and post-EOI bytes. Source and
destination streams stay open; input may be forward-only. Invalid input or
cancellation may leave partial destination output.
JxlJpegReconstructionOptions supplies caller-controlled MaxPixels
(100 million), MaxMetadataBytes (64 MiB), MaxModularBytes (2 GiB across
integer workspaces), MaxScans (500), MaxScanBlocks (100 million 8x8
component-block visits across all scans), and MaxOutputBytes (512 MiB). The
output limit counts only bytes produced by the current call; limit failures
can leave partial output.

ANIMATION
---------
Image.Load decodes every displayed frame into memory, and saving a
multi-frame image writes an animation. Frame durations are
JxlFrameMetadata.Duration ticks at JxlMetadata.TicksPerSecondNumerator/
TicksPerSecondDenominator (default 100 per second); LoopCount 0 loops forever.
An image without JPEG XL metadata that came from an animated GIF keeps its GIF
delays and repeat count.

    using var animation = new Image<Rgba32>(200, 200);
    animation.Metadata.GetJxlMetadata().LoopCount = 0;              // forever
    animation.Frames.RootFrame.Metadata.GetJxlMetadata().Duration = 10; // 0.1 s
    foreach (Image<Rgba32> source in frameImages)
    {
        ImageFrame<Rgba32> added =
            animation.Frames.AddFrame(source.Frames.RootFrame);
        added.Metadata.GetJxlMetadata().Duration = 10;
    }
    animation.SaveAsJxl("animation.jxl",
        new JxlEncoder { Lossless = true, Effort = 3 });

STREAMING PLAYBACK (JxlAnimationReader)
---------------------------------------
JxlAnimationReader decodes ahead on a background task and hands out owned
full-canvas frames through a bounded queue, so long animations play without
holding every frame in memory.

    using var stream = File.OpenRead("animation.jxl");
    using var reader = JxlAnimationReader.Open(stream, new JxlAnimationReaderOptions
    {
        DecodeAhead = 3,
        PixelFormat = JxlPixelFormat.Bgra32,
        Loop = false,
    });
    while (reader.TryGetNextFrame(out JxlAnimationFrame frame))
    {
        using (frame)
        {
            // frame.Pixels: frame.Height rows of frame.Stride bytes (BGRA).
            Present(frame.Pixels, frame.Width, frame.Height);
            WaitUntil(frame.Timestamp + frame.Duration);   // caller schedules
        }
    }

    // Or asynchronously:
    await foreach (JxlAnimationFrame frame in
                   reader.ReadFramesAsync(cancellationToken))
    {
        using (frame) { /* present */ }
    }

Open defaults to straight-alpha sRGB output. TryGetNextFrame blocks until a
frame is available or playback ends; ReadFramesAsync and await foreach provide
asynchronous consumption. Dispose each frame after presenting its
Pixels/PixelMemory. A delivered buffer remains valid when the reader is
disposed, until that frame itself is disposed. Duration and Timestamp are
TimeSpan values; the caller schedules presentation. Loop defaults to true and
follows the encoded loop count (zero means infinite); set Loop=false for one
pass. Cancellation passed to Open ends playback. LeaveOpen defaults to true.
Configuration can specify the allocator and maximum parallelism. DecodeAhead
bounds queued frames; one additional frame may be in progress, and retained
consumer frames remain the consumer's responsibility. Options.Decoder carries
the JxlDecoder settings (default TargetColor = Srgb).

SeekToKeyframe replays preceding dependencies and returns the displayed frame
containing a time within the animation. Seeking requires exclusive access.
Seekable streams rewind directly. Forward-only input with looping enabled uses
a compressed replay cache bounded by MaxBufferedInputBytes (default 64 MiB).
Forward-only input with Loop=false is not cached and cannot seek. Exceeding
the cache limit throws InvalidImageContentException. Dispose/DisposeAsync
cancel queued work and release buffers; a stream blocked in its own
synchronous Read must return before shutdown can finish. Image-level metadata
after the image data, and the full frame count, become available after the
first complete pass.

LOSSLESS ENCODING
-----------------
Request lossless output with JxlEncoder { Lossless = true }, Distance = 0 or
Quality = 100. It preserves common 8/16-bit integer pixels and RgbaVector
sample bits, including the colors of fully transparent pixels by default
(TransparentColorMode.Clear discards them for smaller files). It writes full
display canvases for animations, preserving durations, names, timecodes and
loop timing. Embedded ICC and Exif/XMP/JUMBF metadata are supported; a
container is selected when required, with optional Brotli metadata
compression. Streams remain open. Effort 11 requires AllowExpertEffort = true.

  * Invalid Exif orientation values fall back to JPEG XL orientation metadata,
    whose default is normal orientation, without changing the source metadata.
  * ICC transport is prepared before writing the container. Profiles over
    4 MiB require Level 10 and a container.
  * GRAY profiles are accepted with RGB(A) buffers when every frame has equal
    color samples; the file is then grayscale and carries the profile. The
    check runs before output and compares exact floating-point bits
    (transparent colors explicitly discarded by TransparentColorMode.Clear
    are not checked). When some sample is colored, the GRAY profile does not
    describe the image: the samples are written as color, unconverted, and
    the profile is left out of the file. A profile that is neither RGB nor
    GRAY (CMYK, Lab, ...) is left out the same way. A truncated profile
    still throws ArgumentException. The source is not modified.
  * HalfSingle, HalfVector2 and HalfVector4 use their IEEE binary16 sample
    values directly, matching RgbaVector's floating-point semantics; signed
    zeros, subnormals, infinities and NaN payloads are retained. This bypasses
    those pixel types' generic signed-to-scaled color conversion; other pixel
    types use their scaled color vectors. The signed normalized pixel formats
    retain their full packed integer range.
  * Effort 1 uses a dedicated fast path for 1-16-bit integer grayscale/RGB
    with optional alpha. Other eligible frames larger than 2048 pixels in
    either dimension are encoded in bounded chunks at efforts 1-9; efforts
    10/11 retain the complete sample planes for global searches.
  * At efforts 5+, eligible integer images can use exact repeated-tile
    patches when the complete encoded result is smaller. Palette, color
    transform and predictor searches grow with effort; effort 11 compares
    many complete configurations and is very slow.

LOSSY ENCODING
--------------
The default JxlEncoder is lossy (Distance 1, visually near-lossless). Set
Distance (0..25; larger = smaller and lower quality) or Quality (0..100,
overriding Distance; 100 = lossless). Positive distances below 0.05 use 0.05.
Lossy encoding imports finite RGB/grayscale and floating-point colors through
managed ICC/XYB conversion and keeps alpha lossless at full resolution. ICC
SDR/HDR profiles and animations are supported.

  * Progressive = Ac writes three frequency passes; Dc writes a separate
    low-frequency frame; Full combines both.
  * Efforts 5+ choose variable DCT block sizes (up to 64x64), estimate chroma
    from luma, and adapt quantization to local image content; efforts 8-10
    additionally refine quantization with Butteraugli perceptual comparisons
    against the original.
  * PhotonNoiseIso adds deterministic film-grain noise while preserving alpha.
    NoiseModeling = true estimates a noise model from flat noisy regions (off
    by default, as in libjxl).
  * Patches controls text-like repeated-content searches (automatic at effort
    5+); Dots controls isolated-dot detection (automatic at effort 7+ and
    distance 3+).
  * At efforts 5+ with Distance above 0.5, inverse Gaborish preprocessing is
    paired with the decoder's Gaborish restoration filter.
  * Resampling = 2, 4 or 8 reduces color and alpha resolution while keeping
    the canvas size (for very low bitrates).
  * FasterDecoding = 1..4 trades compression for less decoder work. Exact
    lossless samples remain exact.
  * Modular = true selects lossy Modular (XYB/Squeeze) instead of VarDCT.

ENCODER SPEED AND EFFORT
------------------------
Encoding is far more CPU-intensive than decoding. The encoder splits each
image into independent tiles, groups and candidate searches and runs them on
up to Configuration.MaxDegreeOfParallelism threads (all cores by default);
the output bytes are identical for any degree of parallelism. Effort
(1..10, default 7) trades encoding time for file size:

  * On a multi-core machine the default Effort 7 encodes a multi-megapixel
    photo in seconds; the Butteraugli efforts 8-10 and lossless efforts 9-11
    take considerably longer. Run large encodes off the UI thread
    (SaveAsJxlAsync).
  * On one or two cores, or when encoding many images concurrently, consider
    a lower effort: Effort 3 lossy is several times faster than Effort 7 with
    a modestly larger file, and lossless Effort 1 is the fastest lossless mode.
  * Decoding is fast at every effort; animations decode in real time.
  * JxlJpegTranscoder.JpegToJxl does not re-encode pixels and is much faster
    than encoding a decoded JPEG; its pixel fallback is a full lossless
    encode.

Encoder working storage is checked before output against
Configuration.MemoryAllocator's AllocationLimitMegabytes (4 GiB by default on
64-bit processes, 1 GiB on 32-bit). This is a conservative estimate of
encoder-owned storage (token/histogram arrays, retained compressed candidates,
imported planes, metadata) excluding caller-owned input/output and runtime
overhead; it is not a process RSS cap. It can reject highly compressible
images whose actual requirements would be smaller. Raise the allocator limit
to admit the same requested search; the encoder never silently lowers effort
to fit. Rejections throw InvalidMemoryOperationException before any output is
written. Frame and extra-channel names must fit in 1071 UTF-8 bytes and
contain no unpaired surrogates; they are validated before output.

ADVANCED: RAW ENCODING (EncodeRaw)
----------------------------------
JxlEncoder.EncodeRaw accepts owned integer/float planes constructed with
JxlRawPlane.FromIntegers/FromFloats, JxlRawFrame and JxlRawImage. It retains
all extra-channel roles (alpha, depth, spot colors, CFA, thermal, ...) and
supports explicit cropped layers, blends and reference slots.

    int[] red = ..., green = ..., blue = ...;    // width * height samples
    using var image = new JxlRawImage(width, height,
    [
        new JxlRawFrame(
        [
            JxlRawPlane.FromIntegers(width, height, red, 12, colorChannelIndex: 0),
            JxlRawPlane.FromIntegers(width, height, green, 12, colorChannelIndex: 1),
            JxlRawPlane.FromIntegers(width, height, blue, 12, colorChannelIndex: 2),
        ]),
    ]);   // 12 = bitsPerSample
    using var output = File.Create("twelve-bit.jxl");
    new JxlEncoder { Lossless = true }.EncodeRaw(image, output);

JxlRawFrame.Encoding accepts explicit patches, quantized splines and an
eight-value noise LUT; these features are applied to the supplied residual
samples during decoding. All 27 DCT transforms are available through
JxlRawFrame.Encoding.Transform, and JxlQuantizationMatrix.CreateDefault
returns editable weight copies for custom per-frame matrices (transposed
transforms and AFV orientations share families; the encoder uses the rounded
matrices throughout). UseLowFrequencyFrame writes a separate LF frame.
JxlRawImage.Encoding supports a borrowed preview frame, intrinsic dimensions,
tone metadata, enumerated color coordinates, and custom opsin and upsampling
weights. The caller owns the preview and disposes it separately from the main
image.

Source provenance is in THIRD-PARTY-NOTICES.txt.

================================================================================

VIEW TRANSFORMS FOR SCENE-LINEAR RENDERS (AgX, LUT CHAINS, LOOKS)
=================================================================
A path tracer's film is scene-linear float data: values above 1, no display
encoding, often premultiplied alpha and stored bottom row first. A view
transform turns it into a display image. CodeBrix.Imaging includes a built-in,
clean-room AgX view transform (evaluated from parameters; its defaults closely
match the AgX view of current Blender releases, not bit-exactly), LUT chains
built from caller-supplied stages and .cube tables, looks (CDL or LUT) placed
before, inside or after any view transform, optional baking to a .cube, and a
provider interface so other colour-management engines can plug in.
CodeBrix.Imaging includes no third-party LUTs.

    using CodeBrix.Imaging;
    using CodeBrix.Imaging.PixelFormats;
    using CodeBrix.Imaging.ViewTransforms;
    using CodeBrix.Imaging.ViewTransforms.Agx;
    using CodeBrix.Imaging.ViewTransforms.Film;

    // float[] rgba = the renderer's film: width*height*4 floats.
    var film = new SceneLinearFilm(rgba, width, height);    // wraps, no copy
    using Image image = ViewTransform.AgX(film, new AgxOptions
    {
        Exposure = 0f,                       // stops
        Look = AgxLook.Punchy,               // or AgxLook.None (default)
        Display = DisplayEncoding.Srgb,      // or DisplayEncoding.DisplayP3
        Dither = true,                       // deterministic TPDF dither
        BitDepth = OutputBitDepth.Bits8,     // Bits16 -> Image<Rgba64>
    });
    image.SaveAsPng("render.png");
    var pixels = (Image<Rgba32>)image;       // Bits8 -> Image<Rgba32>

SceneLinearFilm wraps ReadOnlyMemory<float> and is never written to. Its
SceneLinearFilmLayout defaults match the film of CodeBrix.Graphics3D.Cycles:
4 floats per pixel (R, G, B, A), tightly packed, rows BOTTOM to top,
PREMULTIPLIED alpha, scene-linear Rec.709, unclamped. Override with
`new SceneLinearFilmLayout { Components = 3, RowOrder =
FilmRowOrder.TopToBottom, Alpha = FilmAlpha.Straight, RowStride = n }`.
Components must be 3 or 4 (1-component film throws
ArgumentOutOfRangeException). Rows are flipped to top-down order as they are
read. Other sources:

    ViewTransform.AgX(ReadOnlySpan<float> pixels, width, height, layout, options)
    ViewTransform.AgX(Image<RgbaVector> source, options, FilmAlpha.Straight)

Input handling: exposure multiplies by 2^Exposure; premultiplied colour is
divided by alpha (alpha 0 keeps the stored colour, no division); NaN and
negative values become 0, values above 65504 (and +infinity) are clamped;
alpha is clamped to 0..1 (NaN alpha becomes 0).

Output: the result is returned as Image - an Image<Rgba32> for Bits8 or an
Image<Rgba64> for Bits16 - with STRAIGHT alpha by default. sRGB output uses
the piecewise sRGB curve (not a pure 2.2 power); Display P3 uses P3 primaries
with the same curve. The dither is computed from pixel coordinates and
DitherSeed, so the same input always gives the same image, independent of
thread count; values within half a step of black or white are not dithered.
ViewTransformOptions.Configuration supplies the allocator and
MaxDegreeOfParallelism (rows are processed in parallel with SIMD).

Output colour profile: image.Metadata.IccProfile describes the encoding the
transform produced. DisplayEncoding.DisplayP3 output carries an ICC v4
Display P3 profile (D65 white, sRGB curve, described as "Display P3"), so
ToRawPixelBuffer, Clone and the encoders that embed ICC profiles (PNG, JPEG,
TIFF, JPEG XL) pass it on. DisplayEncoding.Srgb output carries no profile
(no profile means sRGB). DisplayEncoding.Other output also carries none - the
library cannot know what it is - so supply the profile that describes it,
or it will be read as sRGB. Set ViewTransformOptions.IccProfile (null by
default): the produced image then carries a copy of that profile instead
of the automatic one, whatever the output encoding. The profile is
metadata only; it never changes the pixels. Saving P3 output as JPEG XL
writes its profile; setting JxlEncoder.ColorEncoding to an enumerated P3
encoding instead tags the file with that encoding (see COLOR, ICC AND HDR).

Premultiplied output: ViewTransformOptions.Alpha = AlphaOutput.Premultiplied
multiplies the encoded colour by alpha, but nothing in the image records
that. Processing, the encoders and ToRawPixelBuffer (which always labels its
buffer PixelAlphaRepresentation.Unassociated) treat the pixels as straight.
Use it only to hand pixels to something that wants premultiplied alpha, and
build the buffer yourself:

    using var img = (Image<Rgba32>)ViewTransform.AgX(film, new AgxOptions
        { Display = DisplayEncoding.DisplayP3,
          Alpha = AlphaOutput.Premultiplied });
    byte[] bytes = new byte[img.Width * img.Height * 4];
    img.CopyPixelDataTo(bytes);
    var px = new RawPixelBuffer(bytes, img.Width, img.Height, img.Width * 4,
        RawPixelLayout.Rgba8888, PixelAlphaRepresentation.Associated,
        img.Metadata.IccProfile?.ToByteArray());
    // Skia: SKAlphaType.Premul, SKColorSpace.CreateIcc(px.IccProfile)

(Bits16: Image<Rgba64>, width * 8 bytes per row, RawPixelLayout.Rgba16161616.)
To save or process the image, keep the default AlphaOutput.Straight.

The AgX stages: Rec.709 to Rec.2020; inset matrix (primaries pulled toward
white and rotated); per-channel log2 encoding between MinExposure and
MaxExposure stops around MiddleGrey; optional look; per-channel sigmoid
(pivot, slope, toe and shoulder powers); linearisation (CurveExponent);
partial hue restoration (HueRestoration); outset matrix; display primaries;
display encoding. Every value is an AgxParameters property
(`AgxParameters.Default with { Slope = 2.6f }`); matrices are derived from
them at run time. AgxLook is an ASC CDL style grade in the log domain:
`new AgxLook { Name = "Mine", Slope = 1.1f, Offset = -0.05f, Power = 1.0f,
Saturation = 1.2f }`.

ANY TRANSFORM, SAME OUTPUT STAGE. IColorTransform is the shared core: it
converts straight-alpha scene-linear Rec.709 RGBA floats (already exposed and
sanitized) to display-encoded values in place, leaves alpha alone, reports its
ProviderId, Name and OutputEncoding, and must be safe to call from several
threads at once. Run any implementation through the same exposure, dither and
quantize stages with:

    ViewTransform.Apply(film, transform, new ViewTransformOptions { ... })

PROVIDERS AND FALLBACK POLICY. An IColorManagementProvider (Id, Name,
IsAvailable, Detail, CreateTransform(ColorTransformRequest)) creates
transforms its own way - for example from a configuration file named in
ColorTransformRequest.Source plus Display, View and Look names. Register it
explicitly (no reflection or assembly scanning; trimming and NativeAOT safe):

    ColorManagement.Register(myProvider);
    ColorManagementCapabilities caps = ColorManagement.GetCapabilities();
    var request = new ColorTransformRequest
    {
        ProviderId = "my.provider", Source = "/path/config", Display = "sRGB",
        View = "AgX", Look = null,
    };
    using Image image = ViewTransform.Apply(film, request,
        ExternalProviderPolicy.PreferExternal, new AgxOptions());
    ColorTransformTag tag = image.Metadata.ColorTransformTag;
    // tag.ProviderId, tag.TransformName, tag.IsFallback, tag.FallbackReason

ColorManagement.Resolve(request, policy, fallbackOptions) returns a
ResolvedColorTransform (an IColorTransform plus its Tag). PreferExternal uses
the built-in AgX transform when the requested provider is not registered, is
unavailable, throws or returns null, and records that in the tag
(IsFallback = true, FallbackReason). RequireExternal throws
ColorManagementException instead - a caller who asked for a specific provider
never silently gets a substitute. The built-in provider (Id "codebrix.agx",
ColorManagement.BuiltInAgx) is always registered and cannot be removed.

Every image produced by ViewTransform carries a ColorTransformTag in
ImageMetadata.ColorTransformTag (copied by Clone; not written to files).

LUT CHAINS. A LutChain (CodeBrix.Imaging.ViewTransforms.Chains) is a view
transform built from stages the caller supplies, evaluated directly per pixel
in the order given (more precise than baking). It is an ALTERNATIVE to AgX,
never applied on top of it (AgX twice ruins the image). CodeBrix.Imaging
includes no third-party LUTs: the tables come from the caller at run time.

    using CodeBrix.Imaging.ViewTransforms.Chains;
    using CodeBrix.Imaging.ViewTransforms.Luts;

    var chain = new LutChain(new LutChainStage[]
    {
        MatrixStage.Conversion(LinearPrimaries.Rec709, LinearPrimaries.Rec2020),
        new Log2ShaperStage(middleGrey: 0.18f, minExposure: -10f, maxExposure: 6.5f),
        new Lut3DStage(CubeLutFile.ReadFile("look.cube").Lut3D),  // tetrahedral
    }, DisplayEncoding.Srgb, name: "my look");
    using Image image = ViewTransform.Apply(film, chain, new ViewTransformOptions());
    // tag.ProviderId == "codebrix.lutchain" (ColorManagement.BuiltInLutChainProviderId)

Stages:
    MatrixStage(float[9] rowMajor) / MatrixStage.Conversion(from, to) / .Invert()
        3x3 matrix; LinearPrimaries Rec709, Rec2020, DisplayP3 (D65).
    Log2ShaperStage(middleGrey, minExposure, maxExposure, inverse)
        x = clamp((log2(v / grey) - min) / (max - min), 0, 1); inverse decodes.
        .Encode(v) / .Decode(x) / .CreateInverse() / LinearMinimum / LinearMaximum.
    Lut1DStage(Lut1D)            per-channel curves, or a 1-D shaper.
    Lut3DStage(Lut3D, LutInterpolation.Tetrahedral | Trilinear)
    CdlStage(slope, offset, power, saturation) (or per-channel spans)
        x = max(x * slope + offset, 0) ^ power, then saturation about Rec.709
        luma; not clamped at 1.
    DisplayEncodingStage(DisplayEncoding.Srgb | DisplayP3, decode: false)
        clamp 0..1 + piecewise sRGB curve (P3: primaries converted first).
Every stage has Sample(r, g, b, out r, out g, out b) for single colours.

A BARE 3-D LUT ON SCENE-LINEAR DATA CLIPS EVERYTHING ABOVE 1.0 (the top of a
normal table domain). For HDR input put a shaper first - Log2ShaperStage, or
the 1-D shaper of a combined .cube - and use a table built for the shaped
values. Each table's DOMAIN_MIN / DOMAIN_MAX (and LUT_1D_INPUT_RANGE /
LUT_3D_INPUT_RANGE) is honoured: input is normalised through it and clamped
to it. The chain does not infer its output encoding: pass the
DisplayEncoding its last stage produces (default Srgb; Other for anything
else). The first stage sees exposed, sanitized scene-linear Rec.709
(0..65504, straight alpha); alpha is never touched. LutChain is immutable and
thread-safe (the pipeline calls it on row bands in parallel).

    LutChain.FromCubeFile("display.cube")      // table, curves, or shaper+table
    LutChain.FromCube(CubeLutFile.Parse(text, "name"), LutInterpolation.Trilinear)

.cube FILES (CodeBrix.Imaging.ViewTransforms.Luts). CubeLutFile.ReadFile /
Read(stream) / Parse(text) return a CubeLut (Lut3D, Lut1D, or both for a
combined shaper + table file; Title, Name, IsCombined). CubeLutFile.Write /
ToText write a Lut3D, a Lut1D or a CubeLut (combined files are written as
LUT_1D_SIZE + LUT_1D_INPUT_RANGE, LUT_3D_SIZE, shaper rows then table rows),
LF line endings, invariant culture, shortest round-tripping decimals, never
exponent notation. Lut3D.Sample / Lut1D.Sample evaluate one colour.
LutComposer.Compose(layers) folds LutLayer tables (each with an apply-at
percentage, 0 to 100) into one effective Lut3D over 0..1.

LOOKS (CodeBrix.Imaging.ViewTransforms.Looks). A ColorLook is a CDL or a LUT
(any LutChainStage list) plus a LookPlacement; LookColorTransform wraps ANY
IColorTransform (AgX, a LutChain, an external provider's transform, or a
ResolvedColorTransform) with looks:

    using CodeBrix.Imaging.ViewTransforms.Looks;

    var looked = new LookColorTransform(new AgxColorTransform(),
        ColorLook.Cdl(LookPlacement.PreTransform, slope: 1.2f, name: "warm"),
        ColorLook.FromLut(LookPlacement.PostTransform, gradeLut, name: "teal"));
    using Image image = ViewTransform.Apply(film, looked, options);

    PreTransform   scene-linear, before the view transform; the result is
                   sanitized (negatives/NaN to 0, above 65504 clamped).
    LogDomain      inside the view transform. AgX: one uniform CDL look
                   becomes its AgxLook (same as AgxOptions.Look; the AgX
                   transform must not already have a look). LutChain: the
                   look's stages run right after the chain's first forward
                   Log2ShaperStage. Anything else (external transforms, AgX
                   with a LUT look, a chain without a log2 shaper) throws
                   NotSupportedException - ask the provider for the look via
                   ColorTransformRequest.Look instead.
    PostTransform  display-encoded, after the view transform.
ColorLook.Cdl(placement, slope, offset, power, saturation, name),
ColorLook.FromLut(placement, lut3D, interpolation, name),
ColorLook.FromCube(placement, cubeLut), new ColorLook(name, placement, stages).
The wrapper keeps the wrapped transform's ProviderId and OutputEncoding; its
Name (and the image tag's TransformName) appends the looks and placements,
e.g. "... + looks warm (pre-transform), teal (post-transform)". A fallback
recorded by ColorManagement.Resolve is kept in LookColorTransform.Tag.

BAKING (optional). ColorTransformBaker.Bake(transform, options) turns ANY
IColorTransform - a LutChain, the built-in AgX transform, a transform with
looks - into one 1-D shaper + 3-D table (a combined CubeLut), e.g. to write a
.cube for a GPU shader or a browser:

    CubeLut baked = chain.Bake();      // or ColorTransformBaker.Bake(agx, opts)
    CubeLutFile.Write(baked, "chain.cube");
    LutChain again = LutChain.FromCube(baked);   // apply the bake on the CPU

LutBakeOptions: LutSize (default 33, 2..129), ShaperSize (default 16384,
2..65536), Shaper (a Log2ShaperStage giving the HDR range; default: the
chain's own leading Log2ShaperStage, else -10..+6.5 stops around 0.18; values
above its LinearMaximum clip), Title. The shaper samples its input linearly
(the .cube format has no log shaper), so the bake is least precise in the
deepest shadows; applying the stages directly is always more precise.

================================================================================

CONFIGURATION, MEMORY AND PARALLELISM
=====================================
Configuration (CodeBrix.Imaging) is the per-operation policy object.
`Configuration.Default` is the shared global instance; clone or construct your
own before changing anything in a library or a server.

    public Configuration()
    public Configuration(params IConfigurationModule[] configurationModules)
    public static Configuration Default { get; }
    public int MaxDegreeOfParallelism { get; set; }       // -1 or >= 1
    public int StreamProcessingBufferSize { get; set; }
    public bool PreferContiguousImageBuffers { get; set; }
    public IDictionary<object, object> Properties { get; }
    public IEnumerable<IImageFormat> ImageFormats { get; }
    public ReadOrigin ReadOrigin { get; set; }            // Begin | Current
    public ImageFormatManager ImageFormatsManager { get; }
    public MemoryAllocator MemoryAllocator { get; set; }
    public void Configure(IConfigurationModule configuration)
    public Configuration CreateSandboxed(int allocationLimitMegabytes)
    public Configuration Clone(bool doShallowClone = false)

`MaxDegreeOfParallelism` of 0 or below -1 throws ArgumentOutOfRangeException.

`Clone()` returns an INDEPENDENT copy: its own ImageFormatsManager holding the
same formats, encoders, decoders and detectors (same detector order), its own
Properties dictionary holding the same entries (values are not copied), plus
PreferContiguousImageBuffers and the other settings. Registering a decoder or
format on the copy does not change the source, so `Configuration.Default.Clone()`
is a safe way to customise formats. `Clone(doShallowClone: true)` is the older
shallow copy: it SHARES the source's ImageFormatsManager (a registration on
either changes both) and copies neither Properties nor
PreferContiguousImageBuffers. Both share the MemoryAllocator, which is meant to
be process-wide. CreateSandboxed uses the independent copy.

    var config = Configuration.Default.Clone();
    config.MaxDegreeOfParallelism = 2;
    config.PreferContiguousImageBuffers = true;
    using var image = Image.Load(config, "photo.jpg");

`CreateSandboxed(int allocationLimitMegabytes)` returns a configuration whose
allocator refuses to exceed the given budget — the right way to process
untrusted uploads without a decompression bomb exhausting memory.

ImageFormatManager (CodeBrix.Imaging.Formats) is the registry behind
`Configuration.ImageFormatsManager`:

    public IEnumerable<IImageFormat> ImageFormats { get; }
    public void AddImageFormat(IImageFormat format)
    public IImageFormat FindFormatByFileExtension(string extension)
    public IImageFormat FindFormatByMimeType(string mimeType)
    public IImageFormat FindFormatByEncoder(IImageEncoder encoder)
    public void SetEncoder(IImageFormat imageFormat, IImageEncoder encoder)
    public void SetDecoder(IImageFormat imageFormat, IImageDecoder decoder)
    public IImageEncoder FindEncoder(IImageFormat format)
    public IImageDecoder FindDecoder(IImageFormat format)
    public void AddImageFormatDetector(IImageFormatDetector detector)
    public void ClearImageFormatDetectors()

Setting a default encoder once, for every subsequent extension-based Save:

    Configuration.Default.ImageFormatsManager.SetEncoder(
        JpegFormat.Instance, new JpegEncoder { Quality = 80 });

MEMORY (CodeBrix.Imaging.Memory)

    public abstract class MemoryAllocator
    {
        public static MemoryAllocator Default { get; }
        public static MemoryAllocator Create();
        public static MemoryAllocator Create(MemoryAllocatorOptions options);
        public abstract IMemoryOwner<T> Allocate<T>(int length,
            AllocationOptions options = AllocationOptions.None) where T : struct;
        public virtual void ReleaseRetainedResources();
    }

    AllocationOptions:  None | Clean
    SimpleGcMemoryAllocator — a plain GC-backed allocator for tests or
    memory-constrained hosts.

`ReleaseRetainedResources()` drops pooled buffers; call it after a burst of
large image work in a long-running process. Disposal of IMemoryOwner<T> is
idempotent.

MemoryDiagnostics (CodeBrix.Imaging.Diagnostics) helps find leaks:

    public static event UndisposedAllocationDelegate UndisposedAllocation;
    public static int TotalUndisposedAllocationCount { get; }

PARALLELISM (CodeBrix.Imaging.Advanced)

    public readonly struct ParallelExecutionSettings
    {
        public const int DefaultMinimumPixelsProcessedPerTask = 4096;
        public ParallelExecutionSettings(int maxDegreeOfParallelism,
                                         MemoryAllocator memoryAllocator);
        public MemoryAllocator MemoryAllocator { get; }
        public int MaxDegreeOfParallelism { get; }
        public int MinimumPixelsProcessedPerTask { get; }
        public ParallelExecutionSettings MultiplyMinimumPixelsPerTask(int multiplier);
        public static ParallelExecutionSettings FromConfiguration(
            Configuration configuration);
    }

`ParallelRowIterator.IterateRows` / `IterateRowIntervals` run an
IRowOperation / IRowIntervalOperation across a Rectangle using those settings.

VISITOR PATTERN — recovering the pixel type of a non-generic Image:

    public static void AcceptVisitor(this Image source, IImageVisitor visitor)
    public static Task AcceptVisitorAsync(this Image source,
        IImageVisitorAsync visitor, CancellationToken cancellationToken = default)

    // IImageVisitor:      void Visit<TPixel>(Image<TPixel> image);
    // IImageVisitorAsync: Task VisitAsync<TPixel>(Image<TPixel> image,
    //                                             CancellationToken token);

================================================================================

OTHER PUBLIC TYPES YOU MAY ENCOUNTER
====================================
Types that show up in signatures, IntelliSense or debugger output but are not
part of a headline scenario.

CodeBrix.Imaging
    IImage : IImageInfo, IDisposable   the non-generic image contract.
    IImageInfo                         header-only description (Width, Height,
                                       PixelType, Metadata, Format,
                                       H/V Resolution).
    IDeepCloneable, IDeepCloneable<T>  implemented by the metadata profiles.
    IndexedImageFrame<TPixel>          the palettised result a quantizer
                                       produces: Configuration, Width, Height,
                                       ReadOnlyMemory<TPixel> Palette,
                                       DangerousGetRowSpan(int),
                                       GetWritablePixelRowSpanUnsafe(int).
    GeometryUtilities                  DegreeToRadian(float),
                                       RadianToDegree(float).
    IConfigurationModule               a format's registration hook, used by
                                       Configuration.Configure(...).
    ImageExtensions, ImageInfoExtensions, GraphicOptionsDefaultsExtensions
                                       the static extension holders whose
                                       methods are documented above.

CodeBrix.Imaging.Formats
    UnknownImageFormat                 the IImageFormat placeholder used when
                                       no registered format matched.
    IImageFormatDetector               plug in your own signature sniffing via
                                       ImageFormatManager.AddImageFormatDetector.
    IImageInfoDetector                 implemented by every decoder; backs
                                       Image.Identify.
    IImageFormat<TFormatMetadata> and IImageFormat<TFormatMetadata,
    TFormatFrameMetadata>              the generic format interfaces that make
                                       GetFormatMetadata type-safe.

CodeBrix.Imaging.PixelFormats
    IPixel, IPixel<TSelf>              the pixel-struct contract; consumers see
                                       it as the constraint
                                       `where TPixel : unmanaged, IPixel<TPixel>`.
    IPackedVector<TPacked>             PackedValue accessor.
    PixelOperations<TPixel>            bulk conversion between pixel types;
                                       reached via TPixel.CreatePixelOperations().
    PixelBlender<TPixel>               abstract Blend(background, source,
                                       amount) and span-based Blend overloads;
                                       the concrete blenders are the
                                       colour-mode x alpha-mode combinations
                                       selected by PixelColorBlendingMode and
                                       PixelAlphaCompositionMode.
    PixelAlphaRepresentation           None | Unassociated | Associated.
    PixelConversionModifiers           flags used by ProcessPixelRowsAsVector4.

CodeBrix.Imaging.Memory
    Buffer2D<T>                        the pixel buffer behind an image frame.
    Buffer2DRegion<T>                  a rectangular view over a Buffer2D<T>:
                                       Rectangle, Buffer, Width, Height,
                                       Stride, DangerousGetRowSpan(int),
                                       GetSubRegion(...).
    IMemoryGroup<T>, MemoryGroupEnumerator<T>
                                       the discontiguous-buffer abstraction
                                       returned by GetPixelMemoryGroup.
    RowInterval                        a [start, end) row range used by the
                                       parallel iterator.
    MemoryAllocatorOptions             AllocationLimitMegabytes and friends,
                                       passed to MemoryAllocator.Create.

CodeBrix.Imaging.Advanced
    IRowOperation, IRowOperation<TBuffer>, IRowIntervalOperation,
    IRowIntervalOperation<TBuffer>     the operations ParallelRowIterator runs.
    ArchitectureInfo                   IsRiscVArchitecture, used internally
                                       to pick a RISC-V-safe path in the
                                       JPEG encoder.

CodeBrix.Imaging.Fonts
    IFontCollection, IReadOnlyFontCollection, IReadOnlySystemFontCollection
                                       the collection contracts behind
                                       FontCollection and SystemFonts.
    FontMetrics                        ascender/descender/line-gap, x-height,
                                       cap height, variation axes and the
                                       glyph tables for a face.
    GlyphMetrics, Glyph, GlyphBounds, GlyphColor, GlyphRendererParameters,
    GlyphType (Fallback | Standard | ColrLayer)
                                       the per-glyph layout and rasterization
                                       data.
    IGlyphRenderer, IColorGlyphRenderer, IGlyphDecorationRenderer,
    IGlyphRendererExtensions           implement these to rasterize text into
                                       something other than an Image.
    FontDescription                    LoadDescription(path/stream) reads a
                                       font's family/sub-family/style without
                                       loading the whole face.
    TextAttributes                     None | Subscript | Superscript; the run
                                       attribute carried by TextRun.
    ColorFontFormat                    the colour-font table format reported by
                                       Font.ColorFormat.
    CodeBrix.Imaging.Fonts.Unicode.CodePoint
                                       the Unicode scalar type used by
                                       Font.GetGlyphs and the layout engine.
    CodeBrix.Imaging.Fonts.WellKnownIds.KnownNameIds
                                       the OpenType 'name' table ids.
    CodeBrix.Imaging.Fonts.Tables.AdvancedTypographic.Tag
                                       an OpenType feature tag, for
                                       TextOptions.FeatureTags.

CodeBrix.Imaging.Metadata.Profiles.Exif
    ExifOrientationMode                static ushort constants Unknown,
                                       TopLeft, TopRight, BottomRight,
                                       BottomLeft, LeftTop, RightTop,
                                       RightBottom, LeftBottom — the values of
                                       ExifTag.Orientation, which AutoOrient()
                                       consumes.
    ExifDataType, IExifValue, IExifValue<TValueType>, EncodedString
                                       the value model behind
                                       ExifProfile.GetValue/SetValue.
                                       IExifValue carries DataType, IsArray,
                                       Tag, GetValue() and TrySetValue(object);
                                       IExifValue<T> adds the typed
                                       `T Value { get; set; }`.

CodeBrix.Imaging.ColorSpaces.Conversion
    RgbWorkingSpace and its implementations SRgbWorkingSpace,
    Rec709WorkingSpace, Rec2020WorkingSpace, GammaWorkingSpace,
    LWorkingSpace                      selectable through
                                       ColorSpaceConverterOptions
                                       .TargetRgbWorkingSpace, with the
                                       ready-made set on RgbWorkingSpaces.
    CieXyChromaticityCoordinates, RgbPrimariesChromaticityCoordinates
                                       primaries/white-point descriptions.
    IChromaticAdaptation, VonKriesChromaticAdaptation
                                       the white-point adaptation strategy.

Format-level types that surface on the per-format Metadata objects:
    BmpFileMarkerType, BmpInfoHeaderType                             (Bmp)
    TgaImageType                                                     (Tga)
    WebpBitsPerPixel, WebpFileFormatType                             (Webp)
    TiffFormatType, TiffBitsPerSample and the
    CodeBrix.Imaging.Formats.Tiff.Constants family
    (TiffCompression, TiffPredictor, TiffPhotometricInterpretation,
    TiffSampleFormat, TiffPlanarConfiguration, TiffSubfileType,
    TiffNewSubfileType)                                              (Tiff)
    PngTextData                                                      (Png)
    CodeBrix.Imaging.PixelResolutionUnit
                                       AspectRatio | PixelsPerInch |
                                       PixelsPerCentimeter |
                                       PixelsPerMeter — the unit for
                                       ImageMetadata.ResolutionUnits.
    CodeBrix.Imaging.ByteOrder         BigEndian | LittleEndian.

Everything else in the assembly — the *Processor classes behind each Mutate
operation, the *Extensions holders, the *ConfigurationModule and
*ImageFormatDetector registrations, the several hundred pixel-blender
combination structs, the ICC tag-data-entry family and the OpenType table
readers — is implementation detail reached through the APIs documented above.

================================================================================

EXCEPTIONS AND ERROR MODEL
==========================
    CodeBrix.Imaging
        ImageFormatException : Exception
            Thrown when the library is asked to load an image whose format or
            content is invalid or unsupported.
        InvalidImageContentException : ImageFormatException
            The format was recognised but the content is corrupt.
        UnknownImageFormatException : ImageFormatException
            The byte signature matched no registered format.
        ImageProcessingException : Exception
            A processor failed while running inside Mutate()/Clone().

    CodeBrix.Imaging.Memory
        InvalidMemoryOperationException : InvalidOperationException
            An allocation request exceeded the allocator's limit (this is what
            CreateSandboxed produces), or an invalidated IMemoryGroup<T> was
            used.

    CodeBrix.Imaging.Processing.Processors.Transforms
        DegenerateTransformException
            The composed transform matrix collapses the image to zero area.

    CodeBrix.Imaging.Fonts
        FontException, FontFamilyNotFoundException, GlyphMissingException,
        InvalidFontFileException, InvalidFontTableException,
        MissingFontTableException.

Beyond these, the library uses the standard BCL exceptions: ArgumentNullException
for null images/streams/fonts, ArgumentException for a non-writable stream or an
undefined enum value, ArgumentOutOfRangeException for a bad row index or an
invalid MaxDegreeOfParallelism, NotSupportedException for an unsupported file
extension in Save/DetectEncoder and for animated WebP,
InvalidOperationException when removing the last remaining frame,
ObjectDisposedException for using or saving a disposed image, and
OperationCanceledException when a cancellation token is canceled.

Catch `ImageFormatException` to cover every "this file is not usable" case at
once — both of its subclasses derive from it.

================================================================================

COMPLETE EXAMPLES
=================

Example 1: Load, process and save in three formats
--------------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Jpeg;
    using CodeBrix.Imaging.Processing;

    using var image = Image.Load("input.jpg");

    image.Mutate(x => x
        .Resize(1920, 1080)
        .Brightness(1.1f)
        .Contrast(1.2f)
        .Saturate(1.1f));            // NOTE: Saturate, not "Saturation"

    image.Save("output.png");
    image.Save("output.webp");
    image.Save("output.jpg", new JpegEncoder { Quality = 88 });

Example 2: Thumbnail without destroying the original
----------------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Processing;

    using var original = Image.Load("large-photo.jpg");

    using var thumb = original.Clone(x => x.Resize(new ResizeOptions
    {
        Size = new Size(200, 200),
        Mode = ResizeMode.Crop,
        Position = AnchorPositionMode.Center,
        Sampler = KnownResamplers.Lanczos3
    }));

    thumb.Save("thumbnail.jpg");
    // `original` is still full size.

Example 3: Text watermark, bottom-right aligned
-----------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Fonts;
    using CodeBrix.Imaging.Fonts.Rendering;
    using CodeBrix.Imaging.PixelFormats;

    using var loaded = Image.Load("photo.jpg");
    using var image  = loaded.CloneAs<Rgba32>();

    var family = SystemFonts.TryGet("Arial", out var f)
        ? f
        : new FontCollection().Add("fonts/Roboto-Regular.ttf");
    var font = family.CreateFont(24, FontStyle.Bold);

    const string text = "(c) 2026 Contoso";
    var bounds = TextRenderingExtensions.MeasureText(text, font);

    var x = (image.Width * 0.95f) - bounds.Width;
    var y = (image.Height * 0.95f) - bounds.Height;

    // DrawText is called ON THE IMAGE — never inside Mutate().
    image.DrawText(text, font, new Rgba32(255, 255, 255, 255), x, y);

    image.Save("watermarked.jpg");

Example 4: Wrapped, centred, multi-line caption
-----------------------------------------------
    using System.Numerics;
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Fonts;
    using CodeBrix.Imaging.Fonts.Rendering;

    using var image = new Image<Rgba32>(600, 300, new Rgba32(20, 20, 30, 255));

    var collection = new FontCollection();
    var family = collection.Add("fonts/Roboto-Regular.ttf");
    var font = family.CreateFont(28);

    var options = new TextOptions(font)
    {
        Origin = new Vector2(300, 40),
        WrappingLength = 520,
        TextAlignment = TextAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        LineSpacing = 1.2f
    };

    image.DrawText("A long caption that will wrap across several lines "
                 + "inside the 520-pixel wrapping length.",
                   options, Color.White);

    image.Save("caption.png");

Example 5: Web/API pipeline, streams only, no disk I/O
------------------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Jpeg;
    using CodeBrix.Imaging.Processing;

    public static async Task<byte[]> MakeThumbnailAsync(
        Stream upload, CancellationToken token)
    {
        // Sandbox the allocator so a decompression bomb cannot exhaust
        // memory. CreateSandboxed already clones, so Default is untouched.
        var sandboxed = Configuration.Default.CreateSandboxed(
            allocationLimitMegabytes: 256);

        using var image = await Image.LoadAsync(sandboxed, upload, token);

        image.Mutate(x => x.Resize(new ResizeOptions
        {
            Size = new Size(320, 320),
            Mode = ResizeMode.Max
        }));

        using var output = new MemoryStream();
        await image.SaveAsync(output, new JpegEncoder { Quality = 75 }, token);
        return output.ToArray();
    }

Example 6: Sniff the format before committing to a decode
---------------------------------------------------------
    using CodeBrix.Imaging;

    using var stream = File.OpenRead("unknown-file");

    var format = Image.DetectFormat(stream);    // position is put back
    if (format is null)
    {
        return;                       // not an image this library understands
    }

    var info = Image.Identify(stream);
    if ((long)info.Width * info.Height > 50_000_000)
    {
        return;                       // refuse absurd dimensions
    }

    stream.Position = 0;
    using var image = Image.Load(stream);

Example 7: Raw RGBA pixel data from a native renderer
-----------------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Png;
    using CodeBrix.Imaging.PixelFormats;

    // Rgba32 expects R,G,B,A per pixel in row-major order.
    var width = 2550;                        // 8.5in at 300 DPI
    var height = 3300;                       // 11in at 300 DPI
    var pixelData = new byte[width * height * 4];
    FillFromRenderer(pixelData);

    // The 4th argument (the format) is REQUIRED.
    using var image = Image.LoadPixelData<Rgba32>(
        pixelData, width, height, PngFormat.Instance);

    image.Save("rendered-page.png", new PngEncoder());
    image.Save("rendered-page.jpg");         // saving as another format is fine

Example 8: BGRA pixel data (PDFium, Direct2D, Cairo, GDI+), with stride
-----------------------------------------------------------------------
    using System.Runtime.InteropServices;
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Png;

    // Simple case — contiguous BGRA, no row padding:
    using var simple = Image.LoadPixelDataFromBgra(
        bgraData, width, height, PngFormat.Instance);
    simple.Save("page.png", new PngEncoder());

    // Native buffers usually have a stride > width * 4 for alignment.
    // Strip the padding into a contiguous array first.
    var nativeBuffer = GetBufferFromNativeRenderer();     // IntPtr
    var stride = GetStrideFromNativeRenderer();           // int

    var contiguous = new byte[width * height * 4];
    for (var y = 0; y < height; y++)
    {
        Marshal.Copy(
            nativeBuffer + (y * stride),   // source row start
            contiguous,
            y * width * 4,                 // destination row start
            width * 4);                    // pixel bytes only, no padding
    }

    using var image = Image.LoadPixelDataFromBgra(
        contiguous, width, height, PngFormat.Instance);
    image.Save("page.png", new PngEncoder());

Example 9: Palette reduction for a small PNG
--------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Png;
    using CodeBrix.Imaging.Processing;
    using CodeBrix.Imaging.Processing.Processors.Quantization;

    using var image = Image.Load("screenshot.png");

    image.Mutate(x => x.Quantize(new WuQuantizer(new QuantizerOptions
    {
        MaxColors = 64,
        Dither = KnownDitherings.FloydSteinberg
    })));

    image.Save("screenshot-small.png", new PngEncoder
    {
        ColorType = PngColorType.Palette,
        BitDepth = PngBitDepth.Bit8,
        CompressionLevel = PngCompressionLevel.BestCompression,
        ChunkFilter = PngChunkFilter.ExcludeAll
    });

Example 10: Composite a logo and flatten to JPEG
------------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Jpeg;
    using CodeBrix.Imaging.Processing;

    using var background = Image.Load("photo.png");     // may have alpha
    using var logo       = Image.Load("logo.png");

    background.Mutate(x => x
        .DrawImage(logo, new Point(24, 24), 0.8f)
        .BackgroundColor(Color.White));                 // flatten the alpha

    background.Save("branded.jpg", new JpegEncoder { Quality = 90 });

Example 11: Read and write EXIF
-------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Metadata.Profiles.Exif;

    using var image = Image.Load("photo.jpg");

    var exif = image.Metadata.ExifProfile;
    if (exif is not null)
    {
        var make  = exif.GetValue(ExifTag.Make)?.Value;
        var model = exif.GetValue(ExifTag.Model)?.Value;
        var taken = exif.GetValue(ExifTag.DateTimeOriginal)?.Value;
        Console.WriteLine($"{make} {model} {taken}");
    }

    image.Metadata.ExifProfile ??= new ExifProfile();
    image.Metadata.ExifProfile.SetValue(ExifTag.Copyright,
        "Copyright (c) 2026 Contoso");
    image.Metadata.ExifProfile.RemoveValue(ExifTag.GPSLatitude);
    image.Metadata.ExifProfile.RemoveValue(ExifTag.GPSLongitude);

    image.Save("photo-tagged.jpg");

Example 12: Per-pixel work with ProcessPixelRows
------------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.PixelFormats;

    using var image = Image.Load<Rgba32>("photo.png");

    image.ProcessPixelRows(accessor =>
    {
        for (var y = 0; y < accessor.Height; y++)
        {
            var row = accessor.GetRowSpan(y);
            for (var x = 0; x < row.Length; x++)
            {
                ref var p = ref row[x];
                if (p.R > 200 && p.G < 60 && p.B < 60)
                {
                    p = new Rgba32(0, 0, 0, 0);      // knock out reds
                }
            }
        }
    });

    image.Save("keyed.png");

Example 13: Build an animated GIF
---------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Gif;
    using CodeBrix.Imaging.PixelFormats;
    using CodeBrix.Imaging.Processing;

    using var animation = new Image<Rgba32>(200, 200, Color.Black.ToPixel<Rgba32>());
    animation.Metadata.GetGifMetadata().RepeatCount = 0;             // loop forever
    animation.Frames.RootFrame.Metadata.GetGifMetadata().FrameDelay = 8;

    for (var i = 1; i < 12; i++)
    {
        using var step = new Image<Rgba32>(200, 200);
        step.Mutate(x => x.BackgroundColor(Color.FromRgb((byte)(i * 20), 40, 90)));

        var frame = animation.Frames.AddFrame(step.Frames.RootFrame);
        frame.Metadata.GetGifMetadata().FrameDelay = 8;               // 0.08s
        frame.Metadata.GetGifMetadata().DisposalMethod =
            GifDisposalMethod.RestoreToBackground;
    }

    animation.SaveAsGif("animation.gif");

Example 14: 8bpp grayscale BMP for a document-imaging system
------------------------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Helpers;

    using var image = Image.Load("scan.jpg");

    // GDI+-compatible bytes, straight to a file:
    await image.ExportAs8bppGrayscaleBmpFormatAsync("scan-8bpp.bmp",
        BmpFormatHelper.Bt709GrayscaleColorMatrix,
        BmpIndexingMode.SystemDrawingCompatible);

    // The in-memory image is untouched and still Rgba-based:
    image.Save("scan-copy.png");

Example 15: Convert a photo library to JPEG XL
----------------------------------------------
    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Jpeg;
    using CodeBrix.Imaging.Formats.Jxl;

    foreach (string path in Directory.EnumerateFiles("photos"))
    {
        string target = Path.ChangeExtension(path, ".jxl");
        if (Image.DetectFormat(path) is JpegFormat)
        {
            // JPEG input: lossless recompression; the original JPEG can be
            // restored byte for byte later with JxlJpegTranscoder.JxlToJpeg.
            using var jpeg = File.OpenRead(path);
            using var jxl = File.Create(target);
            JxlJpegTranscoder.JpegToJxl(jpeg, jxl,
                new JxlJpegTranscodeOptions { AllowPixelFallback = true });
        }
        else
        {
            // Other formats: visually near-lossless at a quick effort.
            using var image = Image.Load(path);
            await image.SaveAsJxlAsync(target, new JxlEncoder { Effort = 3 });
        }
    }

================================================================================

MINIMUM VIABLE PROJECT
======================
    dotnet new console -n MyImageApp --framework net10.0
    cd MyImageApp
    dotnet add package CodeBrix.Imaging.ApacheLicenseForever

MyImageApp.csproj:

    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <OutputType>Exe</OutputType>
        <TargetFramework>net10.0</TargetFramework>
        <Nullable>disable</Nullable>
        <ImplicitUsings>enable</ImplicitUsings>
      </PropertyGroup>
      <ItemGroup>
        <PackageReference Include="CodeBrix.Imaging.ApacheLicenseForever" />
      </ItemGroup>
    </Project>

Program.cs:

    using CodeBrix.Imaging;
    using CodeBrix.Imaging.Formats.Jpeg;
    using CodeBrix.Imaging.Processing;

    using var image = Image.Load("input.jpg");

    image.Mutate(x => x
        .Resize(800, 0)             // 0 preserves the aspect ratio
        .Grayscale());

    image.Save("output.jpg", new JpegEncoder { Quality = 85 });

    Console.WriteLine($"Wrote {image.Width}x{image.Height}");

    dotnet build
    dotnet run

================================================================================

PERFORMANCE TIPS
================
 1. CHAIN INSIDE ONE Mutate(). Every Mutate() call runs its own pass over the
    pixels. `image.Mutate(x => x.Resize(...).Grayscale().Contrast(1.2f))` is
    one pipeline; three separate Mutate() calls are three pipelines.

 2. RESIZE FIRST when you are shrinking. Every later operation then works on
    far fewer pixels. Resize last when you are enlarging.

 3. USE Identify()/DetectFormat() when you only need dimensions or the format.
    They read the header, not the pixels — orders of magnitude cheaper than
    Load().

 4. PICK THE NARROWEST PIXEL TYPE. Rgb24 is 25% smaller than Rgba32 when you
    have no alpha; L8 is 75% smaller for greyscale; Rgba64/Rgb48 only pay for
    themselves on genuine 16-bit sources.

 5. PREFER Mutate() OVER Clone() unless you actually need the original — Clone
    allocates a second full-size buffer that you must also dispose.

 6. USE LoadPixelDataFromBgra INSTEAD OF A MANUAL BYTE SWAP. It reorders
    channels with the portable .NET vector shuffle directly into the
    destination buffer, avoiding both a per-pixel loop and an intermediate
    array.

 7. USE ProcessPixelRows, NOT the [x, y] indexer, for whole-image passes. The
    indexer does bounds checking per access; row spans do not.

 8. STREAM IN WEB/API CODE. Load and Save through streams; never round-trip
    through a temp file.

 9. SET MaxDegreeOfParallelism on a cloned Configuration when you run several
    image operations concurrently, so they do not oversubscribe the thread
    pool against each other.

10. CALL MemoryAllocator.Default.ReleaseRetainedResources() after a burst of
    large-image work in a long-running process, to return pooled buffers.

11. TUNE THE ENCODER. PngCompressionLevel.BestSpeed vs BestCompression is a
    large time/size trade; JpegEncoder.Quality below about 80 shrinks files
    fast; PngChunkFilter.ExcludeAll strips metadata chunks.

12. QUANTIZE BEFORE SAVING INDEXED PNG/GIF/BMP so you control the palette
    and dithering instead of taking the encoder's defaults.

13. NO NATIVE DEPENDENCIES, NO WARM-UP. There is nothing to install and
    nothing to initialize; the same code runs identically on Windows, Linux
    and macOS.

14. PICK A JPEG XL EFFORT DELIBERATELY. JxlEncoder uses all cores by
    default (Configuration.MaxDegreeOfParallelism) and Effort 7 encodes a large
    photo in seconds; efforts 8-10 cost much more. When throughput across many
    concurrent encodes matters, lower the effort or the per-encode
    parallelism. Use JxlJpegTranscoder.JpegToJxl (no pixel re-encode) for JPEG
    input. Decoding is fast at every effort.

================================================================================

COMMON PITFALLS TO AVOID
========================
 1. DO NOT write `using CodeBrix.Imaging.Drawing;` for text rendering. That
    namespace is not part of THIS package and the using directive does not
    compile unless the consuming project also references one of the separate
    CodeBrix.Imaging.Drawing packages (see pitfall 21). Text rendering here is
    `using CodeBrix.Imaging.Fonts;` plus `using CodeBrix.Imaging.Fonts.Rendering;`.

 2. DO NOT call DrawText inside Mutate(). `image.Mutate(x => x.DrawText(...))`
    does not compile — DrawText is an extension on Image / Image<TPixel>:
        image.DrawText(text, font, color, x, y);

 3. DO NOT call `.Saturation(...)`. The method is `.Saturate(float amount)`.

 4. DO NOT confuse the package id with the namespace. Package:
    CodeBrix.Imaging.ApacheLicenseForever. Namespace: CodeBrix.Imaging.

 5. DO NOT use SixLabors.* namespaces or add the upstream packages. All types
    were renamed into CodeBrix.Imaging.*, and having both in one project
    produces ambiguous-reference errors.

 6. DO NOT call Image.LoadPixelData with three arguments. The IImageFormat
    fourth argument is mandatory here. Pass PngFormat.Instance or whichever
    format applies. Without it the compiler reports CS1503 against the
    LoadPixelData(Configuration, RawPixelBuffer, IImageFormat) overload -
    the fix is still the missing fourth argument.

 7. DO NOT feed BGRA bytes to LoadPixelData<Rgba32>. Red and blue will be
    swapped. Use LoadPixelDataFromBgra.

 8. DO NOT confuse stride with width when copying from a native buffer.
    Stride is often larger than width * bytesPerPixel because of alignment
    padding; index the source by stride and the destination by width * 4.

 9. DO NOT forget `stream.Position = 0` after Identify (or DetectFormatAsync)
    before loading from the same stream. Configuration.ReadOrigin defaults to
    ReadOrigin.Current, so nothing rewinds the stream for you unless you set
    ReadOrigin.Begin. (DetectFormat on a seekable stream already puts the
    position back.)

10. DO NOT forget `using CodeBrix.Imaging.Processing;`. Without it Resize,
    Crop, Grayscale, Mutate and Clone are simply not visible, and the error
    ("no definition for 'Mutate'") does not name the missing namespace.

11. DO NOT use the [x, y] indexer on a non-generic Image — it only exists on
    Image<TPixel>. Load with Image.Load<Rgba32>(...) or call CloneAs<Rgba32>().

12. DO NOT let a PixelAccessor or a row Span escape the ProcessPixelRows
    callback, and do not dispose the image while a Memory obtained from
    DangerousTryGetSinglePixelMemory is still in use.

13. DO NOT expect ExportAs8bppGrayscaleBmpFormat to behave like Save. It
    bypasses the encoder pipeline, does not update Metadata.ExpectedFormat,
    and leaves the in-memory image unchanged. A custom ColorMatrix only
    changes the RGB weighting — the output is always grayscale.

14. DO NOT assume system fonts exist. Containers and CI agents frequently have
    none. `SystemFonts.Get(name)` and `FontCollection.Get(name)` throw
    FontFamilyNotFoundException when the family is missing; prefer
    `SystemFonts.TryGet(...)` with a FontCollection fallback, and ship the
    .ttf files you depend on as embedded resources or content.

15. DO NOT expect automatic font fallback. Unresolved codepoints render as
    .notdef unless you populate TextOptions.FallbackFontFamilies yourself.

16. DO NOT save an image with alpha to JPEG and expect transparency. Flatten
    it first with `.BackgroundColor(Color.White)`.

17. DO NOT use ExportFrame when you meant CloneFrame. ExportFrame REMOVES the
    frame from the source image; removing the only remaining frame throws
    InvalidOperationException.

18. DO NOT mutate Configuration.Default in library or server code. Clone it,
    or use CreateSandboxed, so you do not change global behaviour for
    everyone else in the process.

19. DO NOT skip disposal. Image, ImageFrame and IMemoryOwner<T> all hold
    pooled buffers. Dispose is idempotent, so `using` everywhere is safe.

20. DO NOT decode untrusted input without limits. Use
    `Configuration.CreateSandboxed(...)`, check `Image.Identify` dimensions
    first, and set `GifDecoder.MaxFrames` / `FrameDecodingMode.First` for
    multi-frame formats.

21. DO NOT try to draw shapes or freehand strokes with this package. There is
    no DrawLine / DrawPolygon / FillPath / Brush / Pen here, and adding a
    `using CodeBrix.Imaging.Drawing;` does not create one. That namespace
    ships in a separate NuGet package, and the consuming project must
    reference it: CodeBrix.Imaging.Drawing.ApacheLicenseForever (SkiaSharp-
    backed) or CodeBrix.Imaging.Drawing.NoSkia.ApacheLicenseForever (fully
    managed, no native dependency). Its entry point is DrawingSession, its
    model types live in CodeBrix.Imaging.Drawing.Models, and the bridge back
    to this package is `using CodeBrix.Imaging.Drawing.Extensions;` plus
    session.ExportImagingImage(session.DefaultExportSize), which returns an
    Image<Rgba32> (the output size is required; there is no parameterless
    overload). Both
    packages carry all three namespaces. Read that package's own
    AGENT-README.txt before using it.

22. DO NOT expect JxlJpegTranscoder.JxlToJpeg to work on every .jxl file. Only
    files produced from a JPEG by JpegToJxl carry reconstruction data; check
    JxlMetadata.HasJpegReconstruction first. For any other .jxl, decode with
    Image.Load and re-encode with JpegEncoder (lossy).

23. DO NOT keep JxlAnimationFrame objects alive. Each frame owns a pooled
    buffer; dispose it after presenting, or the reader's memory grows with
    every retained frame.

24. DO NOT pass normalized (-1..1) values to FontVariation. Values are in the
    axis's own units - FontVariation.Weight(700), not 0.6 - and are clamped
    to the axis range, so a normalized value silently becomes the axis
    minimum or a near-default instance. Read Font.VariationAxes for ranges.

25. DO NOT expect a variation instance to be hinted, or a static font's
    "Bold" face to be picked by FontVariation.Weight(700). HintingMode is
    ignored for instances, and variation values only apply to a font that
    has the matching axis (FontStyle still selects faces in a family).

26. DO NOT hand Imaging pixels to Skia (CodeBrix.GraphicsCore, SkiaSharp) as
    premultiplied. Imaging pixels are straight alpha: SKAlphaType.Premul makes
    every partly transparent pixel the wrong colour. Use ToRawPixelBuffer /
    LoadRawPixelBuffer and map its Layout and Alpha one-to-one (see PIXEL
    ACCESS, "4. HANDING PIXELS TO A GRAPHICS LIBRARY"); it also packs the rows
    and carries the ICC profile.

27. DO NOT expect 16-bit PGM/PPM files written by older builds of this
    library to read correctly. Those builds stored binary 16-bit samples
    (maxval above 255) least significant byte first; the Netpbm format, and
    this library now, use most significant byte first, so such files load
    with every sample byte-swapped. Nothing in the file shows which order it
    uses. Re-encode them with the build that wrote them (to 8-bit samples or
    another format), or swap each byte pair of the raster before loading.

28. DO NOT treat TextRun.End as inclusive. End is exclusive: for "ab", a run
    with Start = 0, End = 1 covers only "a", and the "b" is laid out in
    TextOptions.Font. Set End to the grapheme index just past the run.

29. DO NOT expect a 16-bit PNG transparent-colour key (TransparentL16 /
    TransparentRgb48, in a tRNS chunk) written by older builds of this
    library to select the same pixels. Those builds stored the key least
    significant byte first; the PNG specification, other tools, and this
    library now use most significant byte first. Such a file still loads,
    but the byte-swapped key makes a different colour (usually none)
    transparent. Re-save it with the build that wrote it after clearing
    HasTransparency, or correct the key in PngMetadata and save it again.

================================================================================

WHAT THIS PACKAGE DOES NOT DO
=============================
It is a raster imaging + text-rasterization library. It does NOT provide:

  - Vector shape drawing. There are no DrawLine / DrawPolygon / FillPath /
    Brush / Pen APIs. Compositing (DrawImage) and text (DrawText) are the only
    ways to draw onto an image IN THIS PACKAGE.
    For shapes and freehand strokes, the CodeBrix family provides a separate
    package -- CodeBrix.Imaging.Drawing.ApacheLicenseForever (SkiaSharp-backed)
    or CodeBrix.Imaging.Drawing.NoSkia.ApacheLicenseForever (fully managed,
    no native dependency). Reference one of them, then use its DrawingSession:
    DrawLine, DrawArrow, DrawCircle, DrawEllipse, DrawRectangle and
    DrawPolyline draw onto a calibrated canvas, and
    ExportImagingImage(session.DefaultExportSize) hands the result back to
    this package as an Image<Rgba32>. Read that package's own
    AGENT-README.txt; it is a session-based API, not a set of
    Mutate() extensions.
  - SVG parsing or rendering.
  - PDF reading, writing or rendering.
  - RAW camera formats (.CR2, .NEF, .ARW, .DNG) or HEIF/HEIC/AVIF.
  - JPEG 2000, ICO, PSD or DICOM.
  - Animated WebP. WebP encoding is single-frame only, and decoding an
    animated WebP throws NotSupportedException. Use GIF or JPEG XL for
    animation.
  - Animated PNG (APNG). An APNG loads as its default image only (its
    animation chunks are skipped), and the PNG encoder writes one frame.
  - Video decoding, encoding or frame extraction; camera/webcam capture.
  - OCR, barcode reading, face/object detection or any ML inference.
  - GPU-accelerated processing. Everything runs on the CPU: parallel row
    iteration plus, in many code paths, the portable .NET vector APIs (SIMD
    on whatever the runtime accelerates), with scalar fallbacks.
  - Any UI, window, or screen-capture surface.
  - General colour-management operations for arbitrary loaded images. The
    JPEG XL codec and CMYK JPEG decoding have their own managed color
    conversion; the other codecs read and write ICC profiles as metadata and
    never transform pixels (see IMAGE METADATA AND PROFILES, "ICC", for which
    codecs carry them). CodeBrix.Imaging.ViewTransforms turns scene-linear
    float renders into display images (see "VIEW TRANSFORMS FOR SCENE-LINEAR
    RENDERS"); it does not convert loaded images between ICC profiles, and
    it reads only .cube lookup tables (no .spi1d / .spi3d / .3dl / OCIO
    configurations).
  - Rich text layout beyond a single TextOptions block — no HTML/RTF, no
    tables, no inline images (TextRun gives per-range font and decoration
    only).

For PDF generation and rendering, the CodeBrix family provides a separate
package (CodeBrix.PdfDocuments) — read that package's own AGENT-README.

================================================================================

WORKING EXAMPLES ON GITHUB
==========================
The test project is a working, compiling reference for nearly every API in
this document. When something here is not enough, read the test:

    https://github.com/ellisnet/CodeBrix.Imaging/tree/main/tests/CodeBrix.Imaging.Tests

Feature-to-test-file map (all paths under tests/CodeBrix.Imaging.Tests/):

  Mutate operations end to end — invert, grayscale, black-white, sepia,
  kodachrome, polaroid, lomograph, brightness, contrast, saturate, lightness,
  hue, opacity, gaussian blur/sharpen, box blur, bokeh blur, flip, rotate,
  rotate-flip, pixelate, oil paint, vignette, glow, detect edges, auto-orient,
  histogram equalization, binary threshold, DrawImage compositing, text
  rendering with MeasureText, and format conversions:
    Core/ImageManipulationTests.cs
    (the single most comprehensive file — start here)

  Construction, load from stream/resource, Save and SaveAsync with explicit
  encoders, CloneAs, disposal semantics, DetectFormat, Identify, Frames:
    Core/ImageTests.cs

  Configuration surface (Default, MaxDegreeOfParallelism validation,
  MemoryAllocator, registered formats):
    Core/ConfigurationTests.cs

  LoadPixelData in all its shapes and its bounds/validation behaviour:
    Core/ImageSecurityTests.cs, Core/ImageLoadPixelDataTests.cs

  Save safety (disposed images, canceled tokens) and format detection from
  a stream position:
    Core/SaveSafetyTests.cs, Core/ImageDetectFormatTests.cs

  RawPixelBuffer hand-over, including 16-bit and float precision:
    Core/ImageRawPixelBufferTests.cs, Core/ImageRawPixelBufferPrecisionTests.cs

  TIFF decompression hardening (LZW and PackBits overrun cases):
    Core/TiffDecompressionSecurityTests.cs

  TIFF at a stream position other than 0, BigTIFF, metadata cloning:
    Formats/Tiff/TiffStreamOriginTests.cs,
    Formats/Tiff/TiffLegacyOriginTests.cs, Formats/Tiff/TiffMetadataTests.cs

  PNG ICC profiles (iCCP), text chunks and 16-bit transparency:
    Formats/Png/PngDecoderTests.cs, Formats/Png/PngEncoderTests.cs

  PBM/PGM/PPM against byte arrays written from the Netpbm specification:
    Formats/Pbm/PbmDecoderTests.cs, Formats/Pbm/PbmEncoderTests.cs

  Color creation, hex and named parsing, equality, WithAlpha:
    Colors/ColorTests.cs

  Format singletons, their names/MIME types/extensions and registration:
    Formats/ImageFormatTests.cs

  Rgba32 and Bgra32 construction, packed values, conversions, and the
  Bgra32 <-> Format32bppArgb byte-layout compatibility proofs:
    PixelFormats/Rgba32Tests.cs, PixelFormats/Bgra32Tests.cs

  Font creation, styles, prototype constructors, metrics, colour fonts:
    Fonts/FontTests.cs, Fonts/FontStyleTests.cs

  FontCollection Add from path/stream/culture, TryGet, GetByCulture:
    Fonts/FontCollectionTests.cs

  FontFamily and FontDescription:
    Fonts/FontFamilyTests.cs, Fonts/FontDescriptionTests.cs

  SystemFonts access (and how to skip gracefully when the host has no fonts):
    Fonts/SystemFontsTests.cs

  The glyph rasterizer — non-zero winding fill, counters, alpha blending:
    Fonts/ImageGlyphRendererTests.cs

  Variable fonts — axes, named instances, instances by axis values,
  clamping, default-instance identity, advances, outlines, MVAR metrics,
  kerning and mark positions per instance, TrueType and CFF2 fonts:
    Fonts/VariableFontTests.cs
    (decoder details: Fonts/Variations/*Tests.cs, Fonts/Cff/CffGlyphDataTests.cs)

  TextShaper positioned glyphs, Font.RenderGlyphOutline and
  Font.TryGetGlyphMetrics, including an atlas-style usage example:
    Fonts/TextShaperTests.cs
  (mark and sub/superscript placement in TextRenderer, glyph boxes and
  TextShaper: Fonts/GlyphPlacementTests.cs)

  Empty glyphs (spaces) and FontCollection.UseLegacyEmptyGlyphLayout:
    Fonts/EmptyGlyphLayoutTests.cs

  TextRun ranges, gaps, overlaps and reuse of one TextOptions:
    Fonts/TextLayoutTests.cs

  View transforms (AgX, LUT chains, looks, baking, output ICC profile):
    ViewTransforms/ (ViewTransformTests.cs, AgxColorTransformTests.cs,
    LutChainTests.cs, LookColorTransformTests.cs,
    ColorTransformBakerTests.cs, ViewTransformIccProfileTests.cs, ...)

  8bpp grayscale BMP export against byte-exact reference files, for both
  indexing modes and all four colour matrices:
    Advanced/Format8bppIndexedTests.cs
    Advanced/BmpFormatHelperValidationTests.cs   (argument validation)

  DetectEncoder, AcceptVisitor, GetConfiguration, pixel memory access:
    Advanced/AdvancedImageExtensionsTests.cs

  ParallelExecutionSettings and ParallelRowIterator:
    Advanced/ParallelExecutionSettingsTests.cs, Advanced/ParallelRowIteratorTests.cs

  EXIF read/write round-trips, big-value paths, DeepClone, RemoveValue and
  malformed-input tolerance:
    Metadata/ExifProfileTests.cs

  XMP profile creation, GetDocument, DeepClone, ToByteArray:
    Metadata/XmpProfileTests.cs

  MemoryAllocator behaviour, IMemoryOwner<T>, idempotent disposal,
  ReleaseRetainedResources:
    Memory/MemoryAllocatorTests.cs, MemoryAllocators/MemoryAllocatorTests.cs

  Primitives — Point, Rectangle, Size:
    Primitives/PointTests.cs, Primitives/RectangleTests.cs, Primitives/SizeTests.cs

  JPEG XL (all under Formats/Jxl/):
    Identify, metadata and frame counts:     JxlHeaderTests.cs
    Lossless SaveAsJxl, metadata, animation
    and GIF timing:                          JxlPublicEncoderTests.cs
    Lossy encoding options (distance,
    quality, progressive, noise, ICC/HDR):   JxlPublicLossyEncoderTests.cs
    JPEG <-> JXL lossless transcoding:       JxlJpegTranscoderTests.cs,
                                             JxlJpegReconstructionTests.cs
    Streaming playback (JxlAnimationReader): JxlAnimationTests.cs
    Color targets, ICC and HDR tone mapping: JxlColorTests.cs, JxlHdrTests.cs
    Linear floats (ColorEncoding,
    TargetColor = LinearSrgb):               JxlLinearColorTests.cs
    ColorEncoding over an ICC profile:
        JxlEncoderColorEncodingPrecedenceTests.cs
    Raw planes, layers and EncodeRaw:        JxlRawTests.cs, JxlRawEncoderTests.cs
    Decoder resource limits:                 JxlDecodeBudgetTests.cs
    Encoder memory limits:                   JxlEncoderMemoryLimitTests.cs

Raw file content can be fetched from:

    https://raw.githubusercontent.com/ellisnet/CodeBrix.Imaging/main/<path>

================================================================================

QUICK REFERENCE CARD
====================
Install         dotnet add package CodeBrix.Imaging.ApacheLicenseForever
Namespace       CodeBrix.Imaging          License  Apache-2.0
Target          .NET 10.0+                Deps     none

LOAD / SAVE
    Load            Image.Load("f.jpg") | Image.Load<Rgba32>("f.jpg")
    LoadAsync       await Image.LoadAsync(stream, token)
    Create          new Image<Rgba32>(w, h[, backgroundPixel])
    LoadPixelData   Image.LoadPixelData<Rgba32>(bytes, w, h, PngFormat.Instance)
    LoadFromBgra    Image.LoadPixelDataFromBgra(bytes, w, h, PngFormat.Instance)
    WrapMemory      Image.WrapMemory<Rgba32>(memory, w, h, PngFormat.Instance)
    Save            image.Save("f.png") | image.Save(stream, new PngEncoder())
    SaveAs*         image.SaveAsJpeg(stream, new JpegEncoder { Quality = 85 })
    JPEG XL         image.SaveAsJxl("f.jxl", new JxlEncoder { Lossless = true })
                    new JxlEncoder { Quality = 80, Effort = 3 }   (lossy, fast)
    Bytes/base64    image.ToByteArray(PngFormat.Instance) | ToBase64String(...)
    DetectFormat    Image.DetectFormat(stream)      (seekable: position kept)
    Identify        Image.Identify(stream)          -> IImageInfo
                    (reset Position before loading the same stream)
    DetectEncoder   image.DetectEncoder("out.png")

PIPELINE
    In place        image.Mutate(x => x.Resize(w, h).Grayscale())
    Copy            using var c = image.Clone(x => x.Resize(w, h))

TRANSFORMS
    Resize          .Resize(w, h) | .Resize(new ResizeOptions { ... })
    Crop            .Crop(new Rectangle(x, y, w, h)) | .EntropyCrop()
    Pad             .Pad(w, h[, Color])
    Flip            .Flip(FlipMode.Horizontal)
    Rotate          .Rotate(90f) | .Rotate(RotateMode.Rotate90)
    RotateFlip      .RotateFlip(RotateMode.Rotate90, FlipMode.Horizontal)
    AutoOrient      .AutoOrient()
    Skew            .Skew(dx, dy)
    Affine          .Transform(new AffineTransformBuilder().AppendRotationDegrees(15))
    Projective      .Transform(new ProjectiveTransformBuilder().AppendTaper(...))
    Resamplers      KnownResamplers.Bicubic / Lanczos3 / NearestNeighbor / ...

FILTERS AND EFFECTS
    .Grayscale() .BlackWhite() .Invert() .Sepia() .Kodachrome() .Polaroid()
    .Lomograph() .Brightness(a) .Contrast(a) .Saturate(a) .Lightness(a)
    .Hue(deg) .Opacity(a) .ColorBlindness(mode) .Filter(colorMatrix)
    .GaussianBlur(sigma) .GaussianSharpen(sigma) .BoxBlur(r) .BokehBlur()
    .Pixelate(size) .OilPaint() .Vignette() .Glow() .DetectEdges()
    .HistogramEqualization() .ProcessPixelRowsAsVector4(op)

PALETTE / BINARY
    .Quantize(KnownQuantizers.Wu) | .Quantize(new WuQuantizer(options))
    .Dither(KnownDitherings.FloydSteinberg)
    .BinaryThreshold(0.5f[, BinaryThresholdMode.Luminance])
    .AdaptiveThreshold() | .BinaryDither(dither)

COMPOSITING
    .DrawImage(other, new Point(x, y), opacity)
    .BackgroundColor(Color.White)

PIXELS
    Indexer         image[x, y] = new Rgba32(r, g, b, a)     (generic only)
    Rows            image.ProcessPixelRows(a => a.GetRowSpan(y))
    Copy out        image.CopyPixelDataTo(span)
    To Skia etc.    image.ToRawPixelBuffer() | Image.LoadRawPixelBuffer(path)
    From Skia etc.  Image.LoadPixelData<Rgba32>(new RawPixelBuffer(bytes, w, h,
                        rowBytes, layout, PixelAlphaRepresentation.Associated))
    Convert         image.CloneAs<Rgb24>()

TEXT   (using CodeBrix.Imaging.Fonts; using CodeBrix.Imaging.Fonts.Rendering;)
    Font            SystemFonts.CreateFont("Arial", 24, FontStyle.Bold)
    Embedded        new FontCollection().Add("f.ttf").CreateFont(24)
    Measure         TextRenderingExtensions.MeasureText(text, font)
    Draw            image.DrawText(text, font, Color.White, x, y)
    Draw + layout   image.DrawText(text, new TextOptions(font) { ... }, color)
    NEVER           image.Mutate(x => x.DrawText(...))     <- does not compile

METADATA
    image.Metadata.ExifProfile / XmpProfile / IccProfile / IptcProfile
    image.Metadata.GetPngMetadata() / GetJpegMetadata() / GetGifMetadata() ...
    exif.SetValue(ExifTag.Copyright, "...") / exif.GetValue(ExifTag.Model)?.Value

FRAMES
    image.Frames.Count | [i] | RootFrame | AddFrame(f) | CloneFrame(i)
                       | ExportFrame(i) (removes!) | RemoveFrame(i)
    frame.Metadata.GetGifMetadata().FrameDelay = 8      // hundredths of a second
    image.Metadata.GetGifMetadata().RepeatCount = 0     // loop forever
    frame.Metadata.GetJxlMetadata().Duration = 10       // ticks (100/s default)

JPEG XL   (using CodeBrix.Imaging.Formats.Jxl;)
    JPEG -> JXL     JxlJpegTranscoder.JpegToJxl(jpegStream, jxlStream)  (lossless)
    JXL -> JPEG     JxlJpegTranscoder.JxlToJpeg(jxlStream, jpegStream)  (original bytes)
    Playback        JxlAnimationReader.Open(stream) + TryGetNextFrame(out frame)
    HDR to SDR      new JxlDecoder { TargetColor = JxlTargetColor.Srgb,
                                     TargetDisplayLuminance = 255 }
    Linear floats   new JxlEncoder { ColorEncoding = JxlColorEncodingInfo.LinearSrgb }
                    new JxlDecoder { TargetColor = JxlTargetColor.LinearSrgb }
    Raw planes      new JxlDecoder().DecodeRaw(config, stream) | encoder.EncodeRaw(raw, s)

VIEW TRANSFORM   (using CodeBrix.Imaging.ViewTransforms; ...Agx; ...Film; ...Chains; ...Looks; ...Luts;)
    Render film     ViewTransform.AgX(new SceneLinearFilm(rgba, w, h), new AgxOptions())
    Any transform   ViewTransform.Apply(film, transform, options)
    Provider        ColorManagement.Register(p); ViewTransform.Apply(film, request, policy)
    LUT chain       ViewTransform.Apply(film, new LutChain(stages...), options)   (...ViewTransforms.Chains)
    .cube file      LutChain.FromCubeFile(path) | CubeLutFile.ReadFile(path) | CubeLutFile.Write(cube, path)
    Looks           new LookColorTransform(transform, ColorLook.Cdl(LookPlacement.PreTransform, ...))
    Bake            ColorTransformBaker.Bake(transform) -> CubeLut (shaper + 3-D table)
    What made it    image.Metadata.ColorTransformTag (IsFallback, FallbackReason)

8BPP BMP   (using CodeBrix.Imaging.Helpers;)
    image.ExportAs8bppGrayscaleBmpFormat(stream[, matrix][, indexingMode])
    await image.ExportAs8bppGrayscaleBmpFormatAsync(path)
    BmpIndexingMode.Normal | BmpIndexingMode.SystemDrawingCompatible

CONFIG
    Configuration.Default.Clone() (independent) | .Clone(doShallowClone: true)
    Configuration.Default.CreateSandboxed(megabytes)
    config.MaxDegreeOfParallelism | .PreferContiguousImageBuffers
    MemoryAllocator.Default.ReleaseRetainedResources()

Formats     BMP, GIF, JPEG, JPEG XL, PBM, PNG, TGA, TIFF, WebP
Pixel types Rgba32 Rgb24 Bgra32 Bgr24 Argb32 Abgr32 Byte4 L8 L16 La16 La32 A8
            Rgb48 Rgba64 Rg32 RgbaVector HalfSingle HalfVector2 HalfVector4
            Bgr565 Bgra4444 Bgra5551 Rgba1010102 NormalizedByte2
            NormalizedByte4 NormalizedShort2 NormalizedShort4 Short2 Short4

================================================================================
