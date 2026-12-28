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
            /// <summary>The maximum number of bytes used to store the elements of both reversal blocks combined.</summary>
            private const int ReverseBufferByteLimit = 64 * 1024;

            /// <summary>Determines whether a reversal can use a temporary array of <typeparamref name="T"/>.</summary>
            /// <returns>
            /// <see langword="true"/> if the elements of two full leaves fit within <see cref="ReverseBufferByteLimit"/>
            /// and copying them to the array cannot invoke a cast callback, or <see langword="false"/> otherwise.
            /// </returns>
            /// <remarks>
            /// Repeating a cast for an element already in the list can invoke user code or fail.
            /// Builds targeting .NET 8 or later avoid these casts by copying directly into a span
            /// over the array. Earlier targets use indexed swaps when an array store could invoke user code.
            /// </remarks>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static bool CanUseReverseBuffer()
            {
#if !NET8_0_OR_GREATER
                if (CheckedElement)
                    return false;
#endif

                // The size limit also excludes value types too large for the runtime to construct T[].
                return Unsafe.SizeOf<T>() <= ReverseBufferByteLimit / (2 * LeafNode.Capacity);
            }

            /// <summary>Reverses a range by exchanging blocks of elements from opposite ends.</summary>
            /// <param name="root">The root of the tree containing the range.</param>
            /// <param name="span">The range to reverse, relative to the start of <paramref name="root"/>.</param>
            /// <returns>
            /// The root of the tree with the range reversed. A writable root is updated in place.
            /// </returns>
            /// <remarks>
            /// <see cref="Reverse"/> uses this method when the range contains at least twice as many
            /// elements as a full leaf and <see cref="CanUseReverseBuffer"/> returns <see langword="true"/>.
            /// Keeping array construction here allows <see cref="Reverse"/> to handle element types
            /// for which the runtime cannot construct a <c>T[]</c>.
            /// </remarks>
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

                    // Read both blocks before overwriting either one. CanUseReverseBuffer rules out
                    // cast callbacks, so these copies need no builder version check.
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

            /// <summary>Replaces a range of elements in a subtree with elements from an array.</summary>
            /// <param name="root">The root of the destination subtree.</param>
            /// <param name="index">The zero-based index of the first element to replace in the subtree.</param>
            /// <param name="source">The array containing the replacement elements.</param>
            /// <param name="sourceIndex">The zero-based index in <paramref name="source"/> at which copying begins.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid.</param>
            /// <returns>
            /// The updated root of the subtree. The operation reuses writable nodes and copies frozen
            /// nodes along the paths to the affected leaves.
            /// </returns>
            protected static Node WriteArray(Node root, int index, T[] source, int sourceIndex, int count)
            {
                return root is IndexNode parent
                    ? parent.WriteChildren(index, source, sourceIndex, count)
                    : ((LeafNode)root).WriteLeaf(index, source, sourceIndex, count);
            }
        }

        private sealed partial class IndexNode
        {
            /// <summary>Copies an array segment into the children of this node in list order.</summary>
            /// <param name="index">The zero-based index of the first element to replace in this node.</param>
            /// <param name="source">The array containing the replacement elements.</param>
            /// <param name="sourceIndex">The zero-based index in <paramref name="source"/> at which copying begins.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid.</param>
            /// <returns>This node if it is writable, or a writable copy if it is frozen.</returns>
            /// <remarks>Replacing elements preserves the size and offset of each child.</remarks>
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
            /// <summary>Replaces a range of elements in this leaf with elements from an array.</summary>
            /// <param name="index">The zero-based index of the first element to replace in this leaf.</param>
            /// <param name="source">The array containing the replacement elements.</param>
            /// <param name="sourceIndex">The zero-based index in <paramref name="source"/> at which copying begins.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid.</param>
            /// <returns>This leaf if it is writable, or a writable copy if it is frozen.</returns>
            internal Node WriteLeaf(int index, T[] source, int sourceIndex, int count)
            {
                LeafNode result = AsMutable();
                CopyArray(source, sourceIndex, count, ref result._data, index);
                return result;
            }
        }
    }
}
