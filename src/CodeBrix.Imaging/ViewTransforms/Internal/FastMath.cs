using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace CodeBrix.Imaging.ViewTransforms.Internal;

/// <summary>
/// Polynomial log2 / exp2 / pow and the sRGB transfer function, each in a scalar and a
/// <see cref="Vector{T}"/> form. The two forms perform the same IEEE single-precision operations
/// in the same order (no fused multiply-add, comparisons through explicit selects), so they give
/// bit-identical results.
/// </summary>
internal static class FastMath
{
    // 2 / ln(2): log2(m) = (2 / ln 2) * atanh(t), t = (m - 1) / (m + 1).
    private const float TwoOverLn2 = 2.8853900817779268f;
    private const float Sqrt2 = 1.41421356f;
    private const float Ln2 = 0.693147180559945f;

    // Coefficients of the atanh series t + t^3/3 + t^5/5 + t^7/7 + t^9/9.
    private const float A3 = 1f / 3f;
    private const float A5 = 1f / 5f;
    private const float A7 = 1f / 7f;
    private const float A9 = 1f / 9f;

    // Taylor coefficients of e^z, z = f ln 2, |f| <= 0.5.
    private const float E2 = 1f / 2f;
    private const float E3 = 1f / 6f;
    private const float E4 = 1f / 24f;
    private const float E5 = 1f / 120f;
    private const float E6 = 1f / 720f;
    private const float E7 = 1f / 5040f;

    /// <summary>Smallest input treated as non-zero by <see cref="Pow(float, float)"/>.</summary>
    public const float PowFloor = 1e-30f;

    /// <summary>log2(x) for finite, normal, positive x.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Log2(float x)
    {
        int bits = BitConverter.SingleToInt32Bits(x);
        int e = ((bits >> 23) & 0xFF) - 127;
        float m = BitConverter.Int32BitsToSingle((bits & 0x007FFFFF) | 0x3F800000);
        bool big = m > Sqrt2;
        float mh = m * 0.5f;
        m = big ? mh : m;
        float ef = big ? (float)(e + 1) : (float)e;
        float t = (m - 1f) / (m + 1f);
        float t2 = t * t;
        float p = A9;
        p = (p * t2) + A7;
        p = (p * t2) + A5;
        p = (p * t2) + A3;
        p = (p * t2) + 1f;
        float tp = t * p;
        return ef + (tp * TwoOverLn2);
    }

    /// <summary>log2(x) for finite, normal, positive lanes.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<float> Log2(Vector<float> x)
    {
        Vector<int> bits = Vector.AsVectorInt32(x);
        Vector<int> e = (Vector.ShiftRightArithmetic(bits, 23) & new Vector<int>(0xFF)) - new Vector<int>(127);
        Vector<float> m = Vector.AsVectorSingle((bits & new Vector<int>(0x007FFFFF)) | new Vector<int>(0x3F800000));
        Vector<int> big = Vector.GreaterThan(m, new Vector<float>(Sqrt2));
        Vector<float> mh = m * new Vector<float>(0.5f);
        m = Vector.ConditionalSelect(big, mh, m);
        Vector<float> ef = Vector.ConvertToSingle(e - big); // big lanes are -1, so this adds one
        Vector<float> one = Vector<float>.One;
        Vector<float> t = (m - one) / (m + one);
        Vector<float> t2 = t * t;
        Vector<float> p = new(A9);
        p = (p * t2) + new Vector<float>(A7);
        p = (p * t2) + new Vector<float>(A5);
        p = (p * t2) + new Vector<float>(A3);
        p = (p * t2) + one;
        Vector<float> tp = t * p;
        return ef + (tp * new Vector<float>(TwoOverLn2));
    }

    /// <summary>2^y, with y clamped to [-125, 125].</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Exp2(float y)
    {
        y = y > -125f ? y : -125f;
        y = y < 125f ? y : 125f;
        float k = MathF.Floor(y + 0.5f);
        float f = y - k;
        float z = f * Ln2;
        float p = E7;
        p = (p * z) + E6;
        p = (p * z) + E5;
        p = (p * z) + E4;
        p = (p * z) + E3;
        p = (p * z) + E2;
        p = (p * z) + 1f;
        p = (p * z) + 1f;
        float scale = BitConverter.Int32BitsToSingle(((int)k + 127) << 23);
        return p * scale;
    }

    /// <summary>2^y per lane, with y clamped to [-125, 125].</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<float> Exp2(Vector<float> y)
    {
        Vector<float> lo = new(-125f);
        Vector<float> hi = new(125f);
        y = Vector.ConditionalSelect(Vector.GreaterThan(y, lo), y, lo);
        y = Vector.ConditionalSelect(Vector.LessThan(y, hi), y, hi);
        Vector<float> k = Vector.Floor(y + new Vector<float>(0.5f));
        Vector<float> f = y - k;
        Vector<float> z = f * new Vector<float>(Ln2);
        Vector<float> one = Vector<float>.One;
        Vector<float> p = new(E7);
        p = (p * z) + new Vector<float>(E6);
        p = (p * z) + new Vector<float>(E5);
        p = (p * z) + new Vector<float>(E4);
        p = (p * z) + new Vector<float>(E3);
        p = (p * z) + new Vector<float>(E2);
        p = (p * z) + one;
        p = (p * z) + one;
        Vector<float> scale = Vector.AsVectorSingle(Vector.ShiftLeft(Vector.ConvertToInt32(k) + new Vector<int>(127), 23));
        return p * scale;
    }

    /// <summary>x^p for x &gt;= 0; inputs below <see cref="PowFloor"/> give 0.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Pow(float x, float p)
    {
        if (!(x > PowFloor))
        {
            return 0f;
        }

        float l = Log2(x);
        return Exp2(p * l);
    }

    /// <summary>x^p per lane for x &gt;= 0; lanes below <see cref="PowFloor"/> give 0.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<float> Pow(Vector<float> x, Vector<float> p)
    {
        Vector<int> live = Vector.GreaterThan(x, new Vector<float>(PowFloor));
        Vector<float> safe = Vector.ConditionalSelect(live, x, Vector<float>.One);
        Vector<float> l = Log2(safe);
        Vector<float> r = Exp2(p * l);
        return Vector.ConditionalSelect(live, r, Vector<float>.Zero);
    }

    /// <summary>The piecewise sRGB opto-electronic transfer function (IEC 61966-2-1) for v in [0, 1].</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float SrgbEncode(float v)
    {
        if (v <= 0.0031308f)
        {
            return v * 12.92f;
        }

        float p = Pow(v, 1f / 2.4f);
        return (p * 1.055f) - 0.055f;
    }

    /// <summary>The piecewise sRGB opto-electronic transfer function per lane, for lanes in [0, 1].</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<float> SrgbEncode(Vector<float> v)
    {
        Vector<int> linear = Vector.LessThanOrEqual(v, new Vector<float>(0.0031308f));
        Vector<float> a = v * new Vector<float>(12.92f);
        Vector<float> p = Pow(v, new Vector<float>(1f / 2.4f));
        Vector<float> b = (p * new Vector<float>(1.055f)) - new Vector<float>(0.055f);
        return Vector.ConditionalSelect(linear, a, b);
    }

    /// <summary>The inverse of <see cref="SrgbEncode(float)"/> in double precision (reference and table use).</summary>
    public static double SrgbDecode(double e)
        => e <= 0.04045 ? e / 12.92 : Math.Pow((e + 0.055) / 1.055, 2.4);

    /// <summary>Lane-wise maximum with a select, matching the scalar <c>a &gt; b ? a : b</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<float> Max(Vector<float> a, Vector<float> b) => Vector.ConditionalSelect(Vector.GreaterThan(a, b), a, b);

    /// <summary>Lane-wise minimum with a select, matching the scalar <c>a &lt; b ? a : b</c>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector<float> Min(Vector<float> a, Vector<float> b) => Vector.ConditionalSelect(Vector.LessThan(a, b), a, b);
}
