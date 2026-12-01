namespace CodeBrix.Imaging.ViewTransforms.Chains;

/// <summary>
/// The RGB primaries (all with a D65 white) between which <see cref="MatrixStage.Conversion"/> builds a linear
/// conversion matrix.
/// </summary>
public enum LinearPrimaries
{
    /// <summary>ITU-R BT.709 / sRGB primaries: the primaries of the scene-linear input of every view transform.</summary>
    Rec709 = 0,

    /// <summary>ITU-R BT.2020 primaries.</summary>
    Rec2020 = 1,

    /// <summary>Display P3 primaries (DCI-P3 primaries with a D65 white).</summary>
    DisplayP3 = 2,
}
