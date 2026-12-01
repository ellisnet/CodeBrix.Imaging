using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using CodeBrix.Imaging.ViewTransforms.Luts;
using SilverAssertions;
using Xunit;

namespace CodeBrix.Imaging.Tests.ViewTransforms.Luts;

/// <summary>
/// Checks the ".cube" reader against the shapes those files actually take, and the writer: what it emits, that it
/// never emits an exponent, and that a table written and read again is the very same table.
/// </summary>
public class CubeLutFileTests
{
    [Fact]
    public void a_three_dimensional_table_is_read_with_red_changing_fastest()
    {
        //Arrange
        string text = string.Join(
            '\n',
            "# a two-node identity table",
            "TITLE \"two nodes\"",
            "LUT_3D_SIZE 2",
            string.Empty,
            "0.0 0.0 0.0",
            "1.0 0.0 0.0",
            "0.0 1.0 0.0",
            "1.0 1.0 0.0",
            "0.0 0.0 1.0",
            "1.0 0.0 1.0",
            "0.0 1.0 1.0",
            "1.0 1.0 1.0");

        //Act
        CubeLut cube = CubeLutFile.Parse(text, "fallback");

        //Assert
        cube.Name.Should().Be("two nodes");
        cube.Lut3D.Size.Should().Be(2);
        cube.Lut1D.Should().BeNull();

        cube.Lut3D.Sample(0.25f, 0.5f, 1f, out float red, out float green, out float blue);
        red.Should().BeApproximately(0.25f, 1e-5f);
        green.Should().BeApproximately(0.5f, 1e-5f);
        blue.Should().BeApproximately(1f, 1e-5f);
    }

    [Fact]
    public void a_one_dimensional_table_becomes_three_curves()
    {
        //Arrange
        string text = string.Join('\n', "LUT_1D_SIZE 3", "0 0 0", "0.25 0.5 0.75", "1 1 1");

        //Act
        CubeLut cube = CubeLutFile.Parse(text, "curves");

        //Assert
        cube.Lut3D.Should().BeNull();
        cube.Lut1D.Size.Should().Be(3);
        cube.Name.Should().Be("curves");

        cube.Lut1D.Sample(0.5f, 0.5f, 0.5f, out float red, out float green, out float blue);
        red.Should().BeApproximately(0.25f, 1e-5f);
        green.Should().BeApproximately(0.5f, 1e-5f);
        blue.Should().BeApproximately(0.75f, 1e-5f);
    }

    [Fact]
    public void a_domain_wider_than_zero_to_one_is_applied_rather_than_refused()
    {
        //Arrange - an identity cube declared over 0 to 4, so an ordinary picture uses its bottom quarter
        string text = string.Join(
            '\n',
            "LUT_3D_SIZE 2",
            "DOMAIN_MIN 0 0 0",
            "DOMAIN_MAX 4 4 4",
            "0 0 0", "1 0 0", "0 1 0", "1 1 0", "0 0 1", "1 0 1", "0 1 1", "1 1 1");

        //Act
        CubeLut cube = CubeLutFile.Parse(text, null);

        //Assert
        cube.Lut3D.HasDefaultDomain.Should().BeFalse();
        cube.Lut3D.DomainMaximum[0].Should().Be(4f);

        cube.Lut3D.Sample(1f, 2f, 4f, out float red, out float green, out float blue);
        red.Should().BeApproximately(0.25f, 1e-5f);
        green.Should().BeApproximately(0.5f, 1e-5f);
        blue.Should().Be(1f);
    }

    [Fact]
    public void a_domain_that_does_not_rise_is_refused_by_name()
    {
        //Arrange
        string text = string.Join(
            '\n',
            "LUT_3D_SIZE 2",
            "DOMAIN_MIN 1 0 0",
            "DOMAIN_MAX 1 1 1",
            "0 0 0", "1 0 0", "0 1 0", "1 1 0", "0 0 1", "1 0 1", "0 1 1", "1 1 1");

        //Act
        Action parse = () => CubeLutFile.Parse(text, null);

        //Assert
        parse.Should().Throw<InvalidDataException>().WithMessage("*does not rise*");
    }

    [Fact]
    public void a_row_count_that_does_not_match_the_stated_size_is_named_as_the_fault()
    {
        //Arrange
        string text = string.Join('\n', "LUT_3D_SIZE 2", "0 0 0", "1 0 0");

        //Act
        Action parse = () => CubeLutFile.Parse(text, null);

        //Assert
        parse.Should().Throw<InvalidDataException>().WithMessage("*needs 8 rows*");
    }

    [Fact]
    public void text_that_states_no_size_at_all_is_not_a_cube_file()
    {
        //Arrange
        string text = "0 0 0\n1 1 1";

        //Act
        Action parse = () => CubeLutFile.Parse(text, null);

        //Assert
        parse.Should().Throw<InvalidDataException>().WithMessage("*neither LUT_3D_SIZE nor LUT_1D_SIZE*");
    }

    [Fact]
    public void a_missing_file_is_reported_by_path()
    {
        //Arrange
        string path = Path.Combine(Path.GetTempPath(), "codebrix-there-is-no-such-lut.cube");

        //Act
        Action read = () => CubeLutFile.ReadFile(path);

        //Assert
        read.Should().Throw<FileNotFoundException>().WithMessage("*there is no .cube lookup-table file*");
    }

    [Fact]
    public void a_file_on_disk_is_read_and_named_after_itself_when_it_has_no_title()
    {
        //Arrange
        string directory = Path.Combine(Path.GetTempPath(), "codebrix-cube-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "warm-grade.cube");
        File.WriteAllText(
            path,
            string.Join('\n', "LUT_1D_SIZE 2", "0 0 0", "1 1 1"));

        try
        {
            //Act
            CubeLut cube = CubeLutFile.ReadFile(path);

            //Assert
            cube.Name.Should().Be("warm-grade");
            cube.Lut1D.Size.Should().Be(2);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void a_title_with_a_comment_after_it_reads_as_the_title_alone()
    {
        //Arrange - the shape found in the wild: a quoted title, then a '#' note on the same line
        string text = string.Join(
            '\n',
            "TITLE \"1D Identity Cube LUT\" # comment here",
            "LUT_1D_SIZE 2",
            "0 0 0",
            "1 1 1");

        //Act
        CubeLut cube = CubeLutFile.Parse(text, "fallback");

        //Assert
        cube.Title.Should().Be("1D Identity Cube LUT");
        cube.Name.Should().Be("1D Identity Cube LUT");
    }

    [Fact]
    public void an_unquoted_title_with_a_comment_after_it_reads_as_the_title_alone()
    {
        //Arrange
        string text = string.Join('\n', "TITLE example # and a note", "LUT_3D_SIZE 2", Identity2());

        //Act
        CubeLut cube = CubeLutFile.Parse(text, null);

        //Assert
        cube.Title.Should().Be("example");
    }

    [Fact]
    public void a_comment_part_way_along_a_keyword_or_a_row_is_ignored()
    {
        //Arrange
        string text = string.Join(
            '\n',
            "LUT_3D_SIZE 2 # two nodes",
            "DOMAIN_MIN 0 0 0   # the usual",
            "0 0 0",
            "1 0 0 # red",
            "0 1 0",
            "1 1 0",
            "0 0 1",
            "1 0 1",
            "0 1 1",
            "1 1 1");

        //Act
        CubeLut cube = CubeLutFile.Parse(text, null);

        //Assert
        cube.Lut3D.Size.Should().Be(2);
        cube.Lut3D.HasDefaultDomain.Should().BeTrue();
    }

    [Fact]
    public void carriage_returns_and_a_missing_last_newline_are_both_ordinary()
    {
        //Arrange - CRLF throughout, and the last row ends at end of file
        string text = string.Join(
            "\r\n",
            "# a carriage-return file",
            "LUT_3D_SIZE 2",
            string.Empty,
            "0 0 0", "1 0 0", "0 1 0", "1 1 0", "0 0 1", "1 0 1", "0 1 1", "1 1 1");

        //Act
        CubeLut cube = CubeLutFile.Parse(text, null);

        //Assert
        cube.Lut3D.Size.Should().Be(2);
        cube.Lut3D.Values[21].Should().Be(1f);
    }

    [Fact]
    public void a_combined_shaper_and_table_is_read_as_both()
    {
        //Arrange - a 1-D shaper declared first, then the 3-D table it feeds
        string text = string.Join(
            '\n',
            "# a shaper and the table it feeds",
            "LUT_1D_SIZE 2",
            "LUT_1D_INPUT_RANGE 0.25 0.75",
            "LUT_3D_SIZE 2",
            "LUT_3D_INPUT_RANGE 0.0 2.0",
            "0 0 0",
            "1 1 1",
            Identity2());

        //Act
        CubeLut cube = CubeLutFile.Parse(text, null);

        //Assert
        cube.IsCombined.Should().BeTrue();
        cube.Lut1D.Size.Should().Be(2);
        cube.Lut1D.DomainMinimum[0].Should().BeApproximately(0.25f, 1e-6f);
        cube.Lut1D.DomainMaximum[0].Should().BeApproximately(0.75f, 1e-6f);
        cube.Lut3D.Size.Should().Be(2);
        cube.Lut3D.DomainMaximum[0].Should().Be(2f);
    }

    [Fact]
    public void a_combined_file_whose_row_count_matches_neither_half_is_refused()
    {
        //Arrange
        string text = string.Join('\n', "LUT_1D_SIZE 2", "LUT_3D_SIZE 2", "0 0 0", "1 1 1");

        //Act
        Action parse = () => CubeLutFile.Parse(text, null);

        //Assert
        parse.Should().Throw<InvalidDataException>().WithMessage("*a shaper and the table it feeds*");
    }

    [Fact]
    public void a_size_no_table_could_have_is_refused_before_anything_is_counted()
    {
        //Arrange - 2000 cubed times three overflows a 32-bit count, which used to go unnoticed
        string huge = string.Join('\n', "LUT_3D_SIZE 2000", "0 0 0");
        string tiny = string.Join('\n', "LUT_3D_SIZE 1", "0 0 0");

        //Act
        Action tooLarge = () => CubeLutFile.Parse(huge, null);
        Action tooSmall = () => CubeLutFile.Parse(tiny, null);

        //Assert
        tooLarge.Should().Throw<InvalidDataException>().WithMessage("*accepts 2 to 129*");
        tooSmall.Should().Throw<InvalidDataException>().WithMessage("*accepts 2 to 129*");
    }

    [Fact]
    public void a_row_that_is_not_a_number_names_its_line_and_what_it_holds()
    {
        //Arrange
        string text = string.Join('\n', "LUT_3D_SIZE 2", "0 0 0", "1 0 zero", "0 1 0");

        //Act
        Action parse = () => CubeLutFile.Parse(text, null);

        //Assert
        parse.Should().Throw<InvalidDataException>().WithMessage("*Line 3*zero*finite number*");
    }

    [Fact]
    public void a_row_holding_not_a_number_or_infinity_never_reaches_a_table()
    {
        //Arrange
        string notANumber = string.Join('\n', "LUT_3D_SIZE 2", "NaN NaN NaN", "1 0 0");
        string endless = string.Join('\n', "LUT_1D_SIZE 2", "0 0 0", "Infinity 1 1");
        string negative = string.Join('\n', "LUT_1D_SIZE 2", "0 0 0", "-Infinity 1 1");

        //Act
        Action first = () => CubeLutFile.Parse(notANumber, null);
        Action second = () => CubeLutFile.Parse(endless, null);
        Action third = () => CubeLutFile.Parse(negative, null);

        //Assert
        first.Should().Throw<InvalidDataException>().WithMessage("*finite number*");
        second.Should().Throw<InvalidDataException>().WithMessage("*finite number*");
        third.Should().Throw<InvalidDataException>().WithMessage("*finite number*");
    }

    [Fact]
    public void a_domain_that_is_not_a_finite_number_is_refused()
    {
        //Arrange
        string text = string.Join(
            '\n',
            "LUT_3D_SIZE 2",
            "DOMAIN_MAX NaN NaN NaN",
            Identity2());

        //Act
        Action parse = () => CubeLutFile.Parse(text, null);

        //Assert
        parse.Should().Throw<InvalidDataException>().WithMessage("*finite number*");
    }

    [Fact]
    public void a_word_that_merely_begins_with_a_keyword_is_not_that_keyword()
    {
        //Arrange - TITLED is not TITLE, and there is no row it could be either
        string text = string.Join('\n', "TITLED nonsense", "LUT_3D_SIZE 2", Identity2());

        //Act
        Action parse = () => CubeLutFile.Parse(text, null);

        //Assert
        parse.Should().Throw<InvalidDataException>().WithMessage("*Line 1*3 numbers*");
    }

    [Fact]
    public void an_input_range_keyword_states_the_domain_just_as_the_domain_keywords_do()
    {
        //Arrange
        string text = string.Join('\n', "LUT_3D_SIZE 2", "LUT_3D_INPUT_RANGE -1 3", Identity2());

        //Act
        CubeLut cube = CubeLutFile.Parse(text, null);

        //Assert
        cube.Lut3D.DomainMinimum[2].Should().Be(-1f);
        cube.Lut3D.DomainMaximum[2].Should().Be(3f);
    }

    [Fact]
    public void the_same_table_reads_to_the_same_numbers_whatever_its_line_endings()
    {
        //Arrange - one generated 33-node identity, once with LF and once with CRLF, extra comments and a title
        string lineFeed = GeneratedCube(33, "Identity 33", null, (r, g, b) => (r, g, b));
        string carriageReturn = "# a CRLF variant\n# with comment lines\n"
            + GeneratedCube(33, "CRLF variant", null, (r, g, b) => (r, g, b));
        carriageReturn = carriageReturn.Replace("\n", "\r\n");

        //Act
        CubeLut first = CubeLutFile.Parse(lineFeed, null);
        CubeLut second = CubeLutFile.Parse(carriageReturn, null);

        //Assert
        second.Lut3D.Size.Should().Be(first.Lut3D.Size);
        second.Lut3D.Values.ToArray().Should().Equal(first.Lut3D.Values.ToArray());
    }

    [Fact]
    public void a_table_with_a_declared_domain_is_applied_over_that_domain()
    {
        //Arrange - a generated table declaring -0.5 to 1.5 that clamps that range into 0..1
        string text = GeneratedCube(
            33,
            "domain test",
            new[] { "DOMAIN_MIN -0.5 -0.5 -0.5", "DOMAIN_MAX 1.5 1.5 1.5" },
            (r, g, b) => (Math.Clamp(-0.5f + (2f * r), 0f, 1f), Math.Clamp(-0.5f + (2f * g), 0f, 1f), Math.Clamp(-0.5f + (2f * b), 0f, 1f)));

        //Act
        CubeLut cube = CubeLutFile.Parse(text, null);

        //Assert
        cube.Lut3D.HasDefaultDomain.Should().BeFalse();
        cube.Lut3D.DomainMinimum[0].Should().BeApproximately(-0.5f, 1e-6f);
        cube.Lut3D.DomainMaximum[0].Should().BeApproximately(1.5f, 1e-6f);

        cube.Lut3D.Sample(0f, 0f, 0f, out float red, out float green, out float blue);
        red.Should().BeApproximately(0f, 1e-5f);
        green.Should().BeApproximately(0f, 1e-5f);
        blue.Should().BeApproximately(0f, 1e-5f);

        cube.Lut3D.Sample(1f, 1f, 1f, out red, out green, out blue);
        red.Should().BeApproximately(1f, 1e-5f);
        green.Should().BeApproximately(1f, 1e-5f);
        blue.Should().BeApproximately(1f, 1e-5f);

        cube.Lut3D.Sample(0.5f, 0.5f, 0.5f, out red, out _, out _);
        red.Should().BeApproximately(0.5f, 1e-5f);
    }

    [Fact]
    public void a_combined_shaper_and_table_is_written_and_read_back_exactly()
    {
        //Arrange - a shaper over 0 to 8 feeding a table over 0 to 1
        float[] curve = new float[17];
        for (int i = 0; i < curve.Length; i++)
        {
            curve[i] = MathF.Sqrt(i / 16f);
        }

        Lut1D shaper = new(curve, curve, curve, null, new[] { 8f, 8f, 8f });
        Lut3D table = Lut3DTests.Invert(5);
        CubeLut cube = new(shaper, table, "shaped invert", "shaped invert");

        //Act
        string text = CubeLutFile.ToText(cube);
        CubeLut read = CubeLutFile.Parse(text, null);

        //Assert
        text.Should().Contain("LUT_1D_SIZE 17");
        text.Should().Contain("LUT_1D_INPUT_RANGE 0.0 8.0");
        text.Should().Contain("LUT_3D_SIZE 5");
        text.Should().NotContain("LUT_3D_INPUT_RANGE");
        text.IndexOf("LUT_1D_SIZE", StringComparison.Ordinal).Should().BeLessThan(text.IndexOf("LUT_3D_SIZE", StringComparison.Ordinal));
        read.IsCombined.Should().BeTrue();
        read.Title.Should().Be("shaped invert");
        read.Lut1D.Red.ToArray().Should().Equal(curve);
        read.Lut1D.DomainMaximum[1].Should().Be(8f);
        read.Lut3D.Values.ToArray().Should().Equal(table.Values.ToArray());
    }

    [Fact]
    public void a_combined_table_written_to_a_stream_matches_its_text()
    {
        //Arrange
        Lut1D shaper = Lut1D.CreateIdentity(4);
        CubeLut cube = new(shaper, Lut3D.CreateIdentity(2), null, "pair");
        using MemoryStream stream = new();

        //Act
        CubeLutFile.Write(cube, stream);

        //Assert
        Encoding.UTF8.GetString(stream.ToArray()).Should().Be(CubeLutFile.ToText(cube));
    }

    [Fact]
    public void a_combined_table_whose_domain_differs_between_channels_is_refused()
    {
        //Arrange
        float[] curve = { 0f, 1f };
        Lut1D shaper = new(curve, curve, curve, null, new[] { 1f, 2f, 1f });
        CubeLut cube = new(shaper, Lut3D.CreateIdentity(2), null, "uneven");

        //Act
        Action write = () => CubeLutFile.ToText(cube);

        //Assert
        write.Should().Throw<ArgumentException>().WithMessage("*same on all three channels*");
    }

    [Fact]
    public void a_single_table_written_as_a_cube_lut_is_the_same_text_as_the_table_written_alone()
    {
        //Arrange
        Lut3D table = Lut3DTests.Invert(3);
        CubeLut cube = new(table, "inv", "inv");

        //Act
        string text = CubeLutFile.ToText(cube);

        //Assert
        text.Should().Be(CubeLutFile.ToText(table, "inv"));
    }

    private static string GeneratedCube(int size, string title, string[] header, Func<float, float, float, (float R, float G, float B)> map)
    {
        StringBuilder builder = new();
        builder.Append("# generated in code by the test\n");
        if (title != null)
        {
            builder.Append("TITLE \"").Append(title).Append("\"\n");
        }

        builder.Append("LUT_3D_SIZE ").Append(size.ToString(CultureInfo.InvariantCulture)).Append('\n');
        foreach (string line in header ?? Array.Empty<string>())
        {
            builder.Append(line).Append('\n');
        }

        float last = size - 1;
        for (int b = 0; b < size; b++)
        {
            for (int g = 0; g < size; g++)
            {
                for (int r = 0; r < size; r++)
                {
                    (float R, float G, float B) v = map(r / last, g / last, b / last);
                    builder.Append(CubeLutFile.Format(v.R)).Append(' ').Append(CubeLutFile.Format(v.G)).Append(' ').Append(CubeLutFile.Format(v.B)).Append('\n');
                }
            }
        }

        return builder.ToString();
    }

    private static string Identity2() =>
        string.Join('\n', "0 0 0", "1 0 0", "0 1 0", "1 1 0", "0 0 1", "1 0 1", "0 1 1", "1 1 1");

    [Fact]
    public void a_written_table_states_its_size_first_and_its_rows_red_fastest()
    {
        //Arrange
        Lut3D lut = Lut3D.CreateIdentity(2);

        //Act
        string text = CubeLutFile.ToText(lut, "two nodes");

        //Assert
        string[] lines = text.Split('\n');
        lines[0].Should().Be(CubeLutFile.GeneratorComment);
        lines[1].Should().Be("TITLE \"two nodes\"");
        lines[2].Should().Be("LUT_3D_SIZE 2");
        lines[3].Should().Be(string.Empty);
        lines[4].Should().Be("0.0 0.0 0.0");
        lines[5].Should().Be("1.0 0.0 0.0");
        lines[6].Should().Be("0.0 1.0 0.0");
        lines[11].Should().Be("1.0 1.0 1.0");
    }

    [Fact]
    public void a_written_file_uses_line_feeds_and_never_carriage_returns()
    {
        //Arrange
        Lut3D lut = Lut3D.CreateIdentity(3);

        //Act
        string text = CubeLutFile.ToText(lut, null);

        //Assert
        text.Should().NotContain("\r");
        text.Should().Contain("\n");
    }

    [Fact]
    public void the_default_domain_is_left_unstated_and_any_other_is_stated()
    {
        //Arrange
        Lut3D plain = Lut3D.CreateIdentity(2);
        Lut3D wide = new Lut3D(
            2,
            Lut3D.CreateIdentity(2).Values.ToArray(),
            new[] { -0.5f, -0.5f, -0.5f },
            new[] { 1.5f, 1.5f, 1.5f });

        //Act
        string plainText = CubeLutFile.ToText(plain, null);
        string wideText = CubeLutFile.ToText(wide, null);

        //Assert
        plainText.Should().NotContain("DOMAIN_MIN");
        plainText.Should().NotContain("DOMAIN_MAX");
        wideText.Should().Contain("DOMAIN_MIN -0.5 -0.5 -0.5");
        wideText.Should().Contain("DOMAIN_MAX 1.5 1.5 1.5");
    }

    [Fact]
    public void no_number_is_ever_written_in_exponent_notation()
    {
        //Arrange - values chosen so that the runtime's own shortest form IS an exponent
        float[] values = new float[2 * 2 * 2 * 3];
        values[0] = 1.2e-9f;
        values[1] = 3.4e-30f;
        values[2] = -5.6e-12f;
        values[3] = 7.8e12f;
        Lut3D lut = new Lut3D(2, values);

        //Act
        string text = CubeLutFile.ToText(lut, null);

        //Assert - the keyword lines carry an E of their own, so only the DATA rows are examined
        foreach (string line in text.Split('\n'))
        {
            if (line.Length == 0 || line[0] == '#' || char.IsLetter(line[0])) continue;

            line.Should().NotContain("E");
            line.Should().NotContain("e");
        }

        text.Should().Contain("0.0000000012");
        text.Should().Contain("7800000000000.0");
    }

    [Fact]
    public void every_number_the_writer_emits_reads_back_as_the_very_same_number()
    {
        //Arrange - awkward values: a third, a denormal-ish tiny, a big one, and the plain ones
        float[] awkward =
        {
            0f, 1f, 0.5f, 1f / 3f, 2f / 3f, 0.1f, 0.30000001f, -0.25f, 1.0000001f,
            1.2e-9f, 3.4e-30f, 7.8e12f, float.Epsilon, -float.Epsilon, 1.401e-45f,
        };

        //Act & Assert
        foreach (float value in awkward)
        {
            string text = CubeLutFile.Format(value);

            text.Should().NotContain("E");
            float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture).Should().Be(value);
        }
    }

    [Fact]
    public void a_table_read_written_and_read_again_holds_exactly_the_numbers_it_started_with()
    {
        //Arrange - six decimals, seventeen decimals and a bare integer all in one file
        string original = string.Join(
            '\n',
            "TITLE \"round trip\"",
            "LUT_3D_SIZE 2",
            "0 0 0",
            "1 0 0",
            "0.333333 0.6666666666666666 0.123456789",
            "1.0 0.0000001 0.9999999",
            "0.000012345 0.5 0.25",
            "1 0 1",
            "0.1 0.2 0.3",
            "1 1 1");

        CubeLut first = CubeLutFile.Parse(original, "first");

        //Act
        CubeLut second = CubeLutFile.Parse(CubeLutFile.ToText(first.Lut3D, first.Title), "second");

        //Assert
        second.Title.Should().Be("round trip");
        second.Lut3D.Values.ToArray().Should().Equal(first.Lut3D.Values.ToArray());
    }

    [Fact]
    public void curves_read_written_and_read_again_hold_exactly_what_they_started_with()
    {
        //Arrange
        string original = string.Join(
            '\n',
            "LUT_1D_SIZE 4",
            "DOMAIN_MIN 0 0 0",
            "DOMAIN_MAX 2 2 2",
            "0 0 0",
            "0.3333 0.3333 0.3333",
            "0.6667 0.6667 0.6667",
            "1 1 1");

        CubeLut first = CubeLutFile.Parse(original, "curves");

        //Act
        CubeLut second = CubeLutFile.Parse(CubeLutFile.ToText(first.Lut1D, "curves"), "again");

        //Assert
        second.Lut1D.Size.Should().Be(4);
        second.Lut1D.Red.ToArray().Should().Equal(first.Lut1D.Red.ToArray());
        second.Lut1D.DomainMaximum[0].Should().Be(2f);
    }

    [Fact]
    public void the_numbers_are_written_the_same_way_whatever_the_thread_culture_is()
    {
        //Arrange - a culture whose decimal separator is a comma would ruin the file
        CultureInfo original = Thread.CurrentThread.CurrentCulture;
        Lut3D lut = new Lut3D(2, Halves());

        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");

            //Act
            string text = CubeLutFile.ToText(lut, "kultur");

            //Assert
            text.Should().Contain("0.5 0.5 0.5");
            text.Should().NotContain(",");
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = original;
        }
    }

    [Fact]
    public void a_title_is_cleaned_of_the_characters_the_format_cannot_carry()
    {
        //Arrange
        Lut3D lut = Lut3D.CreateIdentity(2);

        //Act
        string quoted = CubeLutFile.ToText(lut, "a \"quoted\" name");
        string broken = CubeLutFile.ToText(lut, "two\nlines");
        string blank = CubeLutFile.ToText(lut, "   ");

        //Assert
        quoted.Should().Contain("TITLE \"a quoted name\"");
        broken.Should().Contain("TITLE \"two lines\"");
        blank.Should().NotContain("TITLE");

        CubeLutFile.Parse(quoted, null).Title.Should().Be("a quoted name");
    }

    [Fact]
    public void a_table_written_to_a_file_is_the_same_bytes_as_one_written_to_text()
    {
        //Arrange
        Lut3D lut = Lut3D.CreateIdentity(3);
        string directory = Path.Combine(Path.GetTempPath(), "codebrix-cube-writer-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "identity.cube");

        try
        {
            //Act
            CubeLutFile.Write(lut, path, "identity three");
            string fromFile = File.ReadAllText(path);

            //Assert
            fromFile.Should().Be(CubeLutFile.ToText(lut, "identity three"));
            File.ReadAllBytes(path)[0].Should().Be((byte)'#');
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void a_table_written_to_a_stream_leaves_the_stream_open_and_flushed()
    {
        //Arrange
        Lut3D lut = Lut3D.CreateIdentity(2);
        using MemoryStream stream = new MemoryStream();

        //Act
        CubeLutFile.Write(lut, stream, "streamed");
        stream.Position = 0;
        CubeLut read = CubeLutFile.Read(stream, "streamed");

        //Assert
        stream.CanRead.Should().BeTrue();
        read.Lut3D.Size.Should().Be(2);
        read.Title.Should().Be("streamed");
    }

    [Fact]
    public void a_number_that_is_not_finite_is_refused_rather_than_written()
    {
        //Act
        Action notANumber = () => CubeLutFile.Format(float.NaN);
        Action endless = () => CubeLutFile.Format(float.PositiveInfinity);

        //Assert
        notANumber.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*finite*");
        endless.Should().Throw<ArgumentOutOfRangeException>().WithMessage("*finite*");
    }

    private static float[] Halves()
    {
        float[] values = new float[2 * 2 * 2 * 3];
        for (int index = 0; index < values.Length; index++) values[index] = 0.5f;
        return values;
    }
}
