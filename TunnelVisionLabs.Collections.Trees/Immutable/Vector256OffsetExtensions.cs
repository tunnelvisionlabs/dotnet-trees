// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP3_0_OR_GREATER

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System.Runtime.Intrinsics;

    internal static class Vector256OffsetExtensions
    {
        extension(in Vector256<int> offsets)
        {
            internal int Item1 => offsets.GetElement(1);

            internal int Item2 => offsets.GetElement(2);

            internal int Item3 => offsets.GetElement(3);

            internal int Item4 => offsets.GetElement(4);

            internal int Item5 => offsets.GetElement(5);

            internal int Item6 => offsets.GetElement(6);

            internal int Item7 => offsets.GetElement(7);
        }
    }
}

#endif
