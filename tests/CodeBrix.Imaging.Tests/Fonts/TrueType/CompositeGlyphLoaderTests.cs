using System;
using System.IO;
using System.Linq;
using System.Numerics;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Tables.TrueType.Glyphs;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.TrueType;

public class CompositeGlyphLoaderTests
{
    // Glyph 1: a simple right triangle (0,0) (100,0) (100,100).
    private static SimpleGlyphLoader Triangle()
        => new(new short[] { 0, 100, 100 }, new short[] { 0, 0, 100 }, new[] { true, true, true }, new ushort[] { 2 },
            new Bounds(0, 0, 100, 100), Array.Empty<byte>());

    private static CompositeGlyphLoader Load(byte[] componentData)
    {
        using var stream = new MemoryStream(componentData);
        using var reader = new BigEndianBinaryReader(stream, false);
        return CompositeGlyphLoader.LoadCompositeGlyph(reader, new Bounds(0, 0, 100, 100));
    }

    [Fact]
    public void LoadCompositeGlyph_applies_a_uniform_scale_to_both_axes()
    {
        //Arrange: flags ARGS_ARE_XY_VALUES | WE_HAVE_A_SCALE, glyph 1, dx 10, dy 20 (bytes), scale 0.5
        var data = new VariationTestData().U16(0x000A, 1).U8(10, 20).F2Dot14(0.5).ToArray();
        var composite = Load(data);
        var table = new GlyphTable(new GlyphLoader[] { composite, Triangle() });

        //Act
        var points = composite.CreateGlyph(table).GetOutline().ControlPoints.ToArray();

        //Assert: scaled by 0.5 on x AND y, then moved by (10, 20) - no shear
        points.Should().Equal(new Vector2(10, 20), new Vector2(60, 20), new Vector2(60, 70));
    }

    [Fact]
    public void LoadCompositeGlyph_keeps_separate_x_and_y_scales()
    {
        //Arrange: flags ARGS_ARE_XY_VALUES | WE_HAVE_AN_X_AND_Y_SCALE, glyph 1, dx 0, dy 0, scales 0.5 and 2
        var data = new VariationTestData().U16(0x0042, 1).U8(0, 0).F2Dot14(0.5, 1.5).ToArray();
        var composite = Load(data);
        var table = new GlyphTable(new GlyphLoader[] { composite, Triangle() });

        //Act
        var points = composite.CreateGlyph(table).GetOutline().ControlPoints.ToArray();

        //Assert
        points.Should().Equal(new Vector2(0, 0), new Vector2(50, 0), new Vector2(50, 150));
    }
}
