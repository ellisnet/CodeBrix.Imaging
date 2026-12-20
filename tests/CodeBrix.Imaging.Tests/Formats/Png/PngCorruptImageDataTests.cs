using System;
using System.IO;
using System.Threading.Tasks;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//A PNG whose chunk checksums are valid but whose compressed image data (IDAT) is corrupt must fail with the documented
//InvalidImageContentException on every load route, never with System.IO.InvalidDataException
public class PngCorruptImageDataTests
{
    private static byte[] CorruptImageData(byte colorType)
    {
        //A zlib header followed by bytes that are not a valid deflate stream
        var data = new byte[66];
        data[0] = 0x78;
        data[1] = 0x9C;
        Array.Fill(data, (byte)0xFF, 2, data.Length - 2);
        return PngTestFile.Build(
            PngTestFile.Ihdr(16, 16, 8, colorType),
            PngTestFile.Chunk("IDAT", data),
            PngTestFile.Iend());
    }

    [Theory]
    [InlineData((byte)2)]
    [InlineData((byte)6)]
    public void Load_with_a_PngDecoder_throws_InvalidImageContentException(byte colorType)
    {
        //Arrange
        byte[] png = CorruptImageData(colorType);

        //Act
        Action typed = () => Image.Load<Rgba32>(png, new PngDecoder());
        Action untyped = () => Image.Load(png);

        //Assert
        typed.Should().Throw<InvalidImageContentException>().Which.InnerException.Should().BeOfType<InvalidDataException>();
        untyped.Should().Throw<InvalidImageContentException>();
    }

    [Fact]
    public async Task LoadAsync_throws_InvalidImageContentException()
    {
        //Arrange
        using var stream = new MemoryStream(CorruptImageData(2));

        //Act
        Func<Task> act = () => Image.LoadAsync<Rgba32>(stream, TestContext.Current.CancellationToken);

        //Assert
        await act.Should().ThrowAsync<InvalidImageContentException>();
    }
}
