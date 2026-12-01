using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using CodeBrix.Imaging.ViewTransforms.Internal;

namespace CodeBrix.Imaging.ViewTransforms.Agx;

/// <summary>
/// The built-in, clean-room AgX view transform. Its matrices are derived from <see cref="AgxParameters"/> and its tone
/// curve is tabulated from the parametric curve when the transform is created; nothing is read from files and no
/// third-party LUT is involved. Instances are immutable and thread-safe.
/// </summary>
/// <remarks>
/// Rows are processed in blocks with <see cref="Vector{T}"/> SIMD when the hardware supports it, and with an
/// equivalent scalar path otherwise; both paths give bit-identical results.
/// </remarks>
public sealed class AgxColorTransform : IColorTransform
{
    /// <summary>Number of curve table intervals over the normalised log axis.</summary>
    internal const int TableSize = 4096;

    private const int Chunk = 64;
    private const float Floor = 1e-10f;
    private const float Epsilon = 1e-12f;
    private const float Half = 0.5f;
    private const float Third = 1f / 3f;
    private const float TwoThirds = 2f / 3f;
    private const float SinE = 0.866025403784439f;      // sqrt(3) / 2
    private const float InvSqrt3 = 0.577350269189626f;  // 1 / sqrt(3)
    private const float LumaR = 0.2126f;
    private const float LumaG = 0.7152f;
    private const float LumaB = 0.0722f;

    private readonly float a00, a01, a02, a10, a11, a12, a20, a21, a22;   // Rec.709 -> inset Rec.2020
    private readonly float b00, b01, b02, b10, b11, b12, b20, b21, b22;   // outset -> display primaries
    private readonly float logScale, logOffset;
    private readonly bool hasLook;
    private readonly float lookSlope, lookOffset, lookPower, lookSaturation;
    private readonly bool hasHueRestore;
    private readonly float hueKeep, hueRestore;
    private readonly float[] table;
    private readonly bool useVectors;

    /// <summary>Creates the transform from options.</summary>
    /// <param name="options">The options; <see langword="null"/> means defaults. Only the look, display and parameters are used.</param>
    /// <exception cref="ArgumentException">The parameters or look are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The display is neither sRGB nor Display P3.</exception>
    public AgxColorTransform(AgxOptions options)
        : this(options?.Parameters, options?.Look, options?.Display ?? DisplayEncoding.Srgb)
    {
    }

    /// <summary>Creates the transform.</summary>
    /// <param name="parameters">The parameters; <see langword="null"/> means <see cref="AgxParameters.Default"/>.</param>
    /// <param name="look">The look; <see langword="null"/> means <see cref="AgxLook.None"/>.</param>
    /// <param name="display">The display encoding: <see cref="DisplayEncoding.Srgb"/> or <see cref="DisplayEncoding.DisplayP3"/>.</param>
    /// <exception cref="ArgumentException">The parameters or look are invalid.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="display"/> is neither sRGB nor Display P3.</exception>
    public AgxColorTransform(AgxParameters parameters = null, AgxLook look = null, DisplayEncoding display = DisplayEncoding.Srgb)
        : this(parameters, look, display, forceScalar: false)
    {
    }

    internal AgxColorTransform(AgxParameters parameters, AgxLook look, DisplayEncoding display, bool forceScalar)
    {
        parameters ??= AgxParameters.Default;
        look ??= AgxLook.None;
        parameters.Validate();
        look.Validate();

        RgbPrimaries target = display switch
        {
            DisplayEncoding.Srgb => RgbPrimaries.Rec709,
            DisplayEncoding.DisplayP3 => RgbPrimaries.DisplayP3,
            _ => throw new ArgumentOutOfRangeException(nameof(display), display, "The built-in AgX transform encodes for sRGB or Display P3 only."),
        };

        this.Parameters = parameters;
        this.Look = look;
        this.OutputEncoding = display;
        this.useVectors = !forceScalar && Vector.IsHardwareAccelerated && Vector<float>.Count >= 4;

        RgbPrimaries working = RgbPrimaries.Rec2020;
        Matrix3 inset = ColorMath.InsetMatrix(
            working,
            new double[] { parameters.InsetRed, parameters.InsetGreen, parameters.InsetBlue },
            new double[] { parameters.InsetRotationRed, parameters.InsetRotationGreen, parameters.InsetRotationBlue });
        Matrix3 outset = ColorMath.InsetMatrix(
            working,
            new double[] { parameters.OutsetRed, parameters.OutsetGreen, parameters.OutsetBlue },
            new double[] { parameters.OutsetRotationRed, parameters.OutsetRotationGreen, parameters.OutsetRotationBlue }).Invert();
        Matrix3 m1 = inset * ColorMath.Conversion(RgbPrimaries.Rec709, working);
        Matrix3 m2 = ColorMath.Conversion(working, target) * outset;

        this.a00 = (float)m1.M00; this.a01 = (float)m1.M01; this.a02 = (float)m1.M02;
        this.a10 = (float)m1.M10; this.a11 = (float)m1.M11; this.a12 = (float)m1.M12;
        this.a20 = (float)m1.M20; this.a21 = (float)m1.M21; this.a22 = (float)m1.M22;
        this.b00 = (float)m2.M00; this.b01 = (float)m2.M01; this.b02 = (float)m2.M02;
        this.b10 = (float)m2.M10; this.b11 = (float)m2.M11; this.b12 = (float)m2.M12;
        this.b20 = (float)m2.M20; this.b21 = (float)m2.M21; this.b22 = (float)m2.M22;

        double range = (double)parameters.MaxExposure - parameters.MinExposure;
        this.logScale = (float)(1.0 / range);
        this.logOffset = (float)(-(Math.Log2(parameters.MiddleGrey) + parameters.MinExposure) / range);

        this.hasLook = !look.IsIdentity;
        this.lookSlope = look.Slope;
        this.lookOffset = look.Offset;
        this.lookPower = look.Power;
        this.lookSaturation = look.Saturation;

        this.hasHueRestore = parameters.HueRestoration > 0f;
        this.hueRestore = parameters.HueRestoration;
        this.hueKeep = 1f - parameters.HueRestoration;

        this.table = BuildCurveTable(parameters);
    }

    /// <summary>Gets the parameters the transform was built from.</summary>
    public AgxParameters Parameters { get; }

    /// <summary>Gets the look the transform applies.</summary>
    public AgxLook Look { get; }

    /// <inheritdoc/>
    public string ProviderId => ColorManagement.BuiltInAgxProviderId;

    /// <inheritdoc/>
    public string Name => $"AgX (CodeBrix built-in), {(this.OutputEncoding == DisplayEncoding.Srgb ? "sRGB" : "Display P3")}, look {this.Look.Name}";

    /// <inheritdoc/>
    public DisplayEncoding OutputEncoding { get; }

    /// <summary>Gets a value indicating whether this instance uses the SIMD path.</summary>
    internal bool UsesVectors => this.useVectors;

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The size or stride is invalid, or <paramref name="pixels"/> is too short.</exception>
    public void Apply(Span<float> pixels, int width, int height, int stride)
    {
        if (width < 0 || height < 0)
        {
            throw new ArgumentOutOfRangeException(width < 0 ? nameof(width) : nameof(height), "The block size cannot be negative.");
        }

        if (width == 0 || height == 0)
        {
            return;
        }

        if (stride < width * 4)
        {
            throw new ArgumentOutOfRangeException(nameof(stride), stride, "The stride must be at least width * 4.");
        }

        if (pixels.Length < ((long)(height - 1) * stride) + (width * 4))
        {
            throw new ArgumentOutOfRangeException(nameof(pixels), "The pixel block is too short for the given size and stride.");
        }

        Span<float> work = stackalloc float[Chunk * 6];
        Span<float> r = work.Slice(0, Chunk);
        Span<float> g = work.Slice(Chunk, Chunk);
        Span<float> b = work.Slice(Chunk * 2, Chunk);
        Span<float> vr = work.Slice(Chunk * 3, Chunk);
        Span<float> vg = work.Slice(Chunk * 4, Chunk);
        Span<float> vb = work.Slice(Chunk * 5, Chunk);

        for (int y = 0; y < height; y++)
        {
            Span<float> row = pixels.Slice(y * stride, width * 4);
            for (int start = 0; start < width; start += Chunk)
            {
                int n = Math.Min(Chunk, width - start);
                Span<float> block = row.Slice(start * 4, n * 4);
                for (int i = 0; i < n; i++)
                {
                    r[i] = block[i * 4];
                    g[i] = block[(i * 4) + 1];
                    b[i] = block[(i * 4) + 2];
                }

                this.ProcessChunk(r, g, b, vr, vg, vb, n);

                for (int i = 0; i < n; i++)
                {
                    block[i * 4] = r[i];
                    block[(i * 4) + 1] = g[i];
                    block[(i * 4) + 2] = b[i];
                }
            }
        }
    }

    /// <summary>Evaluates the parametric tone curve (before linearisation) at a normalised log position.</summary>
    internal static double EvaluateCurve(AgxParameters p, double x)
    {
        double px = p.PivotPosition;
        double py = p.PivotOutput;
        double k = p.Slope;
        if (x >= px)
        {
            double su = SigmoidScale(k * (1 - px), 1 - py, p.ShoulderPower);
            double t = k * (x - px) / su;
            return py + (su * t / Math.Pow(1 + Math.Pow(t, p.ShoulderPower), 1 / (double)p.ShoulderPower));
        }
        else
        {
            double sl = SigmoidScale(k * px, py, p.ToePower);
            double t = k * (px - x) / sl;
            return py - (sl * t / Math.Pow(1 + Math.Pow(t, p.ToePower), 1 / (double)p.ToePower));
        }
    }

    /// <summary>Builds the linearised curve table, <see cref="TableSize"/> + 1 entries over [0, 1].</summary>
    internal static float[] BuildCurveTable(AgxParameters p)
    {
        float[] t = new float[TableSize + 1];
        for (int i = 0; i <= TableSize; i++)
        {
            double y = EvaluateCurve(p, i / (double)TableSize);
            y = Math.Clamp(y, 0.0, 1.0);
            t[i] = (float)Math.Pow(y, p.CurveExponent);
        }

        t[0] = 0f;
        t[TableSize] = 1f;
        return t;
    }

    // Scale s such that s * h(c / s) == d for h(t) = t / (1 + t^p)^(1/p): the curve then meets 0 or 1 exactly.
    private static double SigmoidScale(double c, double d, double p)
        => d * c / Math.Pow(Math.Pow(c, p) - Math.Pow(d, p), 1.0 / p);

    private void ProcessChunk(Span<float> r, Span<float> g, Span<float> b, Span<float> vr, Span<float> vg, Span<float> vb, int n)
    {
        int w = Vector<float>.Count;
        int i = 0;
        if (this.useVectors)
        {
            for (; i <= n - w; i += w)
            {
                this.EncodeVector(r, g, b, vr, vg, vb, i);
            }
        }

        for (; i < n; i++)
        {
            this.EncodeScalar(r, g, b, vr, vg, vb, i);
        }

        float[] t = this.table;
        for (int j = 0; j < n; j++)
        {
            r[j] = Lookup(t, r[j]);
            g[j] = Lookup(t, g[j]);
            b[j] = Lookup(t, b[j]);
        }

        i = 0;
        if (this.useVectors)
        {
            for (; i <= n - w; i += w)
            {
                this.FinishVector(r, g, b, vr, vg, vb, i);
            }
        }

        for (; i < n; i++)
        {
            this.FinishScalar(r, g, b, vr, vg, vb, i);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Lookup(float[] t, float x)
    {
        float f = x * TableSize;
        int idx = (int)f;
        idx = idx < TableSize ? idx : TableSize - 1;
        float frac = f - idx;
        float t0 = t[idx];
        float t1 = t[idx + 1];
        return t0 + (frac * (t1 - t0));
    }

    // Stage 1: inset, log encoding, look. r/g/b in: scene-linear Rec.709; out: normalised log values. v*: inset linear.
    private void EncodeScalar(Span<float> r, Span<float> g, Span<float> b, Span<float> vr, Span<float> vg, Span<float> vb, int i)
    {
        float ir = r[i], ig = g[i], ib = b[i];
        float v0 = ((this.a00 * ir) + (this.a01 * ig)) + (this.a02 * ib);
        float v1 = ((this.a10 * ir) + (this.a11 * ig)) + (this.a12 * ib);
        float v2 = ((this.a20 * ir) + (this.a21 * ig)) + (this.a22 * ib);
        v0 = v0 > Floor ? v0 : Floor;
        v1 = v1 > Floor ? v1 : Floor;
        v2 = v2 > Floor ? v2 : Floor;
        vr[i] = v0; vg[i] = v1; vb[i] = v2;

        float x0 = (FastMath.Log2(v0) * this.logScale) + this.logOffset;
        float x1 = (FastMath.Log2(v1) * this.logScale) + this.logOffset;
        float x2 = (FastMath.Log2(v2) * this.logScale) + this.logOffset;
        x0 = x0 > 0f ? x0 : 0f;
        x1 = x1 > 0f ? x1 : 0f;
        x2 = x2 > 0f ? x2 : 0f;

        if (this.hasLook)
        {
            x0 = (x0 * this.lookSlope) + this.lookOffset;
            x1 = (x1 * this.lookSlope) + this.lookOffset;
            x2 = (x2 * this.lookSlope) + this.lookOffset;
            x0 = FastMath.Pow(x0, this.lookPower);
            x1 = FastMath.Pow(x1, this.lookPower);
            x2 = FastMath.Pow(x2, this.lookPower);
            float luma = ((LumaR * x0) + (LumaG * x1)) + (LumaB * x2);
            x0 = luma + (this.lookSaturation * (x0 - luma));
            x1 = luma + (this.lookSaturation * (x1 - luma));
            x2 = luma + (this.lookSaturation * (x2 - luma));
        }

        x0 = x0 > 0f ? x0 : 0f;
        x1 = x1 > 0f ? x1 : 0f;
        x2 = x2 > 0f ? x2 : 0f;
        r[i] = x0 < 1f ? x0 : 1f;
        g[i] = x1 < 1f ? x1 : 1f;
        b[i] = x2 < 1f ? x2 : 1f;
    }

    private void EncodeVector(Span<float> r, Span<float> g, Span<float> b, Span<float> vr, Span<float> vg, Span<float> vb, int i)
    {
        Vector<float> ir = new(r.Slice(i)), ig = new(g.Slice(i)), ib = new(b.Slice(i));
        Vector<float> v0 = ((new Vector<float>(this.a00) * ir) + (new Vector<float>(this.a01) * ig)) + (new Vector<float>(this.a02) * ib);
        Vector<float> v1 = ((new Vector<float>(this.a10) * ir) + (new Vector<float>(this.a11) * ig)) + (new Vector<float>(this.a12) * ib);
        Vector<float> v2 = ((new Vector<float>(this.a20) * ir) + (new Vector<float>(this.a21) * ig)) + (new Vector<float>(this.a22) * ib);
        Vector<float> floor = new(Floor);
        v0 = FastMath.Max(v0, floor);
        v1 = FastMath.Max(v1, floor);
        v2 = FastMath.Max(v2, floor);
        v0.CopyTo(vr.Slice(i)); v1.CopyTo(vg.Slice(i)); v2.CopyTo(vb.Slice(i));

        Vector<float> scale = new(this.logScale), offset = new(this.logOffset), zero = Vector<float>.Zero, one = Vector<float>.One;
        Vector<float> x0 = (FastMath.Log2(v0) * scale) + offset;
        Vector<float> x1 = (FastMath.Log2(v1) * scale) + offset;
        Vector<float> x2 = (FastMath.Log2(v2) * scale) + offset;
        x0 = FastMath.Max(x0, zero);
        x1 = FastMath.Max(x1, zero);
        x2 = FastMath.Max(x2, zero);

        if (this.hasLook)
        {
            Vector<float> ls = new(this.lookSlope), lo = new(this.lookOffset), lp = new(this.lookPower), sat = new(this.lookSaturation);
            x0 = (x0 * ls) + lo;
            x1 = (x1 * ls) + lo;
            x2 = (x2 * ls) + lo;
            x0 = FastMath.Pow(x0, lp);
            x1 = FastMath.Pow(x1, lp);
            x2 = FastMath.Pow(x2, lp);
            Vector<float> luma = ((new Vector<float>(LumaR) * x0) + (new Vector<float>(LumaG) * x1)) + (new Vector<float>(LumaB) * x2);
            x0 = luma + (sat * (x0 - luma));
            x1 = luma + (sat * (x1 - luma));
            x2 = luma + (sat * (x2 - luma));
        }

        x0 = FastMath.Max(x0, zero);
        x1 = FastMath.Max(x1, zero);
        x2 = FastMath.Max(x2, zero);
        FastMath.Min(x0, one).CopyTo(r.Slice(i));
        FastMath.Min(x1, one).CopyTo(g.Slice(i));
        FastMath.Min(x2, one).CopyTo(b.Slice(i));
    }

    // Stage 3: hue restoration, outset + display matrix, clamp, display encoding. r/g/b in: linearised curve output.
    private void FinishScalar(Span<float> r, Span<float> g, Span<float> b, Span<float> vr, Span<float> vg, Span<float> vb, int i)
    {
        float lr = r[i], lg = g[i], lb = b[i];
        if (this.hasHueRestore)
        {
            float mo = ((lr + lg) + lb) * Third;
            float a = lr - (Half * (lg + lb));
            float c = SinE * (lg - lb);
            float rr = vr[i], rg = vg[i], rb = vb[i];
            float ar = rr - (Half * (rg + rb));
            float cr = SinE * (rg - rb);
            float co = MathF.Sqrt((a * a) + (c * c));
            float cn = MathF.Sqrt((ar * ar) + (cr * cr));
            if (co > Epsilon && cn > Epsilon)
            {
                float na = (this.hueKeep * (a / co)) + (this.hueRestore * (ar / cn));
                float nc = (this.hueKeep * (c / co)) + (this.hueRestore * (cr / cn));
                float nl = MathF.Sqrt((na * na) + (nc * nc));
                if (nl > Epsilon)
                {
                    float s = co / nl;
                    a = na * s;
                    c = nc * s;
                }
            }

            float at = a * Third;
            float cs = c * InvSqrt3;
            lr = mo + (a * TwoThirds);
            lg = mo + (cs - at);
            lb = mo - (cs + at);
        }

        float o0 = ((this.b00 * lr) + (this.b01 * lg)) + (this.b02 * lb);
        float o1 = ((this.b10 * lr) + (this.b11 * lg)) + (this.b12 * lb);
        float o2 = ((this.b20 * lr) + (this.b21 * lg)) + (this.b22 * lb);
        o0 = o0 > 0f ? o0 : 0f;
        o1 = o1 > 0f ? o1 : 0f;
        o2 = o2 > 0f ? o2 : 0f;
        o0 = o0 < 1f ? o0 : 1f;
        o1 = o1 < 1f ? o1 : 1f;
        o2 = o2 < 1f ? o2 : 1f;
        r[i] = FastMath.SrgbEncode(o0);
        g[i] = FastMath.SrgbEncode(o1);
        b[i] = FastMath.SrgbEncode(o2);
    }

    private void FinishVector(Span<float> r, Span<float> g, Span<float> b, Span<float> vr, Span<float> vg, Span<float> vb, int i)
    {
        Vector<float> lr = new(r.Slice(i)), lg = new(g.Slice(i)), lb = new(b.Slice(i));
        if (this.hasHueRestore)
        {
            Vector<float> half = new(Half), sinE = new(SinE), eps = new(Epsilon), one = Vector<float>.One;
            Vector<float> mo = ((lr + lg) + lb) * new Vector<float>(Third);
            Vector<float> a = lr - (half * (lg + lb));
            Vector<float> c = sinE * (lg - lb);
            Vector<float> rr = new(vr.Slice(i)), rg = new(vg.Slice(i)), rb = new(vb.Slice(i));
            Vector<float> ar = rr - (half * (rg + rb));
            Vector<float> cr = sinE * (rg - rb);
            Vector<float> co = Vector.SquareRoot((a * a) + (c * c));
            Vector<float> cn = Vector.SquareRoot((ar * ar) + (cr * cr));
            Vector<int> ok = Vector.GreaterThan(co, eps) & Vector.GreaterThan(cn, eps);
            Vector<float> cod = Vector.ConditionalSelect(ok, co, one);
            Vector<float> cnd = Vector.ConditionalSelect(ok, cn, one);
            Vector<float> keep = new(this.hueKeep), restore = new(this.hueRestore);
            Vector<float> na = (keep * (a / cod)) + (restore * (ar / cnd));
            Vector<float> nc = (keep * (c / cod)) + (restore * (cr / cnd));
            Vector<float> nl = Vector.SquareRoot((na * na) + (nc * nc));
            Vector<int> ok2 = ok & Vector.GreaterThan(nl, eps);
            Vector<float> s = co / Vector.ConditionalSelect(ok2, nl, one);
            a = Vector.ConditionalSelect(ok2, na * s, a);
            c = Vector.ConditionalSelect(ok2, nc * s, c);

            Vector<float> at = a * new Vector<float>(Third);
            Vector<float> cs = c * new Vector<float>(InvSqrt3);
            lr = mo + (a * new Vector<float>(TwoThirds));
            lg = mo + (cs - at);
            lb = mo - (cs + at);
        }

        Vector<float> o0 = ((new Vector<float>(this.b00) * lr) + (new Vector<float>(this.b01) * lg)) + (new Vector<float>(this.b02) * lb);
        Vector<float> o1 = ((new Vector<float>(this.b10) * lr) + (new Vector<float>(this.b11) * lg)) + (new Vector<float>(this.b12) * lb);
        Vector<float> o2 = ((new Vector<float>(this.b20) * lr) + (new Vector<float>(this.b21) * lg)) + (new Vector<float>(this.b22) * lb);
        Vector<float> zero = Vector<float>.Zero, unit = Vector<float>.One;
        o0 = FastMath.Min(FastMath.Max(o0, zero), unit);
        o1 = FastMath.Min(FastMath.Max(o1, zero), unit);
        o2 = FastMath.Min(FastMath.Max(o2, zero), unit);
        FastMath.SrgbEncode(o0).CopyTo(r.Slice(i));
        FastMath.SrgbEncode(o1).CopyTo(g.Slice(i));
        FastMath.SrgbEncode(o2).CopyTo(b.Slice(i));
    }
}
