using System.Runtime.CompilerServices;

namespace CodeBrix.Imaging.ViewTransforms.Internal;

/// <summary>
/// Deterministic triangular-PDF dither noise computed from pixel coordinates by an integer hash, so the pattern needs
/// no stored noise table and does not depend on thread scheduling.
/// </summary>
internal static class TpdfDither
{
    private const uint Golden = 0x9E3779B9u;

    /// <summary>The 32-bit avalanche finaliser of MurmurHash3 (public domain).</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint Mix(uint h)
    {
        h ^= h >> 16;
        h *= 0x85EBCA6Bu;
        h ^= h >> 13;
        h *= 0xC2B2AE35u;
        h ^= h >> 16;
        return h;
    }

    /// <summary>Hash of the seed, computed once per image.</summary>
    public static uint SeedHash(int seed) => Mix(unchecked((uint)seed + Golden));

    /// <summary>Hash of a row, computed once per row.</summary>
    public static uint RowHash(uint seedHash, int y) => Mix(seedHash ^ unchecked((uint)y * 0x85EBCA77u));

    /// <summary>Hash of a pixel, computed once per pixel.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static uint PixelHash(uint rowHash, int x) => Mix(rowHash ^ unchecked((uint)x * 0xC2B2AE3Du));

    /// <summary>Triangular noise in (-1, 1) quantization steps for one channel of a pixel.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float Noise(uint pixelHash, int channel)
    {
        uint h = Mix(pixelHash + unchecked((uint)(channel + 1) * Golden));
        float u1 = (h >> 16) * (1f / 65536f);
        float u2 = (h & 0xFFFFu) * (1f / 65536f);
        return u1 - u2;
    }

    /// <summary>The noise of a pixel channel directly from coordinates (tests and reference use).</summary>
    public static float Noise(int seed, int x, int y, int channel)
        => Noise(PixelHash(RowHash(SeedHash(seed), y), x), channel);
}
