using System;
using CodeBrix.Imaging.ViewTransforms;
using CodeBrix.Imaging.ViewTransforms.Providers;

namespace CodeBrix.Imaging.Tests.ViewTransforms;

/// <summary>
/// A stand-in for an external colour-management provider living in another assembly: it implements the public
/// provider interface only, can pretend to be unavailable or to fail, and records the last request it saw.
/// </summary>
internal sealed class FakeExternalProvider : IColorManagementProvider
{
    public FakeExternalProvider(string id = null, bool isAvailable = true, bool throwOnCreate = false, bool returnNull = false)
    {
        this.Id = id ?? "fake.external." + Guid.NewGuid().ToString("N");
        this.IsAvailable = isAvailable;
        this.ThrowOnCreate = throwOnCreate;
        this.ReturnNull = returnNull;
    }

    public string Id { get; }

    public string Name => "Fake external provider";

    public bool IsAvailable { get; }

    public string Detail => this.IsAvailable ? "fake 1.0" : "native library missing";

    public bool ThrowOnCreate { get; }

    public bool ReturnNull { get; }

    public ColorTransformRequest LastRequest { get; private set; }

    public IColorTransform CreateTransform(ColorTransformRequest request)
    {
        this.LastRequest = request;
        if (this.ThrowOnCreate)
        {
            throw new InvalidOperationException("config file could not be loaded");
        }

        return this.ReturnNull ? null : new ConstantColorTransform(this.Id, 0.5f);
    }
}

/// <summary>A transform that writes one display value into every colour channel and leaves alpha alone.</summary>
internal sealed class ConstantColorTransform : IColorTransform
{
    private readonly float value;

    public ConstantColorTransform(string providerId, float value)
    {
        this.ProviderId = providerId;
        this.value = value;
    }

    public string ProviderId { get; }

    public string Name => $"constant {this.value}";

    public DisplayEncoding OutputEncoding => DisplayEncoding.Other;

    public void Apply(Span<float> pixels, int width, int height, int stride)
    {
        for (int y = 0; y < height; y++)
        {
            Span<float> row = pixels.Slice(y * stride, width * 4);
            for (int x = 0; x < width; x++)
            {
                row[x * 4] = this.value;
                row[(x * 4) + 1] = this.value;
                row[(x * 4) + 2] = this.value;
            }
        }
    }
}
