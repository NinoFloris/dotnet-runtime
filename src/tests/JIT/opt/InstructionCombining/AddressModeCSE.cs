// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Runtime.CompilerServices;
using Xunit;

public class AddressModeCSE
{
    [Fact]
    public static void TestEntryPoint()
    {
        int[] data = new int[65538];
        data[0] = 7;
        UpdateMinOffset(ref data[64], 1);
        Assert.Equal(8, data[0]);
        UpdateBelowMinOffset(ref data[65], 2);
        Assert.Equal(10, data[0]);

        byte[] bytes = new byte[261];
        UpdateMisaligned(ref bytes[0], 42);
        Assert.Equal(42, Unsafe.ReadUnaligned<int>(ref bytes[257]));

        UpdateShiftedOffset(ref data[0], 17);
        Assert.Equal(17, data[0x4400]);
        data[0x4401] = 25;
        Assert.Equal(42, ReadTwoBases(ref data[0], ref data[1]));

        UpdateLargeOffset(ref data[0], 5);
        Assert.Equal(5, data[65537]);

        Assert.Equal(10, StoreBeforeIndex(ref data[0], 4, 23));
        Assert.Equal(23, data[1]);
        Assert.Equal(23, data[2]);
        Assert.Equal(23, data[3]);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UpdateMinOffset(ref int p, int delta)
    {
        // ARM64: ldr {{w[0-9]+}}, [{{x[0-9]+}}, #-0x100]
        // ARM64: str {{w[0-9]+}}, [{{x[0-9]+}}, #-0x100]
        Unsafe.Add(ref p, -64) = Unsafe.Add(ref p, -64) + delta;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UpdateBelowMinOffset(ref int p, int delta)
    {
        // ARM64: sub {{x[0-9]+}}, {{x[0-9]+}}, #
        Unsafe.Add(ref p, -65) = Unsafe.Add(ref p, -65) + delta;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UpdateMisaligned(ref byte p, int delta)
    {
        // 257 is outside the unscaled range and is not a multiple of four.
        // ARM64: add {{x[0-9]+}}, {{x[0-9]+}}, #
        int value = Unsafe.ReadUnaligned<int>(ref Unsafe.Add(ref p, 257));
        Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 257), value + delta);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UpdateShiftedOffset(ref int p, int delta)
    {
        // The byte offset 0x11000 fits one ADD. Share the resulting address.
        // ARM64: add {{x[0-9]+}}, {{x[0-9]+}}, #17, LSL #12
        // ARM64-NOT: movk
        Unsafe.Add(ref p, 0x4400) = Unsafe.Add(ref p, 0x4400) + delta;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int ReadTwoBases(ref int p, ref int q)
    {
        // With two bases only the offset can be shared.
        // ARM64: movk
        // ARM64-NOT: movk
        return Unsafe.Add(ref p, 0x4400) + Unsafe.Add(ref q, 0x4400);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void UpdateLargeOffset(ref int p, int delta)
    {
        // The offset needs a register even for ADD. Use it directly in both accesses.
        // ARM64: ldr {{w[0-9]+}}, [{{x[0-9]+}}, {{x[0-9]+}}]
        // ARM64: str {{w[0-9]+}}, [{{x[0-9]+}}, {{x[0-9]+}}]
        Unsafe.Add(ref p, 65537) = Unsafe.Add(ref p, 65537) + delta;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int StoreBeforeIndex(ref int p, nint index, int value)
    {
        // Each displacement folds, but the indexed base can be computed once.
        // ARM64: add {{x[0-9]+}}, {{x[0-9]+}}, {{x[0-9]+}}, {{ *}}LSL #2
        // ARM64-NOT: add {{x[0-9]+}},
        Unsafe.Add(ref Unsafe.Add(ref p, index), -1) = value;
        Unsafe.Add(ref Unsafe.Add(ref p, index), -2) = value;
        Unsafe.Add(ref Unsafe.Add(ref p, index), -3) = value;
        return Unsafe.Add(ref Unsafe.Add(ref p, index), -4);
    }
}
