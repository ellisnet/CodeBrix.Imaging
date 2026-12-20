using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Imaging.Formats;
using CodeBrix.Imaging.Formats.Bmp;
using CodeBrix.Imaging.Formats.Gif;
using CodeBrix.Imaging.Formats.Jpeg;
using CodeBrix.Imaging.Formats.Jxl;
using CodeBrix.Imaging.Formats.Pbm;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Formats.Tga;
using CodeBrix.Imaging.Formats.Tiff;
using CodeBrix.Imaging.Formats.Webp;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Core;

//Covers the save entry points in ImageExtensions.cs, Image.cs and Formats/ImageEncoderUtilities.cs:
//a save that cannot succeed (disposed image, already canceled token) must not touch the destination.
public class SaveSafetyTests
{
    private static readonly byte[] Sentinel = "sentinel content that must survive"u8.ToArray();

    public static TheoryData<string> EncoderNames()
        => new() { "png", "pbm", "tga", "bmp", "gif", "webp", "jpg", "tiff", "jxl" };

    private static IImageEncoder CreateEncoder(string name) => name switch
    {
        "png" => new PngEncoder(),
        "pbm" => new PbmEncoder(),
        "tga" => new TgaEncoder(),
        "bmp" => new BmpEncoder(),
        "gif" => new GifEncoder(),
        "webp" => new WebpEncoder(),
        "jpg" => new JpegEncoder(),
        "tiff" => new TiffEncoder(),
        "jxl" => new JxlEncoder(),
        _ => throw new ArgumentOutOfRangeException(nameof(name))
    };

    private static Image<Rgba32> CreateImage()
    {
        var image = new Image<Rgba32>(8, 8);
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 8; x++)
            {
                image[x, y] = new Rgba32((byte)(x * 30), (byte)(y * 30), 128, 255);
            }
        }

        return image;
    }

    private static string TempPath(string extension)
        => Path.Combine(Path.GetTempPath(), $"CodeBrixImagingSaveSafety_{Guid.NewGuid():N}.{extension}");

    private static CancellationToken CanceledToken()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        return source.Token;
    }

    private static void DeleteIfPresent(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public async Task SaveAsync_path_with_a_canceled_token_leaves_an_existing_file_unchanged(string name)
    {
        //Arrange
        using var image = CreateImage();
        string path = TempPath(name);
        await File.WriteAllBytesAsync(path, Sentinel, TestContext.Current.CancellationToken);

        try
        {
            //Act
            Func<Task> detected = () => image.SaveAsync(path, CanceledToken());
            Func<Task> explicitEncoder = () => image.SaveAsync(path, CreateEncoder(name), CanceledToken());

            //Assert
            await detected.Should().ThrowAsync<OperationCanceledException>();
            await explicitEncoder.Should().ThrowAsync<OperationCanceledException>();
            (await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)).Should().Equal(Sentinel);
        }
        finally
        {
            DeleteIfPresent(path);
        }
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public async Task SaveAsync_path_with_a_canceled_token_does_not_create_a_new_file(string name)
    {
        //Arrange
        using var image = CreateImage();
        string path = TempPath(name);

        try
        {
            //Act
            Func<Task> act = () => image.SaveAsync(path, CreateEncoder(name), CanceledToken());

            //Assert
            await act.Should().ThrowAsync<OperationCanceledException>();
            File.Exists(path).Should().BeFalse();
        }
        finally
        {
            DeleteIfPresent(path);
        }
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public void Save_path_on_a_disposed_image_throws_and_leaves_an_existing_file_unchanged(string name)
    {
        //Arrange
        var image = CreateImage();
        image.Dispose();
        string path = TempPath(name);
        File.WriteAllBytes(path, Sentinel);

        try
        {
            //Act
            Action detected = () => image.Save(path);
            Action explicitEncoder = () => image.Save(path, CreateEncoder(name));

            //Assert
            detected.Should().Throw<ObjectDisposedException>();
            explicitEncoder.Should().Throw<ObjectDisposedException>();
            File.ReadAllBytes(path).Should().Equal(Sentinel);
        }
        finally
        {
            DeleteIfPresent(path);
        }
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public async Task SaveAsync_path_on_a_disposed_image_throws_and_does_not_create_a_new_file(string name)
    {
        //Arrange
        var image = CreateImage();
        image.Dispose();
        string path = TempPath(name);

        try
        {
            //Act
            Func<Task> act = () => image.SaveAsync(path, CreateEncoder(name), TestContext.Current.CancellationToken);

            //Assert
            await act.Should().ThrowAsync<ObjectDisposedException>();
            File.Exists(path).Should().BeFalse();
        }
        finally
        {
            DeleteIfPresent(path);
        }
    }

    [Fact]
    public async Task SaveAsPngAsync_path_with_a_canceled_token_leaves_an_existing_file_unchanged()
    {
        //Arrange
        using var image = CreateImage();
        string path = TempPath("png");
        await File.WriteAllBytesAsync(path, Sentinel, TestContext.Current.CancellationToken);

        try
        {
            //Act
            Func<Task> act = () => image.SaveAsPngAsync(path, CanceledToken());

            //Assert
            await act.Should().ThrowAsync<OperationCanceledException>();
            (await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken)).Should().Equal(Sentinel);
        }
        finally
        {
            DeleteIfPresent(path);
        }
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public async Task SaveAsync_stream_with_a_canceled_token_writes_nothing_to_a_seekable_stream(string name)
    {
        //Arrange
        using var image = CreateImage();
        using var stream = new MemoryStream();
        stream.Write(Sentinel);

        //Act
        Func<Task> act = () => image.SaveAsync(stream, CreateEncoder(name), CanceledToken());

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        stream.ToArray().Should().Equal(Sentinel);
        stream.Position.Should().Be(Sentinel.Length);
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public async Task SaveAsync_stream_with_a_canceled_token_writes_nothing_to_a_forward_only_stream(string name)
    {
        //Arrange
        using var image = CreateImage();
        using var stream = new ForwardOnlyWriteStream();

        //Act
        Func<Task> act = () => image.SaveAsync(stream, CreateEncoder(name), CanceledToken());

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        stream.BytesWritten.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public async Task EncodeAsync_with_a_canceled_token_writes_nothing(string name)
    {
        //Arrange
        using var image = CreateImage();
        using var seekable = new MemoryStream();
        using var forwardOnly = new ForwardOnlyWriteStream();
        IImageEncoder encoder = CreateEncoder(name);

        //Act
        Func<Task> toSeekable = () => encoder.EncodeAsync(image, seekable, CanceledToken());
        Func<Task> toForwardOnly = () => encoder.EncodeAsync(image, forwardOnly, CanceledToken());

        //Assert
        await toSeekable.Should().ThrowAsync<OperationCanceledException>();
        await toForwardOnly.Should().ThrowAsync<OperationCanceledException>();
        seekable.Length.Should().Be(0);
        forwardOnly.BytesWritten.Should().Be(0);
    }

    [Theory]
    [MemberData(nameof(EncoderNames))]
    public void Encode_on_a_disposed_image_throws_and_writes_nothing(string name)
    {
        //Arrange
        var image = CreateImage();
        image.Dispose();
        using var stream = new MemoryStream();
        IImageEncoder encoder = CreateEncoder(name);

        //Act
        Action act = () => encoder.Encode(image, stream);

        //Assert
        act.Should().Throw<ObjectDisposedException>();
        stream.Length.Should().Be(0);
    }

    [Fact]
    public async Task SaveAsync_with_a_canceled_token_keeps_the_expected_format()
    {
        //Arrange
        using var image = CreateImage();
        IImageFormat before = image.Metadata.ExpectedFormat;
        using var stream = new MemoryStream();

        //Act
        Func<Task> act = () => image.SaveAsync(stream, new PngEncoder(), CanceledToken());

        //Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        image.Metadata.ExpectedFormat.Should().BeSameAs(before);
    }

    [Fact]
    public async Task SaveAsync_path_still_writes_a_decodable_file_when_not_canceled()
    {
        //Arrange
        using var image = CreateImage();
        string path = TempPath("png");
        await File.WriteAllBytesAsync(path, Sentinel, TestContext.Current.CancellationToken);

        try
        {
            //Act
            await image.SaveAsync(path, TestContext.Current.CancellationToken);

            //Assert
            using var loaded = await Image.LoadAsync<Rgba32>(path, TestContext.Current.CancellationToken);
            loaded[3, 5].Should().Be(image[3, 5]);
            image.Metadata.ExpectedFormat.Should().BeSameAs(PngFormat.Instance);
        }
        finally
        {
            DeleteIfPresent(path);
        }
    }

    //A write-only, non-seekable stream that records how many bytes reached it.
    private sealed class ForwardOnlyWriteStream : Stream
    {
        public long BytesWritten { get; private set; }

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => this.BytesWritten += count;

        public override void Write(ReadOnlySpan<byte> buffer) => this.BytesWritten += buffer.Length;
    }
}
