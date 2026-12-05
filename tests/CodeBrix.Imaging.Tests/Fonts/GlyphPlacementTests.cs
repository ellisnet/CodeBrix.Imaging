using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Unicode;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts;

/// <summary>
/// Where glyphs moved off their pen position land - GPOS vertical placements (marks) and sub/superscript runs - in
/// TextRenderer, in the glyph boxes it announces, and in TextShaper, for TrueType and CFF2 outlines.
/// </summary>
public class GlyphPlacementTests
{
    private static Font VariableRoboto900(float size)
        => new(VariationTestData.LoadFamily(VariationTestData.RobotoVariable), size, FontStyle.Regular,
            new[] { FontVariation.Weight(900) });

    private static Font SourceSerif(float size)
        => VariationTestData.LoadFamily(VariationTestData.SourceSerifCff2).CreateFont(size);

    private static TextRun[] Runs(TextAttributes attributes)
        => attributes == TextAttributes.None
            ? Array.Empty<TextRun>()
            : new[] { new TextRun { Start = 1, End = 2, TextAttributes = attributes } };

    /// <summary>Draws each shaped glyph's outline where TextShaper says it goes, at the scale it reports.</summary>
    private static OutlineRecorder DrawShaped(string text, TextOptions options)
    {
        var recorder = new OutlineRecorder();
        foreach (var glyph in TextShaper.ShapeText(text, options))
        {
            var single = new OutlineRecorder();
            glyph.Font.RenderGlyphOutline(glyph.GlyphId, single, Vector2.Zero, options.Dpi);
            var fontScale = glyph.Font.Size * options.Dpi / (72f * glyph.Font.FontMetrics.UnitsPerEm);
            var factor = glyph.Scale / fontScale;
            recorder.Glyphs.Add(single.Glyphs[0].Select(p => p * factor + new Vector2(glyph.X, glyph.Y)).ToList());
        }

        return recorder;
    }

    [Fact]
    public void a_mark_placed_below_its_default_position_by_gpos_is_drawn_below_it()
    {
        //Arrange: at wght 900 Roboto's acute anchors 10 units LOWER over 'x' (fontTools: base - mark = -10).
        var font = VariableRoboto900(2048);
        var options = new TextOptions(font);
        var shaped = TextShaper.ShapeText("x́", options);
        var acute = new OutlineRecorder();
        font.RenderGlyphOutline(shaped[1].GlyphId, acute, new Vector2(shaped[1].X, shaped[1].BaselineY + 10), 72f);

        //Act
        var drawn = new OutlineRecorder();
        TextRenderer.RenderTextTo(drawn, "x́", options);

        //Assert
        drawn.Glyphs[1].Should().HaveCount(acute.Glyphs[0].Count);
        for (var i = 0; i < acute.Glyphs[0].Count; i++)
        {
            drawn.Glyphs[1][i].X.Should().BeApproximately(acute.Glyphs[0][i].X, 1e-2f);
            drawn.Glyphs[1][i].Y.Should().BeApproximately(acute.Glyphs[0][i].Y, 1e-2f);
        }
    }

    public static IEnumerable<object[]> Cases()
    {
        foreach (var font in new[] { "roboto900", "sourceserif" })
        foreach (var (text, attributes) in new[]
                 {
                     ("x́", TextAttributes.None),
                     ("HxH", TextAttributes.Subscript),
                     ("HxH", TextAttributes.Superscript)
                 })
            yield return new object[] { font, text, attributes };
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void TextShaper_positions_match_what_TextRenderer_draws(string fontName, string text, TextAttributes attributes)
    {
        //Arrange
        var font = fontName == "roboto900" ? VariableRoboto900(80) : SourceSerif(80);
        var options = new TextOptions(font) { Origin = new Vector2(5, 9), TextRuns = Runs(attributes) };

        //Act
        var drawn = new OutlineRecorder();
        TextRenderer.RenderTextTo(drawn, text, options);
        var shaped = DrawShaped(text, options);

        //Assert
        shaped.Glyphs.Should().HaveCount(drawn.Glyphs.Count);
        for (var g = 0; g < drawn.Glyphs.Count; g++)
        {
            shaped.Glyphs[g].Should().HaveCount(drawn.Glyphs[g].Count);
            for (var i = 0; i < drawn.Glyphs[g].Count; i++)
            {
                shaped.Glyphs[g][i].X.Should().BeApproximately(drawn.Glyphs[g][i].X, 1e-2f, "glyph {0} point {1}", g, i);
                shaped.Glyphs[g][i].Y.Should().BeApproximately(drawn.Glyphs[g][i].Y, 1e-2f, "glyph {0} point {1}", g, i);
            }
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void the_glyph_box_announced_to_the_renderer_contains_the_drawn_outline(string fontName, string text,
        TextAttributes attributes)
    {
        //Arrange
        var font = fontName == "roboto900" ? VariableRoboto900(80) : SourceSerif(80);
        var options = new TextOptions(font) { Origin = new Vector2(5, 9), TextRuns = Runs(attributes) };

        //Act
        var drawn = new OutlineRecorder();
        TextRenderer.RenderTextTo(drawn, text, options);

        //Assert: on-curve extremes of every glyph lie in its box (curves may bulge, so allow a pixel)
        for (var g = 0; g < drawn.Glyphs.Count; g++)
        {
            if (drawn.Glyphs[g].Count == 0) continue;

            var box = drawn.Boxes[g];
            drawn.Glyphs[g].Min(p => p.Y).Should().BeGreaterThan(box.Top - 1, "glyph {0} top", g);
            drawn.Glyphs[g].Max(p => p.Y).Should().BeLessThan(box.Bottom + 1, "glyph {0} bottom", g);
        }
    }

    [Fact]
    public void subscripts_are_drawn_below_and_superscripts_above_the_baseline()
    {
        //Arrange
        var font = FontTestHelper.LoadFont("Roboto-Regular.ttf").CreateFont(60);

        //Act
        var sub = TextShaper.ShapeText("HxH", new TextOptions(font) { TextRuns = Runs(TextAttributes.Subscript) });
        var sup = TextShaper.ShapeText("HxH", new TextOptions(font) { TextRuns = Runs(TextAttributes.Superscript) });

        //Assert (y grows downwards)
        (sub[1].Y - sub[1].BaselineY).Should().BeGreaterThan(0f);
        (sup[1].Y - sup[1].BaselineY).Should().BeLessThan(0f);
        sub[1].Scale.Y.Should().BeLessThan(sub[0].Scale.Y);
    }

    [Fact]
    public void a_backtrack_rule_at_the_start_of_the_text_does_not_throw()
    {
        //Arrange: Source Serif's GSUB chained-context rules look back from the first glyph here.
        var font = SourceSerif(24);

        //Act
        var glyphs = TextShaper.ShapeText("x́", new TextOptions(font));

        //Assert
        glyphs.Should().HaveCount(2);
        font.FontMetrics.TryGetGlyphId(new CodePoint('x'), out var xId);
        glyphs[0].GlyphId.Should().Be(xId);
    }
}
