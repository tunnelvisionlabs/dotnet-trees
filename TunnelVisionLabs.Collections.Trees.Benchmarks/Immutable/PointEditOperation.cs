// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    internal enum PointEditOperation
    {
        /// <summary>
        /// Replaces an item at a known index.
        /// </summary>
        SetItem,

        /// <summary>
        /// Appends one item.
        /// </summary>
        Add,

        /// <summary>
        /// Inserts one item at a known index.
        /// </summary>
        Insert,

        /// <summary>
        /// Removes one item at a known index.
        /// </summary>
        RemoveAt,
    }
}
