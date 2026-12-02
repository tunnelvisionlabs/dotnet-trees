// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System.Runtime.CompilerServices;

    internal static class ScalarChildRouting
    {
        // The .NET Framework 4.8 JIT is based on .NET Core 2.1, whose x86/x64
        // instruction table lacks TZCNT and BSF. BitOperations.TrailingZeroCount
        // first shipped in .NET Core 3.0. The scalar routing paths share this
        // table to count trailing zeros in the nonzero masks guaranteed by
        // the routing sentinel.
        private static readonly byte[] FirstSetBit = CreateFirstSetBitTable();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static int GetFirstSetBitIndex(int mask) => FirstSetBit[mask];

        private static byte[] CreateFirstSetBitTable()
        {
            var table = new byte[256];
            for (int mask = 2; mask < table.Length; mask += 2)
            {
                table[mask] = (byte)(table[mask / 2] + 1);
            }

            return table;
        }
    }
}
