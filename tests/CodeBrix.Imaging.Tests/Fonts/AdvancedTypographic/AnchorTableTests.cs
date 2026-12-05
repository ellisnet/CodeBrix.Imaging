using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Tables.AdvancedTypographic.GPos;
using CodeBrix.Imaging.Fonts.Tables.TrueType;
using CodeBrix.Imaging.Fonts.Unicode;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts.AdvancedTypographic;

public class AnchorTableTests
{
    [Fact]
    public void AnchorFormat2_takes_the_contour_point_of_the_positioned_glyph_not_of_its_code_point()
    {
        //Arrange: the shaping data holds glyph 'H' for the code point 'x' (as after a substitution).
        var font = FontTestHelper.LoadFont("Roboto-Regular.ttf").CreateFont(12);
        var metrics = font.FontMetrics;
        metrics.TryGetGlyphId(new CodePoint('H'), out var hId);
        metrics.TryGetGlyphId(new CodePoint('x'), out var xId);
        font.TryGetGlyphMetrics(hId, out var h);
        font.TryGetGlyphMetrics(xId, out var x);
        var hPoint = ((TrueTypeGlyphMetrics)h).GetOutline().ControlPoints.Span[2];
        var xPoint = ((TrueTypeGlyphMetrics)x).GetOutline().ControlPoints.Span[2];
        var options = new TextOptions(font) { HintingMode = HintingMode.HintXY };
        var collection = new GlyphPositioningCollection(options);
        var data = new GlyphShapingData(new TextRun { Start = 0, End = 1, Font = font })
        {
            GlyphId = hId,
            CodePoint = new CodePoint('x')
        };
        var anchor = new AnchorTable.AnchorFormat2(-1, -1, 2);

        //Act
        var xy = anchor.GetAnchor(metrics, data, collection);

        //Assert
        hPoint.Should().NotBe(xPoint);
        ((float)xy.XCoordinate).Should().Be(hPoint.X);
        ((float)xy.YCoordinate).Should().Be(hPoint.Y);
    }

    [Fact]
    public void AnchorFormat2_uses_its_coordinates_when_hinting_is_off()
    {
        //Arrange
        var font = FontTestHelper.LoadFont("Roboto-Regular.ttf").CreateFont(12);
        var collection = new GlyphPositioningCollection(new TextOptions(font));
        var data = new GlyphShapingData(new TextRun { Start = 0, End = 1, Font = font }) { GlyphId = 5 };

        //Act
        var xy = new AnchorTable.AnchorFormat2(120, 340, 2).GetAnchor(font.FontMetrics, data, collection);

        //Assert
        xy.XCoordinate.Should().Be((short)120);
        xy.YCoordinate.Should().Be((short)340);
    }
}
