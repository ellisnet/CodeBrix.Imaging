using System;
using System.Buffers.Binary;

namespace CodeBrix.Imaging.Tests.Metadata.Profiles.Icc;

//Minimal ICC v4 profiles written byte by byte from the ICC.1 specification (header 7.2, tag table 7.3,
//curveType 10.6, XYZType 10.31, s15Fixed16ArrayType 10.22), so the tests do not depend on the library's own writer.
internal static class IccTestProfiles
{
    //s15Fixed16Number encodings (ICC.1 4.6): value = signed 32-bit integer / 65536.
    internal static readonly int[] ChadFixed = [0x00010000, unchecked((int)0xFFFF8000), 0x00004000, 0x00020000, 0x00010C3A, 0, 1, -1, 0x7FFFFFFF];

    internal static readonly float[] ChadValues = [1f, -.5f, .25f, 2f, 68666 / 65536f, 0f, 1 / 65536f, -1 / 65536f, 0x7FFFFFFF / 65536f];

    //An s15Fixed16ArrayType element: 'sf32', four reserved bytes, then the numbers.
    internal static byte[] Sf32Element()
    {
        byte[] bytes = new byte[8 + (4 * ChadFixed.Length)];
        U32(bytes, 0, 0x73663332);
        for (int i = 0; i < ChadFixed.Length; i++)
        {
            BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(8 + (4 * i)), ChadFixed[i]);
        }

        return bytes;
    }

    //An RGB display profile whose rTRC, gTRC and bTRC tag-table entries all point at ONE identity 'curv' element
    //(legal per ICC.1 7.3.1: several tags may share one data element), plus 'wtpt' and an 'sf32' 'chad'.
    //Tag table order: rTRC, gTRC, bTRC, wtpt, chad.
    internal static byte[] SharedCurveProfile()
    {
        byte[] sf32 = Sf32Element();
        const int TableEnd = 128 + 4 + (5 * 12);
        int curveOffset = TableEnd, whiteOffset = curveOffset + 12, chadOffset = whiteOffset + 20;
        int size = chadOffset + sf32.Length;
        byte[] profile = new byte[size];

        //Header
        U32(profile, 0, (uint)size);
        U32(profile, 8, 0x04400000);   //version 4.4
        U32(profile, 12, 0x6d6e7472);  //'mntr'
        U32(profile, 16, 0x52474220);  //'RGB '
        U32(profile, 20, 0x58595a20);  //'XYZ '
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(24), 2026);
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16BigEndian(profile.AsSpan(28), 1);
        U32(profile, 36, 0x61637370);  //'acsp'
        U32(profile, 64, 1);           //relative colorimetric
        U32(profile, 68, 0x0000F6D6);  //PCS illuminant D50
        U32(profile, 72, 0x00010000);
        U32(profile, 76, 0x0000D32D);

        //Tag table
        U32(profile, 128, 5);
        Tag(profile, 0, 0x72545243, curveOffset, 12);   //rTRC
        Tag(profile, 1, 0x67545243, curveOffset, 12);   //gTRC
        Tag(profile, 2, 0x62545243, curveOffset, 12);   //bTRC
        Tag(profile, 3, 0x77747074, whiteOffset, 20);   //wtpt
        Tag(profile, 4, 0x63686164, chadOffset, sf32.Length); //chad

        //Tag data: identity curve (count 0), D50 white, chad array
        U32(profile, curveOffset, 0x63757276);
        U32(profile, whiteOffset, 0x58595a20);
        U32(profile, whiteOffset + 8, 0x0000F6D6);
        U32(profile, whiteOffset + 12, 0x00010000);
        U32(profile, whiteOffset + 16, 0x0000D32D);
        sf32.CopyTo(profile, chadOffset);
        return profile;
    }

    private static void Tag(byte[] profile, int index, uint signature, int offset, int length)
    {
        int entry = 132 + (12 * index);
        U32(profile, entry, signature);
        U32(profile, entry + 4, (uint)offset);
        U32(profile, entry + 8, (uint)length);
    }

    private static void U32(byte[] bytes, int offset, uint value) => BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(offset), value);
}
