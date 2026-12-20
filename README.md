# CodeBrix.Imaging

A fully managed, cross-platform 2D image processing, font handling and text rendering library for .NET.

CodeBrix.Imaging has no dependencies other than .NET, and is provided as a .NET 10 library and associated `CodeBrix.Imaging.ApacheLicenseForever` NuGet package.

CodeBrix.Imaging supports applications and assemblies that target Microsoft .NET version 10.0 and later.
Microsoft .NET version 10.0 is a Long-Term Supported (LTS) version of .NET, and was released on Nov 11, 2025; and will be actively supported by Microsoft until Nov 14, 2028.
Please update your C#/.NET code and projects to the latest LTS version of Microsoft .NET.

## Installation

```
dotnet add package CodeBrix.Imaging.ApacheLicenseForever
```

Note that the NuGet package ID and the namespace are different - there is no package named plain `CodeBrix.Imaging`:

* NuGet package ID: `CodeBrix.Imaging.ApacheLicenseForever`
* Root namespace: `CodeBrix.Imaging` - i.e. `using CodeBrix.Imaging;`

The package has no NuGet dependencies, no native libraries and no platform-specific packages; it depends only on the .NET base class library. XML documentation (IntelliSense) ships alongside the assembly.

## CodeBrix.Imaging supports:

* Image formats: BMP, GIF, JPEG, JPEG XL (JXL), PBM, PNG, TGA, TIFF, WebP
* JPEG XL: lossy and lossless encoding and decoding, animation (with a streaming playback reader), HDR and wide-gamut color, and lossless JPEG to JPEG XL transcoding that restores the original JPEG byte for byte
* Image processing: resizing, cropping, rotating, flipping, and more
* Filters: brightness, contrast, saturation, hue, grayscale, sepia, and more
* Effects: Gaussian blur, Bokeh blur, edge detection, and more
* Text rendering directly onto images, with `DrawText` and `MeasureText`, or shaped into positioned glyphs with `TextShaper`
* Font handling: TrueType and OpenType/CFF and CFF2 fonts, variable fonts at any instance, colour (COLR/CPAL) fonts, and system fonts
* Image compositing (drawing one image onto another)
* Color spaces and pixel formats
* View transforms for scene-linear float renders: a built-in AgX view transform (sRGB and Display P3), LUT chains and looks with `.cube` reading, writing and baking, and a provider interface for external color management. CodeBrix.Imaging includes no third-party LUTs.
* Image metadata (EXIF, IPTC, XMP, ICC color profiles)
* Quantization and dithering
* Animated GIF and JPEG XL frames
* 8bpp grayscale BMP export (with optional System.Drawing-compatible mode)
* Many more...

CodeBrix.Imaging is a raster imaging and text rasterization library; it does not provide vector shape drawing (there are no `DrawLine`/`DrawPolygon`/`FillPath`/`Brush`/`Pen` APIs), SVG or PDF rendering, or GPU-accelerated processing. Compositing and text are the ways to draw onto an image.

## Sample Code

### Load and Resize an Image

```csharp
using CodeBrix.Imaging;
using CodeBrix.Imaging.Processing;

using var image = Image.Load("photo.jpg");

image.Mutate(x => x.Resize(800, 600));

image.Save("photo-resized.jpg");
```

### Convert Image Format

```csharp
using CodeBrix.Imaging;

using var image = Image.Load("photo.bmp");

image.Save("photo.png");
```

### Apply Filters and Effects

```csharp
using CodeBrix.Imaging;
using CodeBrix.Imaging.Processing;

using var image = Image.Load("photo.jpg");

image.Mutate(x => x
    .Grayscale()
    .GaussianBlur(3)
    .Resize(1024, 768));

image.Save("photo-processed.jpg");
```

### Crop an Image

```csharp
using CodeBrix.Imaging;
using CodeBrix.Imaging.Processing;

using var image = Image.Load("photo.jpg");

image.Mutate(x => x.Crop(new Rectangle(100, 100, 500, 400)));

image.Save("photo-cropped.jpg");
```

### Save as JPEG XL

```csharp
using CodeBrix.Imaging;
using CodeBrix.Imaging.Formats.Jxl;

using var image = Image.Load("photo.png");

image.Save("photo.jxl");                                              // lossy, visually near-lossless
image.SaveAsJxl("photo-lossless.jxl", new JxlEncoder { Lossless = true });
image.SaveAsJxl("photo-small.jxl", new JxlEncoder { Quality = 75 });
```

### Recompress a JPEG as JPEG XL Without Loss

```csharp
using CodeBrix.Imaging.Formats.Jxl;

using (var jpeg = File.OpenRead("photo.jpg"))
using (var jxl = File.Create("photo.jxl"))
{
    JxlJpegTranscoder.JpegToJxl(jpeg, jxl);   // usually smaller, no pixel re-encoding
}

using (var jxl = File.OpenRead("photo.jxl"))
using (var jpeg = File.Create("restored.jpg"))
{
    JxlJpegTranscoder.JxlToJpeg(jxl, jpeg);   // byte-for-byte identical to photo.jpg
}
```

### Draw Text on an Image

```csharp
using CodeBrix.Imaging;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Rendering;

using var image = Image.Load("photo.jpg");

var font = SystemFonts.CreateFont("Arial", 36f);

image.DrawText("Hello, world!", font, Color.White, 10f, 10f);

image.Save("photo-with-text.jpg");
```

Note that `DrawText` is an extension method on the image itself - not on the `Mutate()` processing context - and that the `CodeBrix.Imaging.Drawing` namespace is not part of this package.

### Export as 8bpp Grayscale BMP

```csharp
using CodeBrix.Imaging;
using CodeBrix.Imaging.Helpers;

using var image = Image.Load("photo.jpg");
await using var fs = new FileStream("grayscale-8bpp.bmp", FileMode.Create);
await image.ExportAs8bppGrayscaleBmpFormatAsync(fs);
```

## Documentation

The NuGet package includes `AGENT-README.txt`, a complete API reference and usage guide written for AI coding agents - point your agent at that file when it is writing code against this library.

Additional sample code and usage examples are available in the `CodeBrix.Imaging.Tests` project:
https://github.com/ellisnet/CodeBrix.Imaging/tree/main/tests/CodeBrix.Imaging.Tests

## License

CodeBrix.Imaging is licensed under the Apache License, Version 2.0 - see the
[LICENSE](https://github.com/ellisnet/CodeBrix.Imaging/blob/main/LICENSE) file.

For licensing and provenance information about the open source code included in
this package, see [THIRD-PARTY-NOTICES.txt](https://github.com/ellisnet/CodeBrix.Imaging/blob/main/THIRD-PARTY-NOTICES.txt).
