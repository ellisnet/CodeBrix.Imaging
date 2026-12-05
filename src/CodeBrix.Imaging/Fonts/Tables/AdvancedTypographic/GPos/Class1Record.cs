// Copyright (c) Six Labors.
// Licensed under the Apache License, Version 2.0.

namespace CodeBrix.Imaging.Fonts.Tables.AdvancedTypographic.GPos;

//was previously: namespace SixLabors.Fonts.Tables.AdvancedTypographic.GPos;

internal sealed class Class1Record
{
    private Class1Record(Class2Record[] class2Records)
    {
        Class2Records = class2Records;
    }

    public Class2Record[] Class2Records { get; }

    public static Class1Record Load(BigEndianBinaryReader reader, int class2Count, ValueFormat valueFormat1,
        ValueFormat valueFormat2)
    {
        return Load(reader, class2Count, valueFormat1, valueFormat2, -1);
    }

    public static Class1Record Load(BigEndianBinaryReader reader, int class2Count, ValueFormat valueFormat1,
        ValueFormat valueFormat2, long parentOffset)
    {
        // +--------------+----------------------------+---------------------------------------------+
        // | Type         | Name                       | Description                                 |
        // +==============+============================+=============================================+
        // | Class2Record | class2Records[class2Count] | Array of Class2 records, ordered by classes |
        // |              |                            | in classDef2.                               |
        // +--------------+----------------------------+---------------------------------------------+
        var class2Records = new Class2Record[class2Count];
        for (var i = 0; i < class2Records.Length; i++)
            class2Records[i] = new Class2Record(reader, valueFormat1, valueFormat2, parentOffset);

        return new Class1Record(class2Records);
    }
}