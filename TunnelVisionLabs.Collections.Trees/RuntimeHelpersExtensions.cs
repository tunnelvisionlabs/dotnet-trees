// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET45 || NETSTANDARD1_1 || NETSTANDARD2_0

namespace TunnelVisionLabs.Collections.Trees
{
    using System.Runtime.CompilerServices;

    internal static class RuntimeHelpersExtensions
    {
        extension(RuntimeHelpers)
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static bool IsReferenceOrContainsReferences<T>()
            {
                // Skip clearing int offsets and conservatively clear all other element types.
                return typeof(T) != typeof(int);
            }
        }
    }
}

#endif
