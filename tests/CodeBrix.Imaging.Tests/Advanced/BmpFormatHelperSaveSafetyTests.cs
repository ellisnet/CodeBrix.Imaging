using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodeBrix.Imaging.Helpers;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Advanced;

//A disposed image or an already-canceled token must fail before the target file is created or truncated
public class BmpFormatHelperSaveSafetyTests
{
    private static readonly byte[] Sentinel = { 1, 2, 3, 4, 5, 6, 7, 8 };

    private static string CreateSentinelFile()
    {
        string path = Path.Combine(Path.GetTempPath(), $"BmpSaveSafety-{Guid.NewGuid():N}.bmp");
        File.WriteAllBytes(path, Sentinel);
        return path;
    }

    [Fact]
    public void ExportAs8bppGrayscaleBmpFormat_leaves_an_existing_file_untouched_for_a_disposed_image()
    {
        //Arrange
        string path = CreateSentinelFile();
        var image = new Image<Rgba32>(4, 4);
        image.Dispose();

        try
        {
            //Act
            Action act = () => image.ExportAs8bppGrayscaleBmpFormat(path);

            //Assert
            act.Should().Throw<ObjectDisposedException>();
            File.ReadAllBytes(path).Should().Equal(Sentinel);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ExportAs8bppGrayscaleBmpFormatAsync_leaves_an_existing_file_untouched_for_a_canceled_token()
    {
        //Arrange
        string path = CreateSentinelFile();
        using var image = new Image<Rgba32>(4, 4);
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();

        try
        {
            //Act
            Func<Task> act = () => image.ExportAs8bppGrayscaleBmpFormatAsync(path, cancellationToken: canceled.Token);

            //Assert
            await act.Should().ThrowAsync<OperationCanceledException>();
            File.ReadAllBytes(path).Should().Equal(Sentinel);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task ExportAs8bppGrayscaleBmpFormatAsync_does_not_create_a_new_file_for_a_disposed_image()
    {
        //Arrange
        string path = Path.Combine(Path.GetTempPath(), $"BmpSaveSafety-{Guid.NewGuid():N}.bmp");
        var image = new Image<Rgba32>(4, 4);
        image.Dispose();

        //Act
        Func<Task> act = () => image.ExportAs8bppGrayscaleBmpFormatAsync(path);

        //Assert
        await act.Should().ThrowAsync<ObjectDisposedException>();
        File.Exists(path).Should().BeFalse();
    }
}
