using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Tables.TrueType;
using CodeBrix.Imaging.Fonts.Unicode;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts;

public class TextShaperTests
{
    private static readonly Lazy<FontFamily> Roboto = new(() => FontTestHelper.LoadFont("Roboto-Regular.ttf"));

    [Fact]
    public void ShapeText_returns_glyph_ids_positions_and_advances_in_pixels()
    {
        //Arrange
        var font = Roboto.Value.CreateFont(20);
        var options = new TextOptions(font) { KerningMode = KerningMode.None };
        font.FontMetrics.TryGetGlyphId(new CodePoint('H'), out var hId);
        font.TryGetGlyphMetrics(hId, out var hMetrics);
        var scale = 20f / font.FontMetrics.UnitsPerEm;

        //Act
        var glyphs = TextShaper.ShapeText("HH", options);

        //Assert
        glyphs.Should().HaveCount(2);
        glyphs[0].GlyphId.Should().Be(hId);
        glyphs[0].Font.Should().BeSameAs(font);
        glyphs[0].X.Should().Be(0f);
        glyphs[0].AdvanceX.Should().BeApproximately(hMetrics.AdvanceWidth * scale, 1e-4f);
        glyphs[1].X.Should().BeApproximately(glyphs[0].AdvanceX, 1e-4f);
        glyphs[0].Y.Should().BeApproximately(font.FontMetrics.Ascender * scale, 1e-4f);
        glyphs[0].BaselineY.Should().Be(glyphs[0].Y);
        glyphs[0].IsNotDef.Should().BeFalse();
    }

    [Fact]
    public void ShapeText_scales_with_dpi_and_offsets_by_the_origin()
    {
        //Arrange
        var font = Roboto.Value.CreateFont(20);

        //Act
        var at72 = TextShaper.ShapeText("AVo", new TextOptions(font));
        var at144 = TextShaper.ShapeText("AVo", new TextOptions(font) { Dpi = 144, Origin = new Vector2(10, 30) });

        //Assert
        for (var i = 0; i < at72.Count; i++)
        {
            at144[i].X.Should().BeApproximately(at72[i].X * 2 + 10, 1e-3f);
            at144[i].Y.Should().BeApproximately(at72[i].Y * 2 + 30, 1e-3f);
            at144[i].AdvanceX.Should().BeApproximately(at72[i].AdvanceX * 2, 1e-3f);
        }
    }

    [Fact]
    public void ShapeText_reports_utf16_indexes_notdef_glyphs_and_lines()
    {
        //Arrange
        var font = Roboto.Value.CreateFont(12);

        //Act
        var glyphs = TextShaper.ShapeText("a\U0001F600b\nc", new TextOptions(font));

        //Assert
        glyphs.Select(g => g.StringIndex).Should().Equal(0, 1, 3, 5);
        glyphs.Select(g => g.IsNotDef).Should().Equal(false, true, false, false);
        glyphs[1].GlyphType.Should().Be(GlyphType.Fallback);
        glyphs.Select(g => g.LineIndex).Should().Equal(0, 0, 0, 1);
        glyphs[3].X.Should().Be(0f);
        glyphs[3].Y.Should().BeGreaterThan(glyphs[0].Y);
    }

    [Fact]
    public void ShapeText_names_the_fallback_font_that_supplied_a_glyph()
    {
        //Arrange
        var primary = Roboto.Value.CreateFont(12);
        var fallbackFamily = VariationTestData.LoadFamily(VariationTestData.SourceCodeCff2);
        var options = new TextOptions(primary) { FallbackFontFamilies = new[] { fallbackFamily } };

        //Act: U+2192 (rightwards arrow) is in Source Code Pro but not in the test Roboto.
        primary.FontMetrics.TryGetGlyphId(new CodePoint(0x2192), out var inPrimary).Should().BeFalse();
        var glyphs = TextShaper.ShapeText("a→", options);

        //Assert
        glyphs[0].Font.Should().BeSameAs(primary);
        glyphs[1].Font.Family.Should().Be(fallbackFamily);
        glyphs[1].IsNotDef.Should().BeFalse();
        glyphs[1].Font.FontMetrics.TryGetGlyphId(new CodePoint(0x2192), out var arrowId).Should().BeTrue();
        glyphs[1].GlyphId.Should().Be(arrowId);
        inPrimary.Should().Be((ushort)0);
    }

    [Fact]
    public void RenderGlyphOutline_at_the_shaped_positions_draws_exactly_what_the_text_renderer_draws()
    {
        //Arrange: kerning and a mark, so positions carry GPOS adjustments.
        var font = Roboto.Value.CreateFont(30);
        var options = new TextOptions(font) { Origin = new Vector2(7, 11) };
        const string text = "AVTo x́";
        var expected = new OutlineRecorder();
        TextRenderer.RenderTextTo(expected, text, options);

        //Act
        var actual = new OutlineRecorder();
        foreach (var glyph in TextShaper.ShapeText(text, options))
            glyph.Font.RenderGlyphOutline(glyph.GlyphId, actual, new Vector2(glyph.X, glyph.Y), options.Dpi);

        //Assert (the space has no outline in either list)
        var expectedGlyphs = expected.Glyphs.Where(g => g.Count > 0).ToList();
        var actualGlyphs = actual.Glyphs.Where(g => g.Count > 0).ToList();
        actualGlyphs.Should().HaveCount(expectedGlyphs.Count);
        for (var i = 0; i < expectedGlyphs.Count; i++)
        {
            actualGlyphs[i].Should().HaveCount(expectedGlyphs[i].Count);
            for (var p = 0; p < expectedGlyphs[i].Count; p++)
            {
                actualGlyphs[i][p].X.Should().BeApproximately(expectedGlyphs[i][p].X, 1e-3f);
                actualGlyphs[i][p].Y.Should().BeApproximately(expectedGlyphs[i][p].Y, 1e-3f);
            }
        }
    }

    [Fact]
    public void RenderGlyphOutline_draws_font_units_when_the_size_is_the_units_per_em()
    {
        //Arrange
        var font = Roboto.Value.CreateFont(12);
        var unitsFont = new Font(font, (float)font.FontMetrics.UnitsPerEm);
        font.FontMetrics.TryGetGlyphId(new CodePoint('H'), out var hId);
        unitsFont.TryGetGlyphMetrics(hId, out var metrics);
        var outline = ((TrueTypeGlyphMetrics)metrics).GetOutline().ControlPoints.ToArray();
        var recorder = new OutlineRecorder();

        //Act
        var drawn = unitsFont.RenderGlyphOutline(hId, recorder, Vector2.Zero, 72f);

        //Assert: H is all straight lines, so the drawn points are the outline points with y negated.
        drawn.Should().BeTrue();
        recorder.Commands.Should().NotContain("quad");
        recorder.Glyphs.Should().HaveCount(1);
        recorder.Glyphs[0].Select(p => new Vector2(p.X, -p.Y)).Distinct().OrderBy(p => p.X).ThenBy(p => p.Y)
            .Should().Equal(outline.Distinct().OrderBy(p => p.X).ThenBy(p => p.Y));
    }

    [Fact]
    public void RenderGlyphOutline_returns_false_for_a_glyph_id_out_of_range()
    {
        //Arrange
        var font = Roboto.Value.CreateFont(12);
        var recorder = new OutlineRecorder();

        //Act
        var drawn = font.RenderGlyphOutline(ushort.MaxValue, recorder, Vector2.Zero, 72f);

        //Assert
        drawn.Should().BeFalse();
        recorder.Glyphs.Should().BeEmpty();
        font.TryGetGlyphMetrics(ushort.MaxValue, out _).Should().BeFalse();
    }

    [Fact]
    public void RenderGlyphOutline_draws_cubic_outlines_for_a_cff2_variation_instance()
    {
        //Arrange
        var family = VariationTestData.LoadFamily(VariationTestData.SourceSerifCff2);
        var light = new Font(family, 1000, FontStyle.Regular, new[] { FontVariation.Weight(200) });
        var heavy = new Font(family, 1000, FontStyle.Regular, new[] { FontVariation.Weight(900) });
        light.FontMetrics.TryGetGlyphId(new CodePoint('o'), out var oId);
        var lightRecorder = new OutlineRecorder();
        var heavyRecorder = new OutlineRecorder();

        //Act
        light.RenderGlyphOutline(oId, lightRecorder, Vector2.Zero, 72f);
        heavy.RenderGlyphOutline(oId, heavyRecorder, Vector2.Zero, 72f);

        //Assert
        lightRecorder.Commands.Should().Contain("cubic");
        heavyRecorder.Glyphs[0].Should().HaveCount(lightRecorder.Glyphs[0].Count);
        var lightWidth = lightRecorder.Glyphs[0].Max(p => p.X) - lightRecorder.Glyphs[0].Min(p => p.X);
        var heavyWidth = heavyRecorder.Glyphs[0].Max(p => p.X) - heavyRecorder.Glyphs[0].Min(p => p.X);
        heavyWidth.Should().BeGreaterThan(lightWidth + 20);
    }

    [Fact]
    public void ShapeText_lays_out_a_variation_instance_with_its_advances()
    {
        //Arrange
        var family = VariationTestData.LoadFamily(VariationTestData.RobotoVariable);
        var black = new Font(family, 2048, FontStyle.Regular, new[] { FontVariation.Weight(900) });

        //Act
        var glyphs = TextShaper.ShapeText("Hno", new TextOptions(black) { KerningMode = KerningMode.None });

        //Assert: hmtx + HVAR at wght 900 (font units, because the size is the units per em)
        glyphs.Select(g => g.AdvanceX).Should().Equal(1439f, 1156f, 1151f);
        glyphs.All(g => ReferenceEquals(g.Font, black)).Should().BeTrue();
    }

    /// <summary>
    /// The usage the glyph-atlas lane follows: shape once, then fetch each distinct glyph's outline and metrics
    /// by font and glyph id, and place it at the shaped position.
    /// </summary>
    [Fact]
    public void usage_shape_a_line_and_build_an_atlas_from_glyph_outlines()
    {
        //Arrange
        var family = VariationTestData.LoadFamily(VariationTestData.RobotoVariable);
        var font = new Font(family, 24, FontStyle.Regular, new[] { FontVariation.Weight(650) });
        var options = new TextOptions(font) { KerningMode = KerningMode.Normal };
        var metrics = font.FontMetrics;

        //Act
        var line = TextShaper.ShapeText("Typography", options);
        var atlas = new Dictionary<(Font Font, ushort GlyphId), OutlineRecorder>();
        foreach (var glyph in line)
        {
            if (atlas.ContainsKey((glyph.Font, glyph.GlyphId))) continue;

            var outline = new OutlineRecorder();
            glyph.Font.RenderGlyphOutline(glyph.GlyphId, outline, Vector2.Zero, options.Dpi);
            atlas[(glyph.Font, glyph.GlyphId)] = outline;
        }

        //Assert
        line.Should().HaveCount(10);
        atlas.Should().HaveCount(8); // 'p' and 'y' repeat
        metrics.UnitsPerEm.Should().Be((ushort)2048);
        metrics.CapHeight.Should().BeGreaterThan((short)0);
        metrics.XHeight.Should().BeGreaterThan((short)0);
        line.All(g => !g.IsNotDef).Should().BeTrue();
        font.TryGetGlyphMetrics(line[0].GlyphId, out var t).Should().BeTrue();
        var unkernedT = t.AdvanceWidth * font.Size / metrics.UnitsPerEm;
        line[1].X.Should().BeLessThan(unkernedT); // "Ty" is kerned
    }
}
