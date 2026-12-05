using System.Collections.Generic;

namespace CodeBrix.Imaging.Fonts;

/// <summary>
/// A named instance of a variable font, as its <c>fvar</c> table defines it - for example "Bold" or
/// "Condensed Light" - with the axis values that make it.
/// </summary>
public sealed class FontNamedInstance
{
    internal FontNamedInstance(string name, string postScriptName, FontVariation[] coordinates)
    {
        Name = name;
        PostScriptName = postScriptName;
        Coordinates = coordinates;
    }

    /// <summary>Gets the instance's subfamily name from the font's <c>name</c> table, such as "Bold".</summary>
    public string Name { get; }

    /// <summary>Gets the instance's PostScript name, or null when the font gives none.</summary>
    public string PostScriptName { get; }

    /// <summary>
    /// Gets the axis values of the instance, one per axis in <see cref="Font.VariationAxes"/> order. Pass them to
    /// <see cref="Font(Font, IEnumerable{FontVariation})"/> to get the instance.
    /// </summary>
    public IReadOnlyList<FontVariation> Coordinates { get; }

    /// <summary>Returns the instance name.</summary>
    /// <returns>The subfamily name.</returns>
    public override string ToString() => Name;
}
