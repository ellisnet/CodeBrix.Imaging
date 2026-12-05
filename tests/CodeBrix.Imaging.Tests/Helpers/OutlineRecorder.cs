using System.Collections.Generic;
using System.Numerics;
using CodeBrix.Imaging.Fonts;

namespace CodeBrix.Imaging.Tests.Helpers;

/// <summary>Records outline commands; also collects one point list per glyph (BeginGlyph..EndGlyph).</summary>
internal sealed class OutlineRecorder : IGlyphRenderer
{
    public List<List<Vector2>> Glyphs { get; } = new();

    public List<string> Commands { get; } = new();

    /// <summary>The box each BeginGlyph call announced.</summary>
    public List<FontRectangle> Boxes { get; } = new();

    private List<Vector2> Current => Glyphs[^1];

    public void BeginText(FontRectangle bounds) { }

    public void EndText() { }

    public bool BeginGlyph(FontRectangle bounds, GlyphRendererParameters parameters)
    {
        Glyphs.Add(new List<Vector2>());
        Boxes.Add(bounds);
        return true;
    }

    public void EndGlyph() { }

    public void BeginFigure() => Commands.Add("begin");

    public void EndFigure() => Commands.Add("end");

    public void MoveTo(Vector2 point)
    {
        Commands.Add("move");
        Current.Add(point);
    }

    public void LineTo(Vector2 point)
    {
        Commands.Add("line");
        Current.Add(point);
    }

    public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point)
    {
        Commands.Add("quad");
        Current.Add(secondControlPoint);
        Current.Add(point);
    }

    public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point)
    {
        Commands.Add("cubic");
        Current.Add(secondControlPoint);
        Current.Add(thirdControlPoint);
        Current.Add(point);
    }
}
