using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using CodeBrix.Imaging.Fonts;
using CodeBrix.Imaging.Fonts.Rendering;
using CodeBrix.Imaging.PixelFormats;
using CodeBrix.Imaging.Tests.Helpers;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.Fonts;

/// <summary>
/// How <see cref="TextOptions.TextRuns"/> are normalized for layout: gaps get the default font, overlaps are trimmed,
/// runs outside the text are ignored - and the caller's own <see cref="TextRun"/> objects are never changed, so the
/// same options can be measured and drawn any number of times, with texts of any length, with stable results.
/// </summary>
public class TextLayoutTests
{
    private static readonly Lazy<FontFamily> Roboto = new(() => FontTestHelper.LoadFont("Roboto-Regular.ttf"));

    private static Font Roboto12 => Roboto.Value.CreateFont(12);

    private static Font Roboto24 => Roboto.Value.CreateFont(24);

    private static Font Roboto48 => Roboto.Value.CreateFont(48);

    /// <summary>A caller-defined run type carrying extra data a custom renderer reads back.</summary>
    private sealed class MarkedTextRun : TextRun
    {
        public string Marker { get; set; }
    }

    /// <summary>Collects the run each glyph was announced with.</summary>
    private sealed class RunRecorder : IGlyphRenderer
    {
        public List<TextRun> Runs { get; } = new();

        public void BeginText(FontRectangle bounds) { }

        public void EndText() { }

        public bool BeginGlyph(FontRectangle bounds, GlyphRendererParameters parameters)
        {
            Runs.Add(parameters.TextRun);
            return true;
        }

        public void EndGlyph() { }

        public void BeginFigure() { }

        public void EndFigure() { }

        public void MoveTo(Vector2 point) { }

        public void LineTo(Vector2 point) { }

        public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point) { }

        public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point) { }
    }

    /// <summary>The runtime type plus every public property value of every run, in order.</summary>
    private static List<string> Snapshot(IEnumerable<TextRun> runs)
        => runs.Select(run => run.GetType().FullName + "{" + string.Join(", ", run.GetType()
                .GetProperties()
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0)
                .OrderBy(p => p.Name)
                .Select(p => p.Name + "=" + FormatValue(p.GetValue(run)))) + "}")
            .ToList();

    private static string FormatValue(object value)
        => value is Font font
            ? $"Font({font.Name},{font.Size},#{System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(font)})"
            : value?.ToString() ?? "null";

    private static byte[] Draw(string text, TextOptions options)
    {
        using var image = new Image<Rgba32>(320, 80, new Rgba32(0, 0, 0, 255));
        image.DrawText(text, options, new Rgba32(255, 255, 255, 255));
        var bytes = new byte[320 * 80 * 4];
        image.CopyPixelDataTo(bytes);
        return bytes;
    }

    private static TextOptions Options(params TextRun[] runs)
        => new(Roboto12) { TextRuns = runs, Origin = new Vector2(4, 4) };

    [Fact]
    public void Measure_leaves_the_end_of_a_run_one_grapheme_short_of_the_text_unchanged()
    {
        //Arrange
        var run = new TextRun { Start = 0, End = 1, Font = Roboto48 };
        var options = Options(run);
        var before = Snapshot(options.TextRuns);

        //Act
        TextMeasurer.Measure("ab", options);

        //Assert
        run.End.Should().Be(1);
        Snapshot(options.TextRuns).Should().Equal(before);
    }

    [Fact]
    public void Measure_gives_a_one_grapheme_trailing_gap_the_default_font()
    {
        //Arrange - the trailing 'b' is not covered by any run, so it must be laid out at the base size 12,
        //exactly as if the caller had covered it with an explicit size-12 run.
        var implicitGap = Options(new TextRun { Start = 0, End = 1, Font = Roboto48 });
        var explicitGap = Options(
            new TextRun { Start = 0, End = 1, Font = Roboto48 },
            new TextRun { Start = 1, End = 2, Font = Roboto12 });

        //Act
        var measured = TextMeasurer.Measure("ab", implicitGap);
        var expected = TextMeasurer.Measure("ab", explicitGap);

        //Assert
        measured.Should().Be(expected);
        measured.Width.Should().BeApproximately(33f, 1f);
        TextMeasurer.Measure("ab", Options(new TextRun { Start = 0, End = 2, Font = Roboto48 })).Width
            .Should().BeGreaterThan(measured.Width + 10f);
    }

    [Fact]
    public void BuildTextRuns_fills_a_one_grapheme_trailing_gap_with_a_default_font_run()
    {
        //Arrange
        var run = new TextRun { Start = 0, End = 1, Font = Roboto48 };
        var options = Options(run);

        //Act
        var runs = TextLayout.BuildTextRuns("ab", options);

        //Assert
        runs.Should().HaveCount(2);
        runs[0].Should().BeSameAs(run);
        runs[1].Start.Should().Be(1);
        runs[1].End.Should().Be(2);
        runs[1].Font.Should().BeSameAs(options.Font);
    }

    [Fact]
    public void Measure_with_the_same_options_and_different_text_lengths_is_stable_and_leaves_runs_untouched()
    {
        //Arrange - the second text starts with a combining sequence (e + U+0301 is ONE grapheme).
        var options = Options(
            new TextRun { Start = 0, End = 1, Font = Roboto48, TextDecorations = TextDecorations.Underline },
            new TextRun { Start = 2, End = 3, Font = Roboto24, TextAttributes = TextAttributes.Superscript });
        var before = Snapshot(options.TextRuns);
        var texts = new[] { "ab", "e\u0301xyz", "abcd", "e\u0301", "ab" };

        //Act
        var first = texts.Select(t => TextMeasurer.Measure(t, options)).ToList();
        var second = texts.Select(t => TextMeasurer.Measure(t, options)).ToList();
        var fresh = texts.Select(t => TextMeasurer.Measure(t, Options(
            new TextRun { Start = 0, End = 1, Font = Roboto48, TextDecorations = TextDecorations.Underline },
            new TextRun { Start = 2, End = 3, Font = Roboto24, TextAttributes = TextAttributes.Superscript })))
            .ToList();

        //Assert
        second.Should().Equal(first);
        fresh.Should().Equal(first);
        first[0].Should().Be(first[4]);
        Snapshot(options.TextRuns).Should().Equal(before);
    }

    [Fact]
    public void Measure_treats_a_combining_sequence_as_one_grapheme_for_run_boundaries()
    {
        //Arrange - [0,1) covers "e\u0301"; the 'x' after it must get the default font.
        var options = Options(new TextRun { Start = 0, End = 1, Font = Roboto48 });
        var explicitRuns = Options(
            new TextRun { Start = 0, End = 1, Font = Roboto48 },
            new TextRun { Start = 1, End = 2, Font = Roboto12 });

        //Act
        var measured = TextMeasurer.Measure("e\u0301x", options);

        //Assert
        measured.Should().Be(TextMeasurer.Measure("e\u0301x", explicitRuns));
        options.TextRuns[0].End.Should().Be(1);
    }

    [Fact]
    public void Measure_leaves_a_run_without_a_font_without_a_font()
    {
        //Arrange
        var run = new TextRun { Start = 1, End = 5, TextDecorations = TextDecorations.Underline };
        var options = Options(run);
        var before = Snapshot(options.TextRuns);

        //Act
        var measured = TextMeasurer.Measure("Hello", options);

        //Assert
        run.Font.Should().BeNull();
        Snapshot(options.TextRuns).Should().Equal(before);
        measured.Should().Be(TextMeasurer.Measure("Hello", Options(
            new TextRun { Start = 1, End = 5, Font = Roboto12, TextDecorations = TextDecorations.Underline })));
    }

    [Fact]
    public void Measure_trims_overlapping_runs_without_changing_the_callers_runs()
    {
        //Arrange - the later run wins the overlap [3,6).
        var options = Options(
            new TextRun { Start = 0, End = 6, Font = Roboto48 },
            new TextRun { Start = 3, End = 11, Font = Roboto24 });
        var before = Snapshot(options.TextRuns);
        var trimmed = Options(
            new TextRun { Start = 0, End = 3, Font = Roboto48 },
            new TextRun { Start = 3, End = 11, Font = Roboto24 });

        //Act
        var first = TextMeasurer.Measure("Hello world", options);
        var second = TextMeasurer.Measure("Hello world", options);

        //Assert
        first.Should().Be(TextMeasurer.Measure("Hello world", trimmed));
        second.Should().Be(first);
        Snapshot(options.TextRuns).Should().Equal(before);
    }

    [Fact]
    public void Measure_lets_the_later_of_two_runs_with_the_same_start_win()
    {
        //Arrange - this used to throw, because trimming the first run left it empty.
        var options = Options(
            new TextRun { Start = 0, End = 2, Font = Roboto48 },
            new TextRun { Start = 0, End = 3, Font = Roboto24 });
        var before = Snapshot(options.TextRuns);

        //Act
        var measured = TextMeasurer.Measure("Hello", options);

        //Assert
        measured.Should().Be(TextMeasurer.Measure("Hello", Options(new TextRun { Start = 0, End = 3, Font = Roboto24 })));
        Snapshot(options.TextRuns).Should().Equal(before);
    }

    [Theory]
    [InlineData("start")]
    [InlineData("middle")]
    [InlineData("end")]
    public void Measure_and_DrawText_fill_gaps_with_the_default_font(string where)
    {
        //Arrange - every gap here is two or more graphemes, which the layout always filled with the default font;
        //the explicit version covers the same gaps with size-12 runs.
        var (runs, explicitRuns) = where switch
        {
            "start" => (new[] { new TextRun { Start = 2, End = 11, Font = Roboto48 } },
                new[]
                {
                    new TextRun { Start = 0, End = 2, Font = Roboto12 },
                    new TextRun { Start = 2, End = 11, Font = Roboto48 }
                }),
            "middle" => (new[]
                {
                    new TextRun { Start = 0, End = 2, Font = Roboto48 },
                    new TextRun { Start = 5, End = 11, Font = Roboto24 }
                },
                new[]
                {
                    new TextRun { Start = 0, End = 2, Font = Roboto48 },
                    new TextRun { Start = 2, End = 5, Font = Roboto12 },
                    new TextRun { Start = 5, End = 11, Font = Roboto24 }
                }),
            _ => (new[] { new TextRun { Start = 0, End = 3, Font = Roboto48 } },
                new[]
                {
                    new TextRun { Start = 0, End = 3, Font = Roboto48 },
                    new TextRun { Start = 3, End = 11, Font = Roboto12 }
                })
        };
        var options = Options(runs);
        var before = Snapshot(options.TextRuns);

        //Act
        var measured = TextMeasurer.Measure("Hello world", options);
        var pixels = Draw("Hello world", options);

        //Assert
        measured.Should().Be(TextMeasurer.Measure("Hello world", Options(explicitRuns)));
        pixels.Should().Equal(Draw("Hello world", Options(explicitRuns)));
        pixels.Any(b => b != 0 && b != 255).Should().BeTrue();
        Snapshot(options.TextRuns).Should().Equal(before);
    }

    [Fact]
    public void DrawText_with_a_one_grapheme_trailing_gap_matches_an_explicit_default_font_run()
    {
        //Arrange
        var options = Options(new TextRun { Start = 0, End = 4, Font = Roboto48 });
        var explicitRuns = Options(
            new TextRun { Start = 0, End = 4, Font = Roboto48 },
            new TextRun { Start = 4, End = 5, Font = Roboto12 });

        //Act
        var pixels = Draw("Hello", options);

        //Assert
        pixels.Should().Equal(Draw("Hello", explicitRuns));
        pixels.Should().NotEqual(Draw("Hello", Options(new TextRun { Start = 0, End = 5, Font = Roboto48 })));
        options.TextRuns[0].End.Should().Be(4);
    }

    [Fact]
    public void DrawText_with_a_run_without_a_font_keeps_its_decorations()
    {
        //Arrange
        var options = Options(new TextRun { Start = 0, End = 5, TextDecorations = TextDecorations.Underline });
        var withFont = Options(
            new TextRun { Start = 0, End = 5, Font = Roboto12, TextDecorations = TextDecorations.Underline });

        //Act
        var pixels = Draw("Hello", options);

        //Assert
        pixels.Should().Equal(Draw("Hello", withFont));
        pixels.Should().NotEqual(Draw("Hello", Options()));
        options.TextRuns[0].Font.Should().BeNull();
    }

    [Fact]
    public void Measure_ignores_runs_that_start_at_or_after_the_end_of_the_text()
    {
        //Arrange - options written for a longer text, reused for a shorter one (this used to throw).
        var options = Options(
            new TextRun { Start = 0, End = 2, Font = Roboto48 },
            new TextRun { Start = 2, End = 4, Font = Roboto24 },
            new TextRun { Start = 6, End = 9, Font = Roboto24 });
        var before = Snapshot(options.TextRuns);

        //Act
        var measured = TextMeasurer.Measure("ab", options);

        //Assert
        measured.Should().Be(TextMeasurer.Measure("ab", Options(new TextRun { Start = 0, End = 2, Font = Roboto48 })));
        Snapshot(options.TextRuns).Should().Equal(before);
    }

    [Fact]
    public void Measure_still_rejects_a_run_whose_end_is_not_after_its_start()
    {
        //Arrange
        var options = Options(new TextRun { Start = 6, End = 6, Font = Roboto48 });

        //Act
        Action act = () => TextMeasurer.Measure("ab", options);

        //Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void RenderTextTo_hands_the_renderer_the_callers_run_when_it_needs_no_normalizing()
    {
        //Arrange
        var run = new MarkedTextRun { Start = 0, End = 2, Font = Roboto24, Marker = "kept" };
        var recorder = new RunRecorder();

        //Act
        TextRenderer.RenderTextTo(recorder, "ab", Options(run));

        //Assert
        recorder.Runs.Should().HaveCount(2);
        recorder.Runs.Should().OnlyContain(r => ReferenceEquals(r, run));
    }

    [Fact]
    public void RenderTextTo_hands_the_renderer_a_copy_of_the_callers_run_type_and_data_when_normalizing()
    {
        //Arrange - no font (filled from the options) and trimmed by the following run: both need a private copy.
        var run = new MarkedTextRun
        {
            Start = 0,
            End = 3,
            Marker = "kept",
            TextAttributes = TextAttributes.Subscript,
            TextDecorations = TextDecorations.Strikeout | TextDecorations.Overline
        };
        var next = new TextRun { Start = 2, End = 3, Font = Roboto24 };
        var options = Options(run, next);
        var before = Snapshot(options.TextRuns);
        var recorder = new RunRecorder();

        //Act
        TextRenderer.RenderTextTo(recorder, "abc", options);

        //Assert
        Snapshot(options.TextRuns).Should().Equal(before);
        recorder.Runs.Should().HaveCount(3);
        var copy = recorder.Runs[0].Should().BeOfType<MarkedTextRun>().Subject;
        copy.Should().NotBeSameAs(run);
        recorder.Runs[1].Should().BeSameAs(copy);
        copy.Marker.Should().Be("kept");
        copy.Start.Should().Be(0);
        copy.End.Should().Be(2);
        copy.Font.Should().BeSameAs(options.Font);
        copy.TextAttributes.Should().Be(TextAttributes.Subscript);
        copy.TextDecorations.Should().Be(TextDecorations.Strikeout | TextDecorations.Overline);
        recorder.Runs[2].Should().BeSameAs(next);
    }
}
