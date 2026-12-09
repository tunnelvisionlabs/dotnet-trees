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
#if NETFRAMEWORK
            // Legacy reference-array stores can reenter user code through COM or remoting.
            internal static readonly bool IsSealedManagedReference = typeof(T).IsSealed && !typeof(T).IsValueType
                && !typeof(T).IsImport && !typeof(T).IsCOMObject && !typeof(MarshalByRefObject).IsAssignableFrom(typeof(T));
#elif NETSTANDARD
            // Strings have no user-defined cast callbacks on any runtime loading this assembly.
            internal static readonly bool IsSealedManagedReference = typeof(T) == typeof(string);
#endif

#if NETFRAMEWORK || NETSTANDARD
            internal static readonly bool IsShortValueType = typeof(T).GetTypeInfo().IsValueType && Unsafe.SizeOf<T>() <= 256;
#endif

            private static readonly bool CheckedElement = CanInvokeCastCallback(typeof(T));

            internal static bool UseIndexedCopy(Node root, int count)
            {
#if NETCOREAPP3_0_OR_GREATER || NETSTANDARD
                // Indexed reads return T by value. Use the span path even for one large item.
                if (Unsafe.SizeOf<T>() > 256)
                    return false;
#endif

                // A pair of indexed reads avoids setting up a cursor at a parent boundary.
                // Older targets also copy a single leaf element by element.
#if NET8_0_OR_GREATER
                return count <= 2;
#else
                return count <= 2 || root is LeafNode;
#endif
            }

            // Keep by-value reads out of the dispatch method. The .NET Core 3.0 debug JIT
            // reserves space for their temporaries even when the branch is never taken.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void CopyIndexedRange(Node root, int index, T[] array, int arrayIndex, int count)
            {
                for (int i = 0; i < count; i++)
                    array[arrayIndex + i] = root[index + i];
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void CopyIndexedRange(Builder builder, int index, T[] array, int arrayIndex, int count)
            {
                for (int i = 0; i < count; i++)
                    array[arrayIndex + i] = builder[index + i];
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void CopyTypedRange(Node root, int index, T[] array, int arrayIndex, int count, Builder? builder)
            {
#if NET8_0_OR_GREATER
                if (array.GetType() == typeof(T[]) && !CheckedElement)
#else
                // Scalar stores already check the destination. A callback also needs live builder reads.
                if (builder == null || (typeof(T) != typeof(object) && !CheckedElement))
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
                if (!CheckedElement && destinationType.GetElementType() == typeof(T) && TryCopyVector(root, array, arrayIndex))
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
                if (builder != null && CanInvokeCastCallback(array.GetType().GetElementType()!))
                {
                    builder.CopyToCheckedArray(index, array, arrayIndex, count);
                    return;
                }

                CopyRange(root, index, array, arrayIndex, count, exact: false);
            }

            private static bool CanInvokeCastCallback(Type elementType)
            {
                TypeInfo type = elementType.GetTypeInfo();
#if NETSTANDARD1_1
                // This contract has no MarshalByRefObject. Allow for remoting class proxies
                // when this library runs on .NET Framework.
                return type.IsInterface || (type.IsClass && elementType != typeof(object) && elementType != typeof(string));
#elif NETFRAMEWORK || NETSTANDARD
                return type.IsInterface || typeof(MarshalByRefObject).GetTypeInfo().IsAssignableFrom(type);
#else
                return type.IsInterface;
#endif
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

#if NETFRAMEWORK || NETSTANDARD
            // Only small value types enter this method. Keep T[] out of the dispatcher's JIT compilation.
            [MethodImpl(MethodImplOptions.NoInlining)]
            internal bool TryCopyShortValues(Array array, int index)
            {
                var references = array as object?[];
                if (references == null && !ReferenceEquals(array.GetType(), typeof(T[])))
                    return false;

                int count = _count;
                if (array.Length - index < count)
                    return false;
                if (count == 0)
                    return true;

                if (references != null)
                {
                    object? first = _data.Item0;
                    if (count == 1)
                        references.SetValue(first, index);
                    else if (first == null)
                        CopyToArray(array, index);
                    else
                        CopyReferenceArray(references, index, first);

                    return true;
                }

                // The identity check excludes same-width primitive and enum arrays.
                var typed = Unsafe.As<T[]>(array);
                typed[index] = _data.Item0;
                if (count > 1)
                {
                    typed[index + 1] = _data.Item1;
                    for (int i = 2; i < count; i++)
                        typed[index + i] = GetItemReference(i);
                }

                return true;
            }

            internal void CopyShortReferences(Array array, int index)
            {
                int count = _count;
                if (count <= 2)
                {
                    if (count > 0)
                        array.SetValue(_data.Item0, index);
                    if (count == 2)
                        array.SetValue(_data.Item1, index + 1);
                    return;
                }

                if (!(array is object?[] references))
                {
                    CopyToArray(array, index);
                    return;
                }

                // Array and delegate variance can give a sealed T a different runtime type.
                object? first = _data.Item0;
                if (first == null || first.GetType() != typeof(T))
                {
                    CopyToArray(array, index);
                    return;
                }

                CopyReferenceArray(references, index, first);
            }
#endif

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
                    ReadOnlySpan<T> items = _data;

                    // Dispatch already verified the exact array type for every leaf in this copy.
                    Span<T> destination = MemoryMarshal.CreateSpan(ref MemoryMarshal.GetArrayDataReference(array), array.Length);
                    if (count == 1)
                    {
                        items.Slice(index, 1).CopyTo(destination.Slice(arrayIndex, 1));
                        return;
                    }

                    items.Slice(index, count).CopyTo(destination.Slice(arrayIndex, count));
                    return;
                }
#elif NETCOREAPP3_0 || NETSTANDARD
                if (Unsafe.SizeOf<T>() > 256)
                {
                    // The 3.0 JIT can copy directly between byrefs without a wide stack temporary.
                    Span<T> destination = array.AsSpan(arrayIndex, count);
                    for (int i = 0; i < count; i++)
                        destination[i] = GetItemReference(index + i);

                    return;
                }
#endif
#if NETCOREAPP3_0_OR_GREATER || NETSTANDARD
                CopyCheckedSegmentTo(index, array, arrayIndex, count);
            }

            // Keep the scalar T temporary out of the exact span copy's stack frame.
#if NETSTANDARD
            // Preserve inlining for ordinary elements; wide copies take the other branch.
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
            [MethodImpl(MethodImplOptions.NoInlining)]
#endif
            private void CopyCheckedSegmentTo(int index, T[] array, int arrayIndex, int count)
            {
#endif
                for (int i = 0; i < count; i++)
                    array[arrayIndex + i] = GetItemReference(index + i);
            }

#if NETFRAMEWORK || NETSTANDARD
            private void CopyReferenceArray(object?[] array, int index, object first)
            {
                // SetValue checks the first non-null box or exact sealed reference and preserves
                // its conversion exception. The same array accepts the remaining values of T.
                array.SetValue(first, index);
                for (int i = 1; i < _count; i++)
                    array[index + i] = GetItemReference(i);
            }
#endif
        }
    }
}
