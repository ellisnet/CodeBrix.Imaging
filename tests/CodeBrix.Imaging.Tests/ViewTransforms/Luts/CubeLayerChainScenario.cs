using System;
using System.Collections.Generic;
using System.IO;
using CodeBrix.Imaging.ViewTransforms.Luts;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms.Luts;

/// <summary>
/// Scenario: read several ".cube" files from disk, give each a percentage, compose them into one table with
/// <see cref="LutComposer" /> and write that table back out - the whole application shape of a small grading
/// utility, exercising the file reader, the layer type, the composer and the writer together.
/// </summary>
public class CubeLayerChainScenario
{
    [Fact]
    public void a_chain_is_read_composed_and_written()
    {
        //Arrange - three files on disk, exactly as a file picker would hand them over
        var folder = CreateFolder();

        try
        {
            var warm = WriteCube(folder, "warm.cube", Scale(17, 1.2f, 1f, 0.8f));
            var cool = WriteCube(folder, "cool.cube", Scale(17, 0.8f, 1f, 1.2f));
            var baked = Path.Combine(folder, "chain.cube");

            //Act - the whole application: read each file, give it a percentage, compose, write
            List<LutLayer> chain =
            [
                LutLayer.FromCubeFile(warm, 40d),
                LutLayer.FromCubeFile(cool, 65d),
            ];

            Lut3D resultant = LutComposer.Compose(chain);
            CubeLutFile.Write(resultant, baked, "warm@40 + cool@65");

            //Assert - a real ".cube" file that reads back as the table that was composed
            File.Exists(baked).Should().BeTrue();

            CubeLut readBack = CubeLutFile.ReadFile(baked);
            readBack.Title.Should().Be("warm@40 + cool@65");
            readBack.IsThreeDimensional.Should().BeTrue();
            readBack.Lut3D.Size.Should().Be(resultant.Size);
            readBack.Lut3D.Values.ToArray().Should().Equal(resultant.Values.ToArray());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void the_order_of_the_chain_reaches_the_baked_file()
    {
        //Arrange
        var folder = CreateFolder();

        try
        {
            var halve = WriteCube(folder, "halve.cube", Scale(17, 0.5f, 0.5f, 0.5f));
            var redden = WriteCube(folder, "redden.cube", Scale(17, 2f, 1f, 1f));

            //Act - the same two tables, both ways round
            Lut3D halveThenRedden = LutComposer.Compose(
            [
                LutLayer.FromCubeFile(halve),
                LutLayer.FromCubeFile(redden),
            ]);

            Lut3D reddenThenHalve = LutComposer.Compose(
            [
                LutLayer.FromCubeFile(redden),
                LutLayer.FromCubeFile(halve),
            ]);

            //Assert - order matters, and it is the chain's order that decides
            halveThenRedden.Values.ToArray().Should().NotEqual(reddenThenHalve.Values.ToArray());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void a_table_at_nothing_per_cent_leaves_the_chain_where_it_was()
    {
        //Arrange
        var folder = CreateFolder();

        try
        {
            var warm = WriteCube(folder, "warm.cube", Scale(17, 1.2f, 1f, 0.8f));

            //Act
            Lut3D withIt = LutComposer.Compose([LutLayer.FromCubeFile(warm, 100d)]);
            Lut3D withoutIt = LutComposer.Compose([LutLayer.FromCubeFile(warm, 0d)]);

            //Assert
            withoutIt.Values.ToArray().Should().Equal(Lut3D.CreateIdentity(withoutIt.Size).Values.ToArray());
            withIt.Values.ToArray().Should().NotEqual(withoutIt.Values.ToArray());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string CreateFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "cbx-lut-bake-" + Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string WriteCube(string folder, string name, Lut3D table)
    {
        var path = Path.Combine(folder, name);
        CubeLutFile.Write(table, path, Path.GetFileNameWithoutExtension(name));
        return path;
    }

    private static Lut3D Scale(int size, float red, float green, float blue)
    {
        Lut3D identity = Lut3D.CreateIdentity(size);
        var values = identity.Values.ToArray();

        for (var index = 0; index < values.Length; index += 3)
        {
            values[index] = Math.Clamp(values[index] * red, 0f, 1f);
            values[index + 1] = Math.Clamp(values[index + 1] * green, 0f, 1f);
            values[index + 2] = Math.Clamp(values[index + 2] * blue, 0f, 1f);
        }

        return new Lut3D(size, values);
    }
}
