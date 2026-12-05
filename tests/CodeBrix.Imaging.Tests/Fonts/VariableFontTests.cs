using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Rendering;
using CodeBrix.Imaging.Fonts.Tables.TrueType;
using CodeBrix.Imaging.Fonts.Tables.Variations;
using CodeBrix.Imaging.Fonts.Unicode;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts;

/// <summary>
/// Variable-font scenarios over the real test fonts: Roboto (TrueType: fvar, avar, gvar, HVAR, GDEF/GPOS
/// variations), Source Code Pro and Source Serif 4 (CFF2: blend, HVAR, MVAR, GPOS variations). Expected numbers
/// were produced once from the fonts with an independent implementation (fontTools) and are written in here.
/// </summary>
public class VariableFontTests
{
    private static readonly Lazy<FontFamily> Roboto = new(() => VariationTestData.LoadFamily(VariationTestData.RobotoVariable));
    private static readonly Lazy<FontFamily> SourceCode = new(() => VariationTestData.LoadFamily(VariationTestData.SourceCodeCff2));
    private static readonly Lazy<FontFamily> SourceSerif = new(() => VariationTestData.LoadFamily(VariationTestData.SourceSerifCff2));

    private static Font At(FontFamily family, params FontVariation[] variations)
        => new(family, 12, FontStyle.Regular, variations);

    private static GlyphMetrics Glyph(Font font, char c)
    {
        font.FontMetrics.TryGetGlyphId(new CodePoint(c), out var glyphId);
        font.TryGetGlyphMetrics(glyphId, out var metrics).Should().BeTrue();
        return metrics;
    }

    [Fact]
    public void VariationAxes_lists_the_fvar_axes_with_names_and_ranges()
    {
        //Act
        var axes = Roboto.Value.CreateFont(12).VariationAxes;

        //Assert
        axes.Should().HaveCount(2);
        axes[0].Tag.Should().Be("wght");
        axes[0].Name.Should().Be("Weight");
        axes[0].MinValue.Should().Be(100f);
        axes[0].DefaultValue.Should().Be(400f);
        axes[0].MaxValue.Should().Be(900f);
        axes[0].IsHidden.Should().BeFalse();
        axes[1].Tag.Should().Be("wdth");
        axes[1].MinValue.Should().Be(75f);
        axes[1].MaxValue.Should().Be(100f);
        axes[1].ToString().Should().Be("wdth 75..100 (default 100)");
    }

    [Fact]
    public void NamedInstances_lists_the_fvar_instances()
    {
        //Act
        var roboto = Roboto.Value.CreateFont(12).NamedInstances;
        var serif = SourceSerif.Value.CreateFont(12).NamedInstances;

        //Assert
        roboto.Should().HaveCount(18);
        roboto[0].Name.Should().Be("Thin");
        roboto[0].Coordinates.Should().Equal(FontVariation.Weight(100), FontVariation.Width(100));
        serif.Should().HaveCount(30);
        serif[0].Name.Should().Be("Caption ExtraLight");
        serif[0].Coordinates.Should().Equal(FontVariation.Weight(200), FontVariation.OpticalSize(8));
    }

    [Fact]
    public void a_font_that_is_not_variable_has_no_axes_and_ignores_variations()
    {
        //Arrange
        var family = FontTestHelper.LoadFont("Roboto-Regular.ttf");
        var plain = family.CreateFont(12);

        //Act
        var varied = new Font(plain, new[] { FontVariation.Weight(700) });

        //Assert
        plain.VariationAxes.Should().BeEmpty();
        plain.NamedInstances.Should().BeEmpty();
        varied.FontMetrics.Should().BeSameAs(plain.FontMetrics);
        varied.FontMetrics.Variations.Should().BeEmpty();
    }

    [Fact]
    public void values_on_the_default_instance_or_unknown_axes_give_the_font_itself()
    {
        //Arrange
        var plain = Roboto.Value.CreateFont(12);

        //Act
        var atDefault = At(Roboto.Value, FontVariation.Weight(400), FontVariation.Width(100));
        var unknown = At(Roboto.Value, new FontVariation("ZZZZ", 3));
        var empty = new Font(plain, Array.Empty<FontVariation>());

        //Assert
        atDefault.FontMetrics.Should().BeSameAs(plain.FontMetrics);
        unknown.FontMetrics.Should().BeSameAs(plain.FontMetrics);
        empty.FontMetrics.Should().BeSameAs(plain.FontMetrics);
    }

    [Fact]
    public void instances_are_cached_and_values_are_clamped_to_the_axis_range()
    {
        //Act
        var bold = At(Roboto.Value, FontVariation.Weight(900));
        var again = new Font(Roboto.Value, 30, FontStyle.Regular, new[] { FontVariation.Weight(900) });
        var beyond = At(Roboto.Value, FontVariation.Weight(2000));

        //Assert
        again.FontMetrics.Should().BeSameAs(bold.FontMetrics);
        beyond.FontMetrics.Should().BeSameAs(bold.FontMetrics);
        beyond.Variations.Should().Equal(FontVariation.Weight(2000));
        beyond.FontMetrics.Variations.Should().Equal(FontVariation.Weight(900));
    }

    [Fact]
    public void prototype_constructors_keep_the_variations()
    {
        //Arrange
        var bold = At(Roboto.Value, FontVariation.Weight(700));

        //Act
        var bigger = new Font(bold, 40f);
        var styled = new Font(bold, 40f, FontStyle.Regular);

        //Assert
        bigger.Variations.Should().Equal(FontVariation.Weight(700));
        bigger.FontMetrics.Should().BeSameAs(bold.FontMetrics);
        styled.FontMetrics.Should().BeSameAs(bold.FontMetrics);
    }

    [Theory]
    [InlineData("wgh")]
    [InlineData("wghtt")]
    [InlineData("wgét")]
    public void FontVariation_rejects_tags_that_are_not_four_printable_ascii_characters(string tag)
    {
        //Arrange
        Action act = () => _ = new FontVariation(tag, 1);

        //Act + Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void normalized_coordinates_go_through_avar_and_land_on_the_f2dot14_grid()
    {
        //Act
        var metrics = (StreamFontMetrics)At(Roboto.Value, FontVariation.Weight(700)).FontMetrics;

        //Assert: (700 - 400) / 500 = 0.6 -> 9830/16384 -> avar node -> 11101/16384
        metrics.VariationInstance.Coordinates.Should().Equal(11101f / 16384f, 0f);
    }

    [Theory]
    [InlineData(VariationTestData.RobotoVariable)]
    [InlineData(VariationTestData.SourceCodeCff2)]
    [InlineData(VariationTestData.SourceSerifCff2)]
    public void an_instance_at_the_default_coordinates_reproduces_the_default_font_exactly(string resource)
    {
        //Arrange
        var family = VariationTestData.LoadFamily(resource);
        var baseMetrics = (StreamFontMetrics)family.CreateFont(12).FontMetrics;
        var axisCount = baseMetrics.VariationAxes.Count;

        //Act
        var forced = baseMetrics.CreateInstanceFromNormalized(new float[axisCount]);

        //Assert: font-wide metrics
        forced.Ascender.Should().Be(baseMetrics.Ascender);
        forced.Descender.Should().Be(baseMetrics.Descender);
        forced.LineGap.Should().Be(baseMetrics.LineGap);
        forced.LineHeight.Should().Be(baseMetrics.LineHeight);
        forced.XHeight.Should().Be(baseMetrics.XHeight);
        forced.CapHeight.Should().Be(baseMetrics.CapHeight);
        forced.UnderlinePosition.Should().Be(baseMetrics.UnderlinePosition);
        forced.UnderlineThickness.Should().Be(baseMetrics.UnderlineThickness);
        forced.StrikeoutPosition.Should().Be(baseMetrics.StrikeoutPosition);
        forced.StrikeoutSize.Should().Be(baseMetrics.StrikeoutSize);

        // Every glyph: advance, side bearing, size, and (TrueType) every outline point.
        var checkedOutlines = 0;
        for (var id = 0; baseMetrics.TryCreateGlyphMetrics((ushort)id, out var expected); id++)
        {
            forced.TryCreateGlyphMetrics((ushort)id, out var actual).Should().BeTrue();
            actual.AdvanceWidth.Should().Be(expected.AdvanceWidth, "glyph {0} advance", id);
            actual.AdvanceHeight.Should().Be(expected.AdvanceHeight, "glyph {0} advance height", id);
            actual.LeftSideBearing.Should().Be(expected.LeftSideBearing, "glyph {0} lsb", id);

            if (expected is TrueTypeGlyphMetrics expectedTrueType)
            {
                // Empty glyphs have no outline to compare. (The default instance's loader hands the first empty
                // glyph it resolves the outline of glyph 0, so only the instance side decides emptiness.)
                var expectedOutline = expectedTrueType.GetOutline();
                var actualOutline = ((TrueTypeGlyphMetrics)actual).GetOutline();
                if (actualOutline.ControlPoints.Length == 0) continue;

                actualOutline.ControlPoints.ToArray().Should().Equal(expectedOutline.ControlPoints.ToArray());
                actualOutline.EndPoints.ToArray().Should().Equal(expectedOutline.EndPoints.ToArray());
                actualOutline.OnCurves.ToArray().Should().Equal(expectedOutline.OnCurves.ToArray());
                actual.Width.Should().Be(expected.Width, "glyph {0} width", id);
                actual.Height.Should().Be(expected.Height, "glyph {0} height", id);
                checkedOutlines++;
            }
            else
            {
                actual.Width.Should().Be(expected.Width, "glyph {0} width", id);
                actual.Height.Should().Be(expected.Height, "glyph {0} height", id);
                actual.TopSideBearing.Should().Be(expected.TopSideBearing, "glyph {0} tsb", id);
                checkedOutlines++;
            }
        }

        checkedOutlines.Should().BeGreaterThan(200);
    }

    [Theory]
    [InlineData(100f, 100f, 1438, 1121, 1127)]
    [InlineData(400f, 100f, 1461, 1131, 1168)]
    [InlineData(700f, 100f, 1446, 1148, 1156)]
    [InlineData(900f, 100f, 1439, 1156, 1151)]
    [InlineData(400f, 75f, 1270, 992, 1028)]
    [InlineData(900f, 75f, 1248, 1017, 1011)]
    public void advances_follow_hmtx_plus_hvar_for_truetype(float weight, float width, int h, int n, int o)
    {
        //Arrange
        var font = At(Roboto.Value, FontVariation.Weight(weight), FontVariation.Width(width));

        //Act + Assert
        ((int)Glyph(font, 'H').AdvanceWidth).Should().Be(h);
        ((int)Glyph(font, 'n').AdvanceWidth).Should().Be(n);
        ((int)Glyph(font, 'o').AdvanceWidth).Should().Be(o);
    }

    [Theory]
    [InlineData(900f, 20f, 756, 620, 572)]
    [InlineData(400f, 60f, 700, 558, 501)]
    [InlineData(900f, 60f, 688, 572, 540)]
    [InlineData(200f, 8f, 848, 672, 608)]
    public void advances_follow_hmtx_plus_hvar_for_cff2_on_two_axes(float weight, float opticalSize, int h, int n, int o)
    {
        //Arrange
        var font = At(SourceSerif.Value, FontVariation.Weight(weight), FontVariation.OpticalSize(opticalSize));

        //Act + Assert
        ((int)Glyph(font, 'H').AdvanceWidth).Should().Be(h);
        ((int)Glyph(font, 'n').AdvanceWidth).Should().Be(n);
        ((int)Glyph(font, 'o').AdvanceWidth).Should().Be(o);
    }

    [Theory]
    [InlineData(100f, 200, 1238)]
    [InlineData(400f, 169, 1288)]
    [InlineData(900f, 111, 1328)]
    public void truetype_outlines_move_with_gvar(float weight, int xMin, int xMax)
    {
        //Arrange
        var font = At(Roboto.Value, FontVariation.Weight(weight));
        var outline = ((TrueTypeGlyphMetrics)Glyph(font, 'H')).GetOutline().ControlPoints.ToArray();

        //Act
        var min = outline.Min(p => p.X);
        var max = outline.Max(p => p.X);

        //Assert
        min.Should().BeApproximately(xMin, 0.01f);
        max.Should().BeApproximately(xMax, 0.01f);
        outline.Max(p => p.Y).Should().BeApproximately(1456f, 0.01f);
    }

    [Fact]
    public void cff2_fonts_load_and_blend_outlines()
    {
        //Arrange
        var light = At(SourceCode.Value);
        var black = At(SourceCode.Value, FontVariation.Weight(900));

        //Act
        var lightH = Glyph(light, 'H');
        var blackH = Glyph(black, 'H');

        //Assert: H spans 92..508 x 0..660 at the default (wght 200), 58..542 x 0..650 at 900
        lightH.LeftSideBearing.Should().Be((short)92);
        lightH.Width.Should().Be(416f);
        lightH.Height.Should().Be(660f);
        blackH.LeftSideBearing.Should().Be((short)58);
        blackH.Width.Should().Be(484f);
        blackH.Height.Should().Be(650f);
        blackH.AdvanceWidth.Should().Be((ushort)600);
    }

    [Theory]
    [InlineData(VariationTestData.RobotoVariable, 100f, 900f, "Hno")]
    [InlineData(VariationTestData.SourceCodeCff2, 200f, 900f, "Hno")]
    [InlineData(VariationTestData.SourceSerifCff2, 200f, 900f, "no")]
    public void ink_grows_steadily_with_weight(string resource, float from, float to, string glyphs)
    {
        //Arrange
        var family = VariationTestData.LoadFamily(resource);

        foreach (var c in glyphs)
        {
            //Act
            var widths = new List<float>();
            for (var weight = from; weight <= to; weight += 100)
                widths.Add(Glyph(At(family, FontVariation.Weight(weight)), c).Width);

            //Assert
            for (var i = 1; i < widths.Count; i++)
                widths[i].Should().BeGreaterThan(widths[i - 1], "'{0}' at step {1}", c, i);
        }
    }

    [Fact]
    public void the_two_axes_of_a_cff2_font_vary_independently()
    {
        //Arrange
        var regular = At(SourceSerif.Value);
        var heavy = At(SourceSerif.Value, FontVariation.Weight(900));
        var display = At(SourceSerif.Value, FontVariation.OpticalSize(60));
        var both = At(SourceSerif.Value, FontVariation.Weight(900), FontVariation.OpticalSize(60));

        //Act
        var o = new[] { regular, heavy, display, both }.Select(f => Glyph(f, 'o')).ToArray();

        //Assert: weight widens the 'o', a larger optical size narrows it, on each side of the other axis
        o[1].Width.Should().BeGreaterThan(o[0].Width);
        o[3].Width.Should().BeGreaterThan(o[2].Width);
        o[2].Width.Should().BeLessThan(o[0].Width);
        o[3].Width.Should().BeLessThan(o[1].Width);
    }

    [Fact]
    public void hvar_agrees_with_the_gvar_phantom_points()
    {
        //Arrange
        var baseMetrics = (StreamFontMetrics)Roboto.Value.CreateFont(12).FontMetrics;
        var tables = baseMetrics.VariationTables;

        foreach (var weight in new[] { 100f, 250f, 700f, 900f })
        {
            var coordinates = tables.Normalize(new[] { FontVariation.Weight(weight) }, out _);
            var instance = (StreamFontMetrics)At(Roboto.Value, FontVariation.Weight(weight)).FontMetrics;
            foreach (var c in "Hnoe$")
            {
                baseMetrics.TryGetGlyphId(new CodePoint(c), out var glyphId);
                baseMetrics.TryCreateGlyphMetrics(glyphId, out var baseGlyph);
                var outline = ((TrueTypeGlyphMetrics)baseGlyph).GetOutline();
                var count = outline.ControlPoints.Length;
                var original = new Vector2[count + 4];
                outline.ControlPoints.Span.CopyTo(original);

                //Act
                var deltas = tables.GVar.GetDeltas(glyphId, coordinates, original, outline.EndPoints.Span);
                var phantomAdvance = baseGlyph.AdvanceWidth + (deltas[count + 1].X - deltas[count].X);
                instance.TryCreateGlyphMetrics(glyphId, out var varied);

                //Assert
                ((float)varied.AdvanceWidth).Should().BeApproximately(phantomAdvance, 1f, "'{0}' at {1}", c, weight);
            }
        }
    }

    [Fact]
    public void mvar_moves_the_font_wide_metrics()
    {
        //Arrange
        var light = At(SourceCode.Value).FontMetrics;

        //Act
        var black = At(SourceCode.Value, FontVariation.Weight(900)).FontMetrics;

        //Assert
        light.XHeight.Should().Be((short)478);
        light.StrikeoutPosition.Should().Be((short)286);
        black.XHeight.Should().Be((short)500);
        black.StrikeoutPosition.Should().Be((short)300);
        black.CapHeight.Should().Be(light.CapHeight);
    }

    [Theory]
    [InlineData(400f, -87, -99)]
    [InlineData(900f, -77, -208)]
    [InlineData(100f, -87, -99)]
    public void gpos_kerning_takes_its_variation_index_deltas(float weight, int av, int to)
    {
        //Arrange
        var font = At(Roboto.Value, FontVariation.Weight(weight));
        var unitsFont = new Font(font, (float)font.FontMetrics.UnitsPerEm);

        //Act
        var kernAV = Kerning(unitsFont, "AV");
        var kernTo = Kerning(unitsFont, "To");

        //Assert
        kernAV.Should().BeApproximately(av, 0.01f);
        kernTo.Should().BeApproximately(to, 0.01f);
    }

    [Theory]
    [InlineData(400f, 20f, -70)]
    [InlineData(900f, 8f, -50)]
    public void gpos_class_kerning_of_a_cff2_font_takes_its_variation_index_deltas(float weight, float opsz, int to)
    {
        //Arrange
        var font = At(SourceSerif.Value, FontVariation.Weight(weight), FontVariation.OpticalSize(opsz));
        var unitsFont = new Font(font, (float)font.FontMetrics.UnitsPerEm);

        //Act + Assert
        Kerning(unitsFont, "To").Should().BeApproximately(to, 0.01f);
    }

    private static float Kerning(Font font, string pair)
    {
        var kerned = TextShaper.ShapeText(pair, new TextOptions(font));
        var plain = TextShaper.ShapeText(pair, new TextOptions(font) { KerningMode = KerningMode.None });
        return kerned[0].AdvanceX - plain[0].AdvanceX;
    }

    [Theory]
    [InlineData(400f, 1074f, -10f)]
    [InlineData(900f, 1056f, -10f)]
    public void mark_anchors_take_their_variation_index_deltas(float weight, float markX, float markYUp)
    {
        //Arrange
        var font = At(Roboto.Value, FontVariation.Weight(weight));
        var unitsFont = new Font(font, (float)font.FontMetrics.UnitsPerEm);

        //Act
        var glyphs = TextShaper.ShapeText("x́", new TextOptions(unitsFont));

        //Assert
        glyphs.Should().HaveCount(2);
        (glyphs[1].X - glyphs[0].X).Should().BeApproximately(markX, 0.01f);
        (glyphs[1].BaselineY - glyphs[1].Y).Should().BeApproximately(markYUp, 0.01f);
    }

    [Fact]
    public void heavier_instances_draw_more_ink_and_are_not_hinted()
    {
        //Arrange
        static int Ink(Font font, HintingMode hinting, out Image<L8> image)
        {
            image = new Image<L8>(400, 80, new L8(0));
            image.DrawText("Hamburgefonstiv", new TextOptions(font) { Origin = new Vector2(5, 5), HintingMode = hinting },
                new L8(255));
            var sum = 0;
            image.ProcessPixelRows(rows =>
            {
                for (var y = 0; y < rows.Height; y++)
                    foreach (var p in rows.GetRowSpan(y)) sum += p.PackedValue;
            });
            return sum;
        }

        var thin = new Font(Roboto.Value, 32, FontStyle.Regular, new[] { FontVariation.Weight(100) });
        var black = new Font(Roboto.Value, 32, FontStyle.Regular, new[] { FontVariation.Weight(900) });

        //Act
        var thinInk = Ink(thin, HintingMode.None, out var thinImage);
        var blackInk = Ink(black, HintingMode.None, out var blackImage);
        var blackHintedInk = Ink(black, HintingMode.HintXY, out var blackHinted);

        //Assert
        blackInk.Should().BeGreaterThan(thinInk * 2);
        blackHintedInk.Should().Be(blackInk);
        thinImage.Dispose();
        blackImage.Dispose();
        blackHinted.Dispose();
    }
}
