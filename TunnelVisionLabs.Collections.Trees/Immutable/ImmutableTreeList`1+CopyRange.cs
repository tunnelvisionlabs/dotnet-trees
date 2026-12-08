// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Reflection;
    using System.Runtime.CompilerServices;
#if NET8_0_OR_GREATER
    using System.Runtime.InteropServices;
#endif

    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
            private static readonly bool InterfaceElement = typeof(T).GetTypeInfo().IsInterface;

            // A pair of indexed reads avoids setting up a cursor at a parent boundary.
            // Older targets also copy a single leaf element by element.
            internal static bool UseIndexedCopy(Node root, int count)
            {
#if NET8_0_OR_GREATER
                return count <= 2;
#else
                return count <= 2 || root is LeafNode;
#endif
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void CopyTypedRange(Node root, int index, T[] array, int arrayIndex, int count, Builder? builder)
            {
#if NET8_0_OR_GREATER
                if (array.GetType() == typeof(T[]) && !InterfaceElement)
#else
                // Every leaf store is checked on these targets. Only an object or interface
                // source can have an interface destination that calls back into the builder.
                if (builder == null || (typeof(T) != typeof(object) && !InterfaceElement))
#endif
                {
                    CopyRange(root, index, array, arrayIndex, count, exact: true);
                }
                else
                {
                    CopyCheckedRange(root, index, array, arrayIndex, count, builder);
                }
            }

            internal static void CopyToArray(in Node root, Array array, int arrayIndex)
            {
                if (root.Count == 0)
                    return;

                Type destinationType = array.GetType();
                if (!InterfaceElement && destinationType.GetElementType() == typeof(T) && TryCopyVector(root, array, arrayIndex))
                    return;

                if (destinationType == typeof(object[]))
                {
                    CopyToObjects(root, (object?[])array, arrayIndex);
                    return;
                }

                // Array.SetValue preserves conversion exceptions and the prefix already written.
                // Read the builder's root again after each leaf in case a cast callback changed it.
                int copied = 0;
                LeafNode? leaf = root.FirstLeaf;
                while (leaf != null)
                {
                    leaf.CopyToArray(array, arrayIndex + copied);
                    copied += leaf.Count;
                    if (copied >= root.Count)
                        break;

                    (leaf, _) = root.GetLeafNode(copied);
                }
            }

            private static void CopyCheckedRange(Node root, int index, T[] array, int arrayIndex, int count, Builder? builder)
            {
                if (builder != null && array.GetType().GetElementType()!.GetTypeInfo().IsInterface)
                {
                    builder.CopyToInterfaceArray(index, array, arrayIndex, count);
                    return;
                }

                CopyRange(root, index, array, arrayIndex, count, exact: false);
            }

            // The runtime cannot construct T[] for some large structs. Only enter this method
            // after observing an actual array with element type T, and require a vector for the fast path.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TryCopyVector(Node root, Array array, int arrayIndex)
            {
                if (!(array is T[] typed))
                    return false;

                CopyRange(root, 0, typed, arrayIndex, root.Count, exact: true);
                return true;
            }

            private static void CopyToObjects(Node root, object?[] array, int arrayIndex)
            {
                if (root is LeafNode leaf)
                {
                    leaf.CopyToObjects(array, arrayIndex);
                    return;
                }

                // Every item can be stored in an exact object[] without a conversion callback.
                var page = (IndexNode)root;
                for (int i = 0; i < page.NodeCount; i++)
                {
                    Node child = page.ChildAt(i);
                    CopyToObjects(child, array, arrayIndex);
                    arrayIndex += child.Count;
                }
            }

            private static void CopyRange(Node root, int index, T[] array, int arrayIndex, int count, bool exact)
            {
                if (root is LeafNode singleLeaf)
                {
                    singleLeaf.CopySegmentTo(index, array, arrayIndex, count, exact);
                    return;
                }

                var indexNode = (IndexNode)root;

                LeafNode leaf;
                int offset;
                IndexNode? parent = null;
                short slot = 0;

#if NET8_0_OR_GREATER
                // At a packed leaf boundary, GetLeafNode can descend directly to a first leaf.
                // For other starts, retain the parent so a short crossing can use its next child.
                if (index % LeafNode.Capacity == 0)
                {
                    (leaf, offset) = indexNode.GetLeafNode(index);
                }
                else
#endif
                {
                    leaf = indexNode.LocateLeaf(index, out offset, out parent, out int firstSlot);
                    slot = (short)firstSlot;
                }

                while (true)
                {
                    int size = Math.Min(count, leaf.Count - offset);
                    leaf.CopySegmentTo(offset, array, arrayIndex, size, exact);
                    count -= size;
                    if (count == 0)
                        return;

                    index += size;
                    arrayIndex += size;
                    offset = 0;
                    LeafNode? sibling = parent?.NextLeaf(ref slot);
                    if (sibling != null)
                    {
                        leaf = sibling;
                    }
                    else
                    {
                        leaf = indexNode.LocateLeaf(index, out offset, out parent, out int childSlot);
                        slot = (short)childSlot;
                    }
                }
            }
        }

        private sealed partial class LeafNode
        {
            internal void CopyToArray(Array array, int index) => _data.CopyTo(0, array, index, _count);

            internal void CopyToObjects(object?[] array, int arrayIndex)
            {
#if NET8_0_OR_GREATER
                Span<object?> destination = array.AsSpan(arrayIndex, _count);
                for (int i = 0; i < destination.Length; i++)
                    destination[i] = GetItemReference(i);
#else
                for (int i = 0; i < _count; i++)
                    array[arrayIndex + i] = GetItemReference(i);
#endif
            }

            internal void CopySegmentTo(int index, T[] array, int arrayIndex, int count, bool exact)
            {
#if NET8_0_OR_GREATER
                if (exact)
                {
                    if (count == 1)
                    {
                        array[arrayIndex] = GetItemReference(index);
                        return;
                    }

                    ReadOnlySpan<T> items = _data;

                    // Dispatch already verified the exact array type for every leaf in this copy.
                    Span<T> destination = MemoryMarshal.CreateSpan(ref MemoryMarshal.GetArrayDataReference(array), array.Length);
                    items.Slice(index, count).CopyTo(destination.Slice(arrayIndex, count));
                    return;
                }
#endif

                for (int i = 0; i < count; i++)
                    array[arrayIndex + i] = GetItemReference(index + i);
            }
        }
    }
}
