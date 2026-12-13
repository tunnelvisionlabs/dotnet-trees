// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Runtime.CompilerServices;

    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
            private const int ReverseBufferByteLimit = 64 * 1024;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static bool CanUseReverseBuffer()
            {
#if !NET8_0_OR_GREATER
                // Scalar array stores can repeat a checked cast and invoke user code.
                if (CheckedElement)
                    return false;
#endif

                // Two leaf-sized blocks must fit in the scratch buffer. This also
                // excludes value types too large for the runtime to construct T[].
                return Unsafe.SizeOf<T>() <= ReverseBufferByteLimit / (2 * LeafNode.Capacity);
            }

            // Keep array construction outside the dispatcher for types that cannot form T[].
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node ReverseBlocks(Node root, TreeSpan span)
            {
                // Keep two reusable blocks so temporary storage stays bounded for long ranges.
                int maxBlockSize = Math.Min(256, ReverseBufferByteLimit / (2 * Unsafe.SizeOf<T>()));
                int blockSize = Math.Min(maxBlockSize, span.Count / 2);
                var values = new T[2 * blockSize];
                int first = span.Start;
                int end = span.EndExclusive;
                while (end - first > 1)
                {
                    int count = Math.Min(blockSize, (end - first) / 2);
                    int last = end - count;
                    CopyRange(root, first, values, 0, count, exact: true, builder: null);
                    CopyRange(root, last, values, blockSize, count, exact: true, builder: null);
                    Array.Reverse(values, 0, count);
                    Array.Reverse(values, blockSize, count);
                    root = WriteArray(root, first, values, blockSize, count);
                    root = WriteArray(root, last, values, 0, count);
                    first += count;
                    end = last;
                }

                return root;
            }

            protected static Node WriteArray(Node root, int index, T[] source, int sourceIndex, int count)
            {
                return root is IndexNode parent
                    ? parent.WriteChildren(index, source, sourceIndex, count)
                    : ((LeafNode)root).WriteLeaf(index, source, sourceIndex, count);
            }
        }

        private sealed partial class IndexNode
        {
            internal Node WriteChildren(int index, T[] source, int sourceIndex, int count)
            {
                int slot = index == 0 ? 0 : GetChildIndex(index);
                int offset = index - GetOffset(slot);
                IndexNode result = AsMutable();
                while (count != 0)
                {
                    Node child = result._nodes[slot];
                    int size = Math.Min(count, child.Count - offset);
                    result._nodes[slot] = WriteArray(child, offset, source, sourceIndex, size);
                    count -= size;
                    sourceIndex += size;
                    offset = 0;
                    slot++;
                }

                return result;
            }
        }

        private sealed partial class LeafNode
        {
            internal Node WriteLeaf(int index, T[] source, int sourceIndex, int count)
            {
                LeafNode result = AsMutable();
                CopyArray(source, sourceIndex, count, ref result._data, index);
                return result;
            }
        }
    }
}
