// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;

    public partial class ImmutableTreeList<T>
    {
        private enum ArrayCopyMode
        {
            Exact,
            Covariant,
            NonGeneric,
        }

        private abstract partial class Node
        {
            internal static void CopyRange(Node root, int index, Array array, int arrayIndex, int count, bool typed)
            {
                if (count == 0)
                    return;

                // The two public paths use different stores when the array's runtime element
                // type differs. Preserve their conversion exceptions and completed prefix.
                ArrayCopyMode mode = array.GetType() == typeof(T[])
                    ? ArrayCopyMode.Exact
                    : typed ? ArrayCopyMode.Covariant : ArrayCopyMode.NonGeneric;

                if (root is LeafNode leaf)
                {
                    leaf.CopySegmentTo(index, array, arrayIndex, count, mode);
                    return;
                }

                var indexNode = (IndexNode)root;
                leaf = indexNode.LocateLeaf(index, out int offset, out IndexNode parent, out int slot);
                while (true)
                {
                    int size = Math.Min(count, leaf.Count - offset);
                    leaf.CopySegmentTo(offset, array, arrayIndex, size, mode);
                    count -= size;
                    if (count == 0)
                        return;

                    index += size;
                    arrayIndex += size;
                    offset = 0;
                    short leafSlot = (short)slot;
                    LeafNode? sibling = parent.NextLeaf(ref leafSlot);
                    slot = leafSlot;
                    leaf = sibling ?? indexNode.LocateLeaf(index, out offset, out parent, out slot);
                }
            }
        }

        private sealed partial class LeafNode
        {
            internal void CopySegmentTo(int index, Array array, int arrayIndex, int count, ArrayCopyMode mode)
            {
                if (mode == ArrayCopyMode.NonGeneric)
                {
                    _data.CopyTo(index, array, arrayIndex, count);
                    return;
                }

                var typed = (T[])array;
#if NET8_0_OR_GREATER
                if (mode == ArrayCopyMode.Exact)
                {
                    ReadOnlySpan<T> items = _data;
                    items.Slice(index, count).CopyTo(new Span<T>(typed, arrayIndex, count));
                    return;
                }
#endif

                for (int i = 0; i < count; i++)
                    typed[arrayIndex + i] = _data[index + i];
            }
        }
    }
}
