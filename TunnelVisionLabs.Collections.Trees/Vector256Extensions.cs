// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP3_0

namespace TunnelVisionLabs.Collections.Trees
{
    using System.Runtime.CompilerServices;
    using System.Runtime.Intrinsics;
    using System.Runtime.Intrinsics.X86;

    internal static class Vector256Extensions
    {
        extension(Vector256)
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static Vector256<int> GreaterThan(Vector256<int> left, Vector256<int> right)
                => Avx2.CompareGreaterThan(left, right);

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static uint ExtractMostSignificantBits(Vector256<int> vector)
                => (uint)Avx.MoveMask(vector.AsSingle());
        }
    }
}

#endif
