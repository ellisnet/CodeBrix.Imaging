using System.IO;
using CodeBrix.Imaging.Formats.Jxl.Color;
using CodeBrix.Imaging.Formats.Jxl.Headers;
using CodeBrix.Imaging.Formats.Png;
using CodeBrix.Imaging.Metadata.Profiles.Icc;
using CodeBrix.Imaging.PixelFormats;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Formats.Png;

//Covers PngChunkFilter.ExcludeIccProfileChunk: it leaves out only the iCCP chunk
public class PngChunkFilterIccProfileTests
{
    private static Image<Rgba32> ImageWithProfileAndText(byte[] profile)
    {
        var image = new Image<Rgba32>(3, 2, new Rgba32(10, 20, 30, 255));
        image.Metadata.IccProfile = new IccProfile(profile);
        image.Metadata.GetPngMetadata().TextData.Add(new PngTextData("Title", "kept", string.Empty, string.Empty));
        return image;
    }

    private static Image<Rgba32> SaveAndLoad(Image<Rgba32> image, PngChunkFilter filter)
    {
        using var stream = new MemoryStream();
        image.Save(stream, new PngEncoder { ChunkFilter = filter });
        stream.Position = 0;
        return Image.Load<Rgba32>(stream);
    }

    [Fact]
    public void ExcludeIccProfileChunk_has_the_bit_ExcludeAll_already_covers()
    {
        ((int)PngChunkFilter.ExcludeIccProfileChunk).Should().Be(1 << 4);
        (PngChunkFilter.ExcludeAll & PngChunkFilter.ExcludeIccProfileChunk).Should().Be(PngChunkFilter.ExcludeIccProfileChunk);
    }

    [Fact]
    public void ExcludeIccProfileChunk_leaves_out_only_the_profile()
    {
        //Arrange
        byte[] profile = JxlIccSynthesis.Create(new JxlColorEncoding { ColorSpace = 0, WhitePoint = 1, Primaries = 11, TransferFunction = 13 });
        using var image = ImageWithProfileAndText(profile);

        //Act
        using var filtered = SaveAndLoad(image, PngChunkFilter.ExcludeIccProfileChunk);
        using var unfiltered = SaveAndLoad(image, PngChunkFilter.None);

        //Assert
        filtered.Metadata.IccProfile.Should().BeNull();
        filtered.Metadata.GetPngMetadata().TextData.Should().HaveCount(1);
        unfiltered.Metadata.IccProfile.ToByteArray().Should().Equal(profile);
    }
}
