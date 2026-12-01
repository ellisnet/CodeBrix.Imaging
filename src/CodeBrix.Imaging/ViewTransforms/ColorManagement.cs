using System;
using System.Collections.Generic;
using System.Threading;
using CodeBrix.Imaging.ViewTransforms.Agx;
using CodeBrix.Imaging.ViewTransforms.Providers;

namespace CodeBrix.Imaging.ViewTransforms;

/// <summary>
/// The registry of colour-management providers. Providers are registered explicitly (no reflection or assembly
/// scanning, so trimming and NativeAOT keep working); the built-in AgX provider is always present and cannot be
/// removed. All members are thread-safe.
/// </summary>
public static class ColorManagement
{
    /// <summary>The identifier of the built-in AgX provider.</summary>
    public const string BuiltInAgxProviderId = "codebrix.agx";

    /// <summary>
    /// The provider identifier reported by every <see cref="Chains.LutChain"/>. LUT chains are built directly by the
    /// caller, so no provider with this identifier is registered.
    /// </summary>
    public const string BuiltInLutChainProviderId = "codebrix.lutchain";

    private static readonly object Gate = new();
    private static IColorManagementProvider[] providers = { new AgxColorManagementProvider() };

    /// <summary>Gets the built-in AgX provider.</summary>
    public static AgxColorManagementProvider BuiltInAgx => (AgxColorManagementProvider)Volatile.Read(ref providers)[0];

    /// <summary>Gets a snapshot of the registered providers, the built-in AgX provider first.</summary>
    public static IReadOnlyList<IColorManagementProvider> Providers => Volatile.Read(ref providers);

    /// <summary>Registers a provider. Registering the same instance again does nothing.</summary>
    /// <param name="provider">The provider.</param>
    /// <exception cref="ArgumentNullException"><paramref name="provider"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The provider has no identifier, uses the built-in identifier, or another provider instance with the same
    /// identifier is already registered (unregister that one first).
    /// </exception>
    public static void Register(IColorManagementProvider provider)
    {
        if (provider is null)
        {
            throw new ArgumentNullException(nameof(provider));
        }

        string id = provider.Id;
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("A colour-management provider needs a non-empty Id.", nameof(provider));
        }

        lock (Gate)
        {
            IColorManagementProvider[] current = providers;
            foreach (IColorManagementProvider p in current)
            {
                if (string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase))
                {
                    if (ReferenceEquals(p, provider))
                    {
                        return;
                    }

                    throw new ArgumentException($"A colour-management provider with Id '{id}' is already registered.", nameof(provider));
                }
            }

            IColorManagementProvider[] next = new IColorManagementProvider[current.Length + 1];
            Array.Copy(current, next, current.Length);
            next[current.Length] = provider;
            Volatile.Write(ref providers, next);
        }
    }

    /// <summary>Removes a registered provider.</summary>
    /// <param name="providerId">The provider identifier (case-insensitive).</param>
    /// <returns><see langword="true"/> when a provider was removed.</returns>
    /// <exception cref="ArgumentException"><paramref name="providerId"/> is the built-in identifier.</exception>
    public static bool Unregister(string providerId)
    {
        if (string.Equals(providerId, BuiltInAgxProviderId, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The built-in AgX provider cannot be unregistered.", nameof(providerId));
        }

        lock (Gate)
        {
            IColorManagementProvider[] current = providers;
            int index = Array.FindIndex(current, p => string.Equals(p.Id, providerId, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return false;
            }

            IColorManagementProvider[] next = new IColorManagementProvider[current.Length - 1];
            Array.Copy(current, 0, next, 0, index);
            Array.Copy(current, index + 1, next, index, current.Length - index - 1);
            Volatile.Write(ref providers, next);
            return true;
        }
    }

    /// <summary>Looks up a registered provider.</summary>
    /// <param name="providerId">The provider identifier (case-insensitive).</param>
    /// <param name="provider">The provider, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the provider is registered.</returns>
    public static bool TryGetProvider(string providerId, out IColorManagementProvider provider)
    {
        foreach (IColorManagementProvider p in Volatile.Read(ref providers))
        {
            if (string.Equals(p.Id, providerId, StringComparison.OrdinalIgnoreCase))
            {
                provider = p;
                return true;
            }
        }

        provider = null;
        return false;
    }

    /// <summary>Reports the registered providers and whether each is available.</summary>
    /// <returns>The capability report.</returns>
    public static ColorManagementCapabilities GetCapabilities()
    {
        IColorManagementProvider[] current = Volatile.Read(ref providers);
        ColorProviderInfo[] infos = new ColorProviderInfo[current.Length];
        for (int i = 0; i < current.Length; i++)
        {
            IColorManagementProvider p = current[i];
            bool available;
            string detail;
            try
            {
                available = p.IsAvailable;
                detail = p.Detail;
            }
            catch (Exception ex)
            {
                available = false;
                detail = "error querying provider: " + ex.Message;
            }

            infos[i] = new ColorProviderInfo(p.Id, p.Name, i == 0, available, detail);
        }

        return new ColorManagementCapabilities(infos);
    }

    /// <summary>
    /// Resolves a request to the transform that will actually be used. When the requested provider is not registered,
    /// reports itself unavailable, throws or returns <see langword="null"/>: under
    /// <see cref="ExternalProviderPolicy.PreferExternal"/> the built-in AgX transform (built from
    /// <paramref name="fallback"/>) is used and the returned tag records the fallback and its reason; under
    /// <see cref="ExternalProviderPolicy.RequireExternal"/> a <see cref="ColorManagementException"/> is thrown.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="policy">The fallback policy.</param>
    /// <param name="fallback">The look, display and parameters of the fallback AgX transform; <see langword="null"/> means defaults.</param>
    /// <returns>The resolved transform with its tag.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><see cref="ColorTransformRequest.ProviderId"/> is empty.</exception>
    /// <exception cref="ColorManagementException">The policy is <see cref="ExternalProviderPolicy.RequireExternal"/> and the provider cannot supply the transform.</exception>
    public static ResolvedColorTransform Resolve(ColorTransformRequest request, ExternalProviderPolicy policy = ExternalProviderPolicy.PreferExternal, AgxOptions fallback = null)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        if (string.IsNullOrWhiteSpace(request.ProviderId))
        {
            throw new ArgumentException("ColorTransformRequest.ProviderId must name a provider.", nameof(request));
        }

        string requested = request.ProviderId;
        if (string.Equals(requested, BuiltInAgxProviderId, StringComparison.OrdinalIgnoreCase))
        {
            IColorTransform builtIn = BuiltInAgx.CreateTransform(request);
            return new ResolvedColorTransform(builtIn, new ColorTransformTag(builtIn.ProviderId, builtIn.Name, builtIn.OutputEncoding, requested, false, null, policy));
        }

        string reason;
        Exception error = null;
        if (!TryGetProvider(requested, out IColorManagementProvider provider))
        {
            reason = $"provider '{requested}' is not registered";
        }
        else
        {
            bool available;
            try
            {
                available = provider.IsAvailable;
            }
            catch (Exception ex)
            {
                available = false;
                error = ex;
            }

            if (!available)
            {
                reason = $"provider '{requested}' is not available" + (error != null ? ": " + error.Message : string.IsNullOrEmpty(SafeDetail(provider)) ? string.Empty : ": " + SafeDetail(provider));
            }
            else
            {
                IColorTransform transform = null;
                try
                {
                    transform = provider.CreateTransform(request);
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                if (transform != null)
                {
                    return new ResolvedColorTransform(transform, new ColorTransformTag(transform.ProviderId, transform.Name, transform.OutputEncoding, requested, false, null, policy));
                }

                reason = error != null
                    ? $"provider '{requested}' failed to create the transform: {error.Message}"
                    : $"provider '{requested}' returned no transform";
            }
        }

        if (policy == ExternalProviderPolicy.RequireExternal)
        {
            throw new ColorManagementException(requested, $"The requested colour transform ({request}) is unavailable and the policy requires it: {reason}.", error);
        }

        AgxColorTransform agx = new(fallback);
        return new ResolvedColorTransform(agx, new ColorTransformTag(agx.ProviderId, agx.Name, agx.OutputEncoding, requested, true, reason, policy));
    }

    private static string SafeDetail(IColorManagementProvider provider)
    {
        try
        {
            return provider.Detail;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
