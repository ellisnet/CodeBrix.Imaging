using System.Collections.Generic;
using System.IO;
using System.Linq;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Unicode;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts;

/// <summary>
/// Layout of empty glyphs (spaces): by default no ink and no dependence on what the font was asked for before;
/// with <see cref="FontCollection.UseLegacyEmptyGlyphLayout"/> the order-dependent layout of earlier versions.
/// The test Roboto has head box -1510,-555..2353,2163, hhea ascender 1900 and a .notdef box 100,0..808,1456.
/// </summary>
public class EmptyGlyphLayoutTests
{
    private const string Line = "Hello world, quick brown fox";

    private static Font Roboto(bool legacy, float size = 48)
    {
        using var stream = FontTestHelper.GetFontStream("Roboto-Regular.ttf");
        return new FontCollection { UseLegacyEmptyGlyphLayout = legacy }.Add(stream).CreateFont(size);
    }

    private static GlyphMetrics Glyph(Font font, int codePoint)
        => font.FontMetrics.GetGlyphMetrics(new CodePoint(codePoint), ColorFontSupport.None).First();

    private static List<FontMetrics> All(IReadOnlyFontMetricsCollection collection)
    {
        var all = new List<FontMetrics>();
        using var enumerator = collection.GetEnumerator();
        while (enumerator.MoveNext()) all.Add(enumerator.Current);
        return all;
    }

    private static string Snapshot(Font font, string text)
    {
        var options = new TextOptions(font) { WrappingLength = 600 };
        var glyphs = TextShaper.ShapeText(text, options).Select(g => $"{g.GlyphId}@{g.X:F3},{g.Y:F3}");
        TextMeasurer.TryMeasureCharacterBounds(text, options, out var characters);
        return string.Join(";", glyphs) + "|" + TextMeasurer.Measure(text, options) + "|"
               + TextMeasurer.MeasureBounds(text, options) + "|"
               + string.Join(";", characters.Select(c => c.Bounds.ToString()));
    }

    [Fact]
    public void empty_glyphs_have_no_ink_and_keep_their_horizontal_metrics()
    {
        //Arrange
        var font = Roboto(false);

        //Act
        var nbsp = Glyph(font, 0xA0);
        var space = Glyph(font, ' ');

        //Assert
        foreach (var glyph in new[] { nbsp, space })
        {
            glyph.Width.Should().Be(0f);
            glyph.Height.Should().Be(0f);
            glyph.AdvanceWidth.Should().Be((ushort)508);
            glyph.LeftSideBearing.Should().Be((short)0);
            glyph.TopSideBearing.Should().Be(font.FontMetrics.Ascender);
        }
    }

    [Fact]
    public void layout_does_not_depend_on_which_glyphs_the_font_resolved_before()
    {
        //Arrange
        var fresh = Roboto(false);
        var afterNoBreakSpace = Roboto(false);
        TextMeasurer.Measure("a b", new TextOptions(afterNoBreakSpace));
        var afterThinSpaceAndTab = Roboto(false);
        TextMeasurer.Measure("a b\tc", new TextOptions(afterThinSpaceAndTab));

        //Act
        var expected = Snapshot(fresh, Line);

        //Assert
        Snapshot(afterNoBreakSpace, Line).Should().Be(expected);
        Snapshot(afterThinSpaceAndTab, Line).Should().Be(expected);
        Snapshot(fresh, "12 kg and 3 eggs").Should().Be(Snapshot(Roboto(false), "12 kg and 3 eggs"));
    }

    [Fact]
    public void a_space_does_not_widen_the_ink_bounds()
    {
        //Arrange: 'a' and 'c' are x-height letters; the space between them has no ink.
        var font = Roboto(false);
        var options = new TextOptions(font);

        //Act
        var withSpace = TextMeasurer.MeasureBounds("a c", options);
        var letters = TextMeasurer.MeasureBounds("ac", options);

        //Assert
        withSpace.Top.Should().BeApproximately(letters.Top, 1e-3f);
        withSpace.Bottom.Should().BeApproximately(letters.Bottom, 1e-3f);
    }

    [Fact]
    public void the_baseline_of_the_default_layout_is_where_a_fresh_font_put_it_before()
    {
        //Arrange: in earlier versions a fresh font gave the space (its first empty glyph) .notdef's box, which
        // never raised the line; that layout is the one the default now always produces.
        var legacyFresh = Roboto(true);
        var current = Roboto(false);

        //Act
        var legacyBaseline = TextShaper.ShapeText(Line, new TextOptions(legacyFresh))[0].BaselineY;
        var baseline = TextShaper.ShapeText(Line, new TextOptions(current))[0].BaselineY;

        //Assert
        baseline.Should().Be(legacyBaseline);
    }

    [Fact]
    public void UseLegacyEmptyGlyphLayout_reproduces_the_order_dependent_layout_of_earlier_versions()
    {
        //Arrange
        var fresh = Roboto(true);
        var afterNoBreakSpace = Roboto(true);
        TextMeasurer.Measure("a b", new TextOptions(afterNoBreakSpace));

        //Act
        var space = Glyph(fresh, ' ');
        var nbsp = Glyph(fresh, 0xA0);
        var freshBaseline = TextShaper.ShapeText(Line, new TextOptions(fresh))[0].BaselineY;
        var laterBaseline = TextShaper.ShapeText(Line, new TextOptions(afterNoBreakSpace))[0].BaselineY;

        //Assert: first empty glyph -> .notdef box; later ones -> the head box, whose top (2163) is above the
        // ascender (1900), so the line drops by 263 units (6.16 px at 48 pt).
        space.Width.Should().Be(708f);
        space.Height.Should().Be(1456f);
        nbsp.Width.Should().Be(3863f);
        nbsp.Height.Should().Be(2718f);
        nbsp.TopSideBearing.Should().Be((short)-263);
        (laterBaseline - freshBaseline).Should().BeApproximately(263f * 48f / 2048f, 1e-3f);
    }

    [Fact]
    public void the_legacy_layout_is_identical_to_the_default_for_cff_fonts()
    {
        //Arrange (CFF fonts never had the quirk)
        var bytes = VariationTestData.ReadFontBytes(VariationTestData.SourceCodeCff2);
        var current = new FontCollection().Add(new MemoryStream(bytes)).CreateFont(30);
        var legacy = new FontCollection { UseLegacyEmptyGlyphLayout = true }.Add(new MemoryStream(bytes)).CreateFont(30);

        //Act + Assert
        Snapshot(legacy, "a b " + Line).Should().Be(Snapshot(current, "a b " + Line));
    }

    [Fact]
    public void variation_instances_use_the_default_rule_even_in_a_legacy_collection()
    {
        //Arrange
        var bytes = VariationTestData.ReadFontBytes(VariationTestData.RobotoVariable);
        var family = new FontCollection { UseLegacyEmptyGlyphLayout = true }.Add(new MemoryStream(bytes));
        var bold = new Font(family, 30, FontStyle.Regular, new[] { FontVariation.Weight(700) });

        //Act
        var space = Glyph(bold, ' ');
        var nbsp = Glyph(bold, 0xA0);

        //Assert
        space.Width.Should().Be(0f);
        nbsp.Height.Should().Be(0f);
    }

    [Fact]
    public void AddSystemFonts_gives_a_legacy_collection_its_own_copies_of_the_system_fonts()
    {
        //Arrange
        var legacy = new FontCollection { UseLegacyEmptyGlyphLayout = true }.AddSystemFonts();
        var plain = new FontCollection().AddSystemFonts();

        //Act
        var legacyMetrics = All(legacy);
        var plainMetrics = All(plain);

        //Assert (a host without system fonts has nothing to compare)
        legacyMetrics.Should().HaveCount(plainMetrics.Count);
        legacyMetrics.OfType<FileFontMetrics>().All(m => m.LegacyEmptyGlyphLayout).Should().BeTrue();
        plainMetrics.OfType<FileFontMetrics>().Any(m => m.LegacyEmptyGlyphLayout).Should().BeFalse();
    }
}
