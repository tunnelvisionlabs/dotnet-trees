// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP3_0

namespace TunnelVisionLabs.Collections.Trees
{
    using System.Runtime.CompilerServices;
    using System.Runtime.Intrinsics;
    using System.Runtime.Intrinsics.X86;

    internal static class Vector128Extensions
    {
        extension(Vector128)
        {
            internal static bool IsHardwareAccelerated
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => Sse2.IsSupported;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static Vector128<int> GreaterThan(Vector128<int> left, Vector128<int> right)
                => Sse2.CompareGreaterThan(left, right);

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static uint ExtractMostSignificantBits(Vector128<int> vector)
                => (uint)Sse.MoveMask(vector.AsSingle());
        }
    }
}

#endif
