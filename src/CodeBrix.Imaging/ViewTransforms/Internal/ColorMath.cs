using System;

namespace CodeBrix.Imaging.ViewTransforms.Internal;

/// <summary>
/// A row-major 3x3 matrix in double precision, used to derive the colour matrices of the
/// view transforms at run time.
/// </summary>
internal readonly struct Matrix3
{
    public readonly double M00, M01, M02, M10, M11, M12, M20, M21, M22;

    public Matrix3(double m00, double m01, double m02, double m10, double m11, double m12, double m20, double m21, double m22)
    {
        this.M00 = m00; this.M01 = m01; this.M02 = m02;
        this.M10 = m10; this.M11 = m11; this.M12 = m12;
        this.M20 = m20; this.M21 = m21; this.M22 = m22;
    }

    public static Matrix3 Identity => new(1, 0, 0, 0, 1, 0, 0, 0, 1);

    public static Matrix3 FromColumns(in Vector3d c0, in Vector3d c1, in Vector3d c2)
        => new(c0.X, c1.X, c2.X, c0.Y, c1.Y, c2.Y, c0.Z, c1.Z, c2.Z);

    public static Matrix3 operator *(in Matrix3 a, in Matrix3 b) => new(
        (a.M00 * b.M00) + (a.M01 * b.M10) + (a.M02 * b.M20),
        (a.M00 * b.M01) + (a.M01 * b.M11) + (a.M02 * b.M21),
        (a.M00 * b.M02) + (a.M01 * b.M12) + (a.M02 * b.M22),
        (a.M10 * b.M00) + (a.M11 * b.M10) + (a.M12 * b.M20),
        (a.M10 * b.M01) + (a.M11 * b.M11) + (a.M12 * b.M21),
        (a.M10 * b.M02) + (a.M11 * b.M12) + (a.M12 * b.M22),
        (a.M20 * b.M00) + (a.M21 * b.M10) + (a.M22 * b.M20),
        (a.M20 * b.M01) + (a.M21 * b.M11) + (a.M22 * b.M21),
        (a.M20 * b.M02) + (a.M21 * b.M12) + (a.M22 * b.M22));

    public Vector3d Transform(in Vector3d v) => new(
        (this.M00 * v.X) + (this.M01 * v.Y) + (this.M02 * v.Z),
        (this.M10 * v.X) + (this.M11 * v.Y) + (this.M12 * v.Z),
        (this.M20 * v.X) + (this.M21 * v.Y) + (this.M22 * v.Z));

    /// <summary>The nine values, row by row, in single precision.</summary>
    public float[] ToRowMajorFloats()
        => new[] { (float)this.M00, (float)this.M01, (float)this.M02, (float)this.M10, (float)this.M11, (float)this.M12, (float)this.M20, (float)this.M21, (float)this.M22 };

    public Matrix3 Invert()
    {
        double c00 = (this.M11 * this.M22) - (this.M12 * this.M21);
        double c01 = (this.M12 * this.M20) - (this.M10 * this.M22);
        double c02 = (this.M10 * this.M21) - (this.M11 * this.M20);
        double det = (this.M00 * c00) + (this.M01 * c01) + (this.M02 * c02);
        if (Math.Abs(det) < 1e-300 || !double.IsFinite(det))
        {
            throw new ArgumentException("The colour matrix is singular; check the primaries, inset and outset parameters.");
        }

        double inv = 1.0 / det;
        return new Matrix3(
            c00 * inv,
            ((this.M02 * this.M21) - (this.M01 * this.M22)) * inv,
            ((this.M01 * this.M12) - (this.M02 * this.M11)) * inv,
            c01 * inv,
            ((this.M00 * this.M22) - (this.M02 * this.M20)) * inv,
            ((this.M02 * this.M10) - (this.M00 * this.M12)) * inv,
            c02 * inv,
            ((this.M01 * this.M20) - (this.M00 * this.M21)) * inv,
            ((this.M00 * this.M11) - (this.M01 * this.M10)) * inv);
    }
}

/// <summary>A double-precision 3-vector.</summary>
internal readonly struct Vector3d
{
    public readonly double X, Y, Z;

    public Vector3d(double x, double y, double z)
    {
        this.X = x; this.Y = y; this.Z = z;
    }
}

/// <summary>A CIE 1931 xy chromaticity.</summary>
internal readonly struct Chromaticity
{
    public readonly double X, Y;

    public Chromaticity(double x, double y)
    {
        this.X = x; this.Y = y;
    }

    public Vector3d ToXyz() => new(this.X / this.Y, 1.0, (1.0 - this.X - this.Y) / this.Y);
}

/// <summary>The red, green and blue primaries plus white point of an RGB colour space.</summary>
internal readonly struct RgbPrimaries
{
    public readonly Chromaticity Red, Green, Blue, White;

    public RgbPrimaries(Chromaticity red, Chromaticity green, Chromaticity blue, Chromaticity white)
    {
        this.Red = red; this.Green = green; this.Blue = blue; this.White = white;
    }

    /// <summary>CIE standard illuminant D65 as used by the ITU-R and Display P3 specifications.</summary>
    public static Chromaticity D65 => new(0.3127, 0.3290);

    /// <summary>ITU-R BT.709 (sRGB) primaries.</summary>
    public static RgbPrimaries Rec709 => new(new(0.640, 0.330), new(0.300, 0.600), new(0.150, 0.060), D65);

    /// <summary>ITU-R BT.2020 primaries.</summary>
    public static RgbPrimaries Rec2020 => new(new(0.708, 0.292), new(0.170, 0.797), new(0.131, 0.046), D65);

    /// <summary>Display P3 primaries (DCI-P3 primaries with a D65 white).</summary>
    public static RgbPrimaries DisplayP3 => new(new(0.680, 0.320), new(0.265, 0.690), new(0.150, 0.060), D65);
}

/// <summary>Derives colour matrices from primaries, so no matrix values are hard-coded.</summary>
internal static class ColorMath
{
    /// <summary>The RGB to CIE XYZ matrix of a colour space, normalised so RGB (1,1,1) maps to the white point with Y = 1.</summary>
    public static Matrix3 RgbToXyz(in RgbPrimaries p)
    {
        Matrix3 m = Matrix3.FromColumns(p.Red.ToXyz(), p.Green.ToXyz(), p.Blue.ToXyz());
        Vector3d s = m.Invert().Transform(p.White.ToXyz());
        return new Matrix3(
            m.M00 * s.X, m.M01 * s.Y, m.M02 * s.Z,
            m.M10 * s.X, m.M11 * s.Y, m.M12 * s.Z,
            m.M20 * s.X, m.M21 * s.Y, m.M22 * s.Z);
    }

    /// <summary>The linear RGB conversion matrix from one colour space to another (same white point).</summary>
    public static Matrix3 Conversion(in RgbPrimaries from, in RgbPrimaries to) => RgbToXyz(to).Invert() * RgbToXyz(from);

    /// <summary>
    /// Moves each primary toward the white point by <paramref name="amounts"/> (0 = unchanged, 1 = white)
    /// after rotating it about the white point by <paramref name="rotationsDegrees"/> (counter-clockwise in the
    /// CIE xy plane).
    /// </summary>
    public static RgbPrimaries MovePrimaries(in RgbPrimaries p, ReadOnlySpan<double> amounts, ReadOnlySpan<double> rotationsDegrees)
        => new(
            Move(p.Red, p.White, amounts[0], rotationsDegrees[0]),
            Move(p.Green, p.White, amounts[1], rotationsDegrees[1]),
            Move(p.Blue, p.White, amounts[2], rotationsDegrees[2]),
            p.White);

    /// <summary>
    /// The matrix that maps RGB values of <paramref name="working"/> to RGB values whose primaries have been
    /// pulled toward the achromatic axis (and rotated); white is preserved, so every row sums to one.
    /// Column j holds the working-space coordinates of the moved primary j.
    /// </summary>
    public static Matrix3 InsetMatrix(in RgbPrimaries working, ReadOnlySpan<double> amounts, ReadOnlySpan<double> rotationsDegrees)
        => RgbToXyz(working).Invert() * RgbToXyz(MovePrimaries(working, amounts, rotationsDegrees));

    private static Chromaticity Move(in Chromaticity primary, in Chromaticity white, double amount, double rotationDegrees)
    {
        double dx = primary.X - white.X;
        double dy = primary.Y - white.Y;
        double t = rotationDegrees * (Math.PI / 180.0);
        double c = Math.Cos(t);
        double s = Math.Sin(t);
        double rx = (c * dx) - (s * dy);
        double ry = (s * dx) + (c * dy);
        double k = 1.0 - amount;
        return new Chromaticity(white.X + (k * rx), white.Y + (k * ry));
    }
}
