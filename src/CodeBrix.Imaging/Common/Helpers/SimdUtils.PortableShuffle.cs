using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace CodeBrix.Imaging;

internal static partial class SimdUtils
{
    /// <summary>
    /// Swaps the first and third byte of every 4-byte group (BGRA to RGBA and back) for as many whole 32-byte or
    /// 16-byte blocks as the hardware accelerates, then slices the processed bytes off both spans, leaving the rest
    /// (all of it on hardware without accelerated vectors) for the scalar shuffle.
    /// </summary>
    /// <remarks>
    /// Uses only the portable <see cref="Vector256"/> and <see cref="Vector128"/> APIs with constant byte indices, so
    /// the runtime picks the widest accelerated width on each machine (x64, ARM64, RISC-V) from one assembly. Every
    /// byte is moved, including the colour of pixels with zero alpha. The spans must not partially overlap.
    /// </remarks>
    /// <param name="source">The source bytes; on return, the bytes still to process.</param>
    /// <param name="dest">The destination bytes; on return, the bytes still to write.</param>
    [MethodImpl(InliningOptions.ShortMethod)]
    internal static void Shuffle4SwapFirstAndThirdReduce(ref ReadOnlySpan<byte> source, ref Span<byte> dest)
    {
        int length = Math.Min(source.Length, dest.Length);
        if (length < Vector128<byte>.Count || !Vector128.IsHardwareAccelerated)
        {
            return;
        }

        ref byte sourceStart = ref MemoryMarshal.GetReference(source);
        ref byte destStart = ref MemoryMarshal.GetReference(dest);
        int done = 0;

        if (Vector256.IsHardwareAccelerated)
        {
            //The same permutation in each 16-byte half, so no byte crosses a half
            Vector256<byte> indices = Vector256.Create(
                (byte)2, 1, 0, 3, 6, 5, 4, 7, 10, 9, 8, 11, 14, 13, 12, 15,
                18, 17, 16, 19, 22, 21, 20, 23, 26, 25, 24, 27, 30, 29, 28, 31);
            for (; done <= length - Vector256<byte>.Count; done += Vector256<byte>.Count)
            {
                Vector256.Shuffle(Vector256.LoadUnsafe(ref sourceStart, (nuint)done), indices)
                    .StoreUnsafe(ref destStart, (nuint)done);
            }
        }

        Vector128<byte> indices128 = Vector128.Create((byte)2, 1, 0, 3, 6, 5, 4, 7, 10, 9, 8, 11, 14, 13, 12, 15);
        for (; done <= length - Vector128<byte>.Count; done += Vector128<byte>.Count)
        {
            Vector128.Shuffle(Vector128.LoadUnsafe(ref sourceStart, (nuint)done), indices128)
                .StoreUnsafe(ref destStart, (nuint)done);
        }

        source = source[done..];
        dest = dest[done..];
    }
}
