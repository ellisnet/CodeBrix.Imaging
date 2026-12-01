using System;
using System.Collections.Generic;
using System.Linq;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Chains;
using CodeBrix.Imaging.ViewTransforms.Internal;
using CodeBrix.Imaging.ViewTransforms.Providers;

namespace CodeBrix.Imaging.ViewTransforms.Looks;

/// <summary>
/// A view transform with looks: wraps any <see cref="IColorTransform"/> (the built-in AgX transform, a
/// <see cref="LutChain"/>, an external provider's transform or a <see cref="ResolvedColorTransform"/>) and applies
/// <see cref="ColorLook"/> grades before it, inside it or after it, according to each look's
/// <see cref="LookPlacement"/>. It is itself an <see cref="IColorTransform"/>, so it runs through
/// <c>ViewTransform.Apply(film, transform, options)</c> like any other.
/// </summary>
/// <remarks>
/// <para>
/// Looks of the same placement run in the order given. <see cref="LookPlacement.PreTransform"/> looks see
/// scene-linear colour and their result is sanitized before the view transform runs;
/// <see cref="LookPlacement.PostTransform"/> looks see display-encoded colour.
/// </para>
/// <para>
/// <see cref="LookPlacement.LogDomain"/> looks are supported where the view transform has a log domain this library
/// can reach: for the built-in AgX transform one uniform CDL look becomes its <see cref="AgxLook"/> (the transform
/// must not already have a look); for a <see cref="LutChain"/> the looks' stages are inserted right after its first
/// forward <see cref="Log2ShaperStage"/>. Anything else throws <see cref="NotSupportedException"/>.
/// </para>
/// <para>
/// <see cref="ProviderId"/> and <see cref="OutputEncoding"/> are those of the wrapped transform, and <see cref="Name"/>
/// adds the looks, so the tag of every produced image says which looks were applied. When the wrapped transform is a
/// <see cref="ResolvedColorTransform"/>, its fallback information is kept in <see cref="Tag"/>. Instances are
/// immutable and safe to call from several threads at once.
/// </para>
/// </remarks>
public sealed class LookColorTransform : IColorTransform
{
    private readonly LutChainStage[] pre;
    private readonly LutChainStage[] post;
    private readonly IColorTransform effective;

    /// <summary>Wraps a view transform with looks.</summary>
    /// <param name="transform">The view transform.</param>
    /// <param name="looks">The looks; none gives a transform identical to <paramref name="transform"/> (but tagged as wrapped).</param>
    /// <exception cref="ArgumentNullException"><paramref name="transform"/> or <paramref name="looks"/> is <see langword="null"/>, or a look is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">A <see cref="LookPlacement.LogDomain"/> look cannot be placed in this transform (see the remarks).</exception>
    public LookColorTransform(IColorTransform transform, IEnumerable<ColorLook> looks)
    {
        this.Transform = transform ?? throw new ArgumentNullException(nameof(transform));
        ColorLook[] list = (looks ?? throw new ArgumentNullException(nameof(looks))).ToArray();
        if (Array.IndexOf(list, null) >= 0)
        {
            throw new ArgumentNullException(nameof(looks), "A look list cannot hold null.");
        }

        this.Looks = list;
        this.pre = list.Where(l => l.Placement == LookPlacement.PreTransform).SelectMany(l => l.Stages).ToArray();
        this.post = list.Where(l => l.Placement == LookPlacement.PostTransform).SelectMany(l => l.Stages).ToArray();
        ColorLook[] logDomain = list.Where(l => l.Placement == LookPlacement.LogDomain).ToArray();
        this.effective = logDomain.Length == 0 ? transform : PlaceInLogDomain(transform, logDomain);

        string described = list.Length == 0
            ? "no looks"
            : (list.Length == 1 ? "look " : "looks ") + string.Join(", ", list.Select(l => $"{l.Name} ({Describe(l.Placement)})"));
        this.Name = transform.Name + " + " + described;

        ColorTransformTag inner = transform switch
        {
            ResolvedColorTransform resolved => resolved.Tag,
            LookColorTransform looked => looked.Tag,
            _ => null,
        };
        this.Tag = inner is null
            ? new ColorTransformTag(this.ProviderId, this.Name, this.OutputEncoding)
            : new ColorTransformTag(inner.ProviderId, this.Name, this.OutputEncoding, inner.RequestedProviderId, inner.IsFallback, inner.FallbackReason, inner.Policy);
    }

    /// <summary>Wraps a view transform with looks.</summary>
    /// <param name="transform">The view transform.</param>
    /// <param name="looks">The looks.</param>
    /// <exception cref="ArgumentNullException"><paramref name="transform"/> or <paramref name="looks"/> is <see langword="null"/>, or a look is <see langword="null"/>.</exception>
    /// <exception cref="NotSupportedException">A <see cref="LookPlacement.LogDomain"/> look cannot be placed in this transform.</exception>
    public LookColorTransform(IColorTransform transform, params ColorLook[] looks)
        : this(transform, (IEnumerable<ColorLook>)looks)
    {
    }

    /// <summary>Gets the wrapped view transform, as passed in.</summary>
    public IColorTransform Transform { get; }

    /// <summary>Gets the looks, in the order given.</summary>
    public IReadOnlyList<ColorLook> Looks { get; }

    /// <summary>
    /// Gets the tag recorded on images this transform produces: the wrapped transform's provider and, for a
    /// <see cref="ResolvedColorTransform"/>, its request and fallback information, with <see cref="Name"/> as the
    /// transform name.
    /// </summary>
    public ColorTransformTag Tag { get; }

    /// <inheritdoc/>
    public string ProviderId => this.Transform.ProviderId;

    /// <inheritdoc/>
    /// <remarks>The wrapped transform's name followed by the looks and their placements.</remarks>
    public string Name { get; }

    /// <inheritdoc/>
    public DisplayEncoding OutputEncoding => this.Transform.OutputEncoding;

    /// <inheritdoc/>
    /// <exception cref="ArgumentOutOfRangeException">The size or stride is invalid, or <paramref name="pixels"/> is too short.</exception>
    public void Apply(Span<float> pixels, int width, int height, int stride)
    {
        if (!PlanarStages.ValidateBlock(pixels, width, height, stride))
        {
            return;
        }

        if (this.pre.Length > 0)
        {
            PlanarStages.Run(pixels, width, height, stride, this.pre, sanitize: true);
        }

        this.effective.Apply(pixels, width, height, stride);

        if (this.post.Length > 0)
        {
            PlanarStages.Run(pixels, width, height, stride, this.post, sanitize: false);
        }
    }

    /// <inheritdoc/>
    public override string ToString() => this.Tag.ToString();

    private static IColorTransform PlaceInLogDomain(IColorTransform transform, ColorLook[] looks)
    {
        IColorTransform target = transform is ResolvedColorTransform resolved ? resolved.Transform : transform;
        string names = string.Join(", ", looks.Select(l => l.Name));

        if (target is AgxColorTransform agx)
        {
            if (looks.Length != 1 || looks[0].Stages.Count != 1 || looks[0].Stages[0] is not CdlStage cdl || !cdl.IsUniform)
            {
                throw new NotSupportedException(
                    $"The built-in AgX transform takes one log-domain look, a CDL with the same slope, offset and power on every channel; '{names}' is not one. Use a pre- or post-transform look instead.");
            }

            if (!agx.Look.IsIdentity)
            {
                throw new NotSupportedException(
                    $"This AgX transform already has the log-domain look '{agx.Look.Name}'; it cannot take '{names}' as well.");
            }

            AgxLook look = new()
            {
                Name = looks[0].Name,
                Slope = cdl.Slope[0],
                Offset = cdl.Offset[0],
                Power = cdl.Power[0],
                Saturation = cdl.Saturation,
            };
            return new AgxColorTransform(agx.Parameters, look, agx.OutputEncoding);
        }

        if (target is LutChain chain)
        {
            int index = -1;
            for (int i = 0; i < chain.Stages.Count; i++)
            {
                if (chain.Stages[i] is Log2ShaperStage shaper && !shaper.IsInverse)
                {
                    index = i;
                    break;
                }
            }

            if (index < 0)
            {
                throw new NotSupportedException(
                    $"A LUT chain takes log-domain looks right after a (forward) log2 shaper stage, and this chain has none; '{names}' cannot be placed.");
            }

            List<LutChainStage> stages = new(chain.Stages);
            stages.InsertRange(index + 1, looks.SelectMany(l => l.Stages));
            return new LutChain(stages, chain.OutputEncoding, chain.Label);
        }

        throw new NotSupportedException(
            $"The view transform '{transform.Name}' has no log domain this library can reach, so the log-domain look '{names}' cannot be placed in it. Ask its provider for the look (ColorTransformRequest.Look), or use a pre- or post-transform look.");
    }

    private static string Describe(LookPlacement placement) => placement switch
    {
        LookPlacement.PreTransform => "pre-transform",
        LookPlacement.LogDomain => "log domain",
        _ => "post-transform",
    };
}
