using System;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Tables.TrueType.Glyphs;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.TrueType;

public class EmptyGlyphLoaderTests
{
    private static readonly Bounds FontBox = new(-100, -200, 900, 1000);

    // Glyph 0: a .notdef box outline 0..500 x 0..700; glyphs 1 and 2: empty.
    private static GlyphTable Table(bool legacy)
    {
        var notdef = new SimpleGlyphLoader(new short[] { 0, 500, 500, 0 }, new short[] { 0, 0, 700, 700 },
            new[] { true, true, true, true }, new ushort[] { 3 }, new Bounds(0, 0, 500, 700), Array.Empty<byte>());
        var empty = new EmptyGlyphLoader(FontBox);
        return new GlyphTable(new GlyphLoader[] { notdef, empty, empty }) { LegacyEmptyGlyphs = legacy };
    }

    [Fact]
    public void CreateGlyph_gives_every_empty_glyph_a_zero_box_whatever_was_requested_first()
    {
        //Arrange
        var table = Table(false);

        //Act
        var first = table.GetGlyph(2);
        var second = table.GetGlyph(1);
        var again = table.GetGlyph(2);

        //Assert
        foreach (var glyph in new[] { first, second, again })
        {
            glyph.HasValue().Should().BeFalse();
            glyph.GetBounds().Should().Be(default(Bounds));
        }
    }

    [Fact]
    public void CreateGlyph_keeps_the_zero_box_through_scaling_and_cloning()
    {
        //Arrange
        var glyph = Table(false).GetGlyph(1);

        //Act
        var scaled = GlyphVector.Scale(GlyphVector.DeepClone(glyph), 0.25F);

        //Assert
        scaled.GetBounds().Should().Be(default(Bounds));
    }

    [Fact]
    public void CreateGlyph_in_legacy_mode_reproduces_the_order_dependent_boxes_of_earlier_versions()
    {
        //Arrange
        var table = Table(true);

        //Act
        var first = table.GetGlyph(2);
        var second = table.GetGlyph(1);

        //Assert: the first empty glyph resolved gets glyph 0's outline, every later one the font box
        first.HasValue().Should().BeTrue();
        first.GetBounds().Should().Be(new Bounds(0, 0, 500, 700));
        second.HasValue().Should().BeFalse();
        second.GetBounds().Should().Be(FontBox);
    }

    [Fact]
    public void a_glyph_record_with_no_contours_is_an_empty_glyph_too()
    {
        //Arrange: a glyf entry with zero contours and a zero header box
        var zeroContours = new SimpleGlyphLoader(default);
        var table = new GlyphTable(new GlyphLoader[] { zeroContours });

        //Act
        var glyph = table.GetGlyph(0);

        //Assert (upstream computed an inverted, infinite box from no points)
        glyph.GetBounds().Should().Be(default(Bounds));
    }
}
