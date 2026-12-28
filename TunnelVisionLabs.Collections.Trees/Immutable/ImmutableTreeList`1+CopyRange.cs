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
            /// <summary>
            /// <see langword="true"/> if <typeparamref name="T"/> is a sealed reference type eligible
            /// for <see cref="LeafNode.CopyShortReferences"/>, or <see langword="false"/> otherwise.
            /// </summary>
            /// <remarks>COM objects and remoting proxies can invoke user code during an array store.</remarks>
            internal static readonly bool IsSealedManagedReference = typeof(T).IsSealed && !typeof(T).IsValueType
                && !typeof(T).IsImport && !typeof(T).IsCOMObject && !typeof(MarshalByRefObject).IsAssignableFrom(typeof(T));
#elif NETSTANDARD
            /// <summary>
            /// <see langword="true"/> if <typeparamref name="T"/> is <see cref="string"/>, or
            /// <see langword="false"/> otherwise.
            /// </summary>
            /// <remarks>
            /// The portable build limits the single-leaf reference copy to strings because storing
            /// a string cannot invoke a user-defined cast callback on any supported runtime.
            /// </remarks>
            internal static readonly bool IsSealedManagedReference = typeof(T) == typeof(string);
#endif

#if NETFRAMEWORK || NETSTANDARD
            /// <summary>
            /// <see langword="true"/> if <typeparamref name="T"/> is a value type whose managed size
            /// is at most 256 bytes, or <see langword="false"/> otherwise.
            /// </summary>
            internal static readonly bool IsShortValueType = typeof(T).GetTypeInfo().IsValueType && Unsafe.SizeOf<T>() <= 256;
#endif

            /// <summary>
            /// <see langword="true"/> if storing an element in an array of <typeparamref name="T"/>
            /// may invoke a cast callback, or <see langword="false"/> otherwise.
            /// </summary>
            private static readonly bool CheckedElement = CanInvokeCastCallback(typeof(T));

            /// <summary>Determines whether to copy a range using individual indexed reads.</summary>
            /// <param name="root">The root of the source tree.</param>
            /// <param name="count">The positive number of elements to copy.</param>
            /// <returns>
            /// <see langword="true"/> to read each element by index, or <see langword="false"/>
            /// to let <see cref="CopyTypedRange"/> select a strategy based on the destination array.
            /// </returns>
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

            /// <summary>Copies a range from an immutable tree by reading each element by index.</summary>
            /// <param name="root">The root of the source tree.</param>
            /// <param name="index">The zero-based index of the first element to copy.</param>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index in <paramref name="array"/> at which copying begins.</param>
            /// <param name="count">The number of elements to copy. Both ranges must be valid.</param>
            /// <remarks>
            /// Keeping by-value reads in a separate method avoids reserving stack space for large
            /// elements when the .NET Core 3.0 debug JIT compiles the caller.
            /// </remarks>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void CopyIndexedRange(Node root, int index, T[] array, int arrayIndex, int count)
            {
                for (int i = 0; i < count; i++)
                    array[arrayIndex + i] = root[index + i];
            }

            /// <summary>Copies a range from a builder by reading each element by index.</summary>
            /// <param name="builder">The source builder.</param>
            /// <param name="index">The zero-based index of the first element to copy.</param>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index in <paramref name="array"/> at which copying begins.</param>
            /// <param name="count">The number of elements to copy. Both ranges must be valid on entry.</param>
            /// <remarks>
            /// Each read observes any changes a cast callback made to the builder during the preceding store.
            /// If a read or store fails, the elements already copied remain in the destination.
            /// </remarks>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void CopyIndexedRange(Builder builder, int index, T[] array, int arrayIndex, int count)
            {
                for (int i = 0; i < count; i++)
                    array[arrayIndex + i] = builder[index + i];
            }

            /// <summary>Copies a range to a typed array using the checks required by its runtime type.</summary>
            /// <param name="root">The root of the source tree when copying begins.</param>
            /// <param name="index">The zero-based index of the first element to copy.</param>
            /// <param name="array">The destination array, which may have a more specific element type.</param>
            /// <param name="arrayIndex">The zero-based index in <paramref name="array"/> at which copying begins.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid on entry.</param>
            /// <param name="builder">
            /// The builder that owns <paramref name="root"/>, or <see langword="null"/> for an immutable list.
            /// </param>
            /// <remarks>
            /// An array store can invoke user code even when the array's element type is exactly
            /// <typeparamref name="T"/>. If the store can modify the builder, subsequent reads must
            /// observe those changes.
            /// </remarks>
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

            /// <summary>Copies all elements of a tree to a one-dimensional array in list order.</summary>
            /// <param name="root">
            /// A read-only reference to the list's or builder's root field. A builder can replace the
            /// root during a conversion.
            /// </param>
            /// <param name="array">The zero-based destination array.</param>
            /// <param name="arrayIndex">The starting index in <paramref name="array"/> with room for the original count.</param>
            /// <remarks>
            /// When a store requires conversion, <c>Array.SetValue</c> preserves the runtime's
            /// conversion rules. A failed store leaves the preceding elements in place.
            /// After each leaf, the copy reads <paramref name="root"/> again to account for changes
            /// made by cast callbacks.
            /// </remarks>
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

            /// <summary>Copies a range using individual array stores that check each element's type.</summary>
            /// <param name="root">The root of the source tree when copying begins.</param>
            /// <param name="index">The zero-based index of the first element to copy.</param>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index of the first destination element.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid on entry.</param>
            /// <param name="builder">
            /// The source builder to read if a store can invoke a cast callback, or <see langword="null"/>
            /// for an immutable list.
            /// </param>
            /// <remarks>
            /// The runtime element type of a covariant array determines whether a store can invoke
            /// user code. A failed store leaves the elements already copied in the destination.
            /// </remarks>
            private static void CopyCheckedRange(Node root, int index, T[] array, int arrayIndex, int count, Builder? builder)
            {
                if (builder != null && CanInvokeCastCallback(array.GetType().GetElementType()!))
                {
                    builder.CopyToCheckedArray(index, array, arrayIndex, count);
                    return;
                }

                CopyRange(root, index, array, arrayIndex, count, exact: false);
            }

            /// <summary>Determines whether an array store can invoke user code to check a cast.</summary>
            /// <param name="elementType">The element type of the destination array.</param>
            /// <returns>
            /// <see langword="true"/> if a cast to <paramref name="elementType"/> may invoke user code
            /// on a supported runtime, or <see langword="false"/> otherwise.
            /// </returns>
            /// <remarks>
            /// Interface casts can invoke user code. Builds that can run on .NET Framework also
            /// account for casts involving remoting proxies.
            /// </remarks>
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

            /// <summary>Attempts to copy a tree to a vector of <typeparamref name="T"/>.</summary>
            /// <param name="root">The nonempty source tree.</param>
            /// <param name="array">The destination array, whose element type must be exactly <typeparamref name="T"/>.</param>
            /// <param name="arrayIndex">The zero-based starting index of a destination range large enough for the tree.</param>
            /// <returns>
            /// <see langword="true"/> if the elements were copied, or <see langword="false"/> if
            /// <paramref name="array"/> is not a vector and was left unchanged.
            /// </returns>
            /// <remarks>
            /// The caller rules out cast callbacks and checks the element type before calling this
            /// method. Keeping the vector cast here lets other destinations accept values of types
            /// too large for the runtime to construct a <c>T[]</c>.
            /// </remarks>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TryCopyVector(Node root, Array array, int arrayIndex)
            {
                if (!(array is T[] typed))
                    return false;

                CopyRange(root, 0, typed, arrayIndex, root.Count, exact: true);
                return true;
            }

            /// <summary>Copies a nonempty subtree to an object array in list order, boxing values as needed.</summary>
            /// <param name="root">The root of the subtree to copy.</param>
            /// <param name="array">The destination array, whose runtime type must be exactly <c>object[]</c>.</param>
            /// <param name="arrayIndex">The zero-based starting index of a destination range large enough for the subtree.</param>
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

            /// <summary>Copies a range from a tree to a typed array one leaf at a time.</summary>
            /// <param name="root">The root of the source tree, which must remain valid throughout the copy.</param>
            /// <param name="index">The zero-based index of the first element to copy.</param>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index of the first destination element.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid.</param>
            /// <param name="exact">
            /// For builds targeting .NET 8 or later, <see langword="true"/> to copy directly to an
            /// exact <c>T[]</c> without cast callbacks, or <see langword="false"/> to check each store.
            /// Earlier targets ignore this parameter.
            /// </param>
            /// <remarks>
            /// The copy follows sibling leaves within a parent. When the next leaf is outside the
            /// cached parent, the copy locates it by its index in the tree.
            /// </remarks>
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
            /// <summary>Copies the elements of this leaf to an array using the runtime's conversion rules.</summary>
            /// <param name="array">The zero-based, one-dimensional destination array.</param>
            /// <param name="index">The starting index in <paramref name="array"/>.</param>
            /// <remarks>
            /// The copy uses the leaf's count on entry. If a conversion fails, the elements preceding
            /// the failed store remain in the destination.
            /// </remarks>
            internal void CopyToArray(Array array, int index) => _data.CopyTo(0, array, index, _count);

#if NETFRAMEWORK || NETSTANDARD
            /// <summary>Attempts to copy a leaf of small value types to a typed or reference array.</summary>
            /// <param name="array">The destination array.</param>
            /// <param name="index">The nonnegative index in <paramref name="array"/> at which copying begins.</param>
            /// <returns>
            /// <see langword="true"/> if the elements were copied, or <see langword="false"/> if the
            /// array type or available space requires the caller to use the general copy path.
            /// A return value of <see langword="false"/> leaves the array unchanged.
            /// </returns>
            /// <remarks>
            /// The caller verifies <see cref="Node.IsShortValueType"/> before entering this method.
            /// Keeping the <c>T[]</c> cast here allows the caller to handle larger types that cannot
            /// be array elements. A conversion failure propagates and leaves earlier stores intact.
            /// </remarks>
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

            /// <summary>Copies a leaf of sealed reference types to a one-dimensional array.</summary>
            /// <param name="array">The zero-based destination array.</param>
            /// <param name="index">The starting index of a destination range large enough for this leaf.</param>
            /// <remarks>
            /// The caller verifies <see cref="Node.IsSealedManagedReference"/>. If the first element
            /// is <see langword="null"/> or has a different runtime type, its conversion cannot
            /// establish that subsequent elements are compatible with the destination.
            /// </remarks>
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

            /// <summary>Copies all elements of this leaf to an object array, boxing values as needed.</summary>
            /// <param name="array">The destination array, whose runtime type must be exactly <c>object[]</c>.</param>
            /// <param name="arrayIndex">The zero-based starting index of a destination range large enough for this leaf.</param>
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

            /// <summary>Copies consecutive elements from this leaf to a typed array.</summary>
            /// <param name="index">The zero-based index of the first element to copy in this leaf.</param>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index of the first destination element.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid.</param>
            /// <param name="exact">
            /// For builds targeting .NET 8 or later, <see langword="true"/> to copy directly to an
            /// exact <c>T[]</c> without cast callbacks, or <see langword="false"/> to check each store.
            /// Earlier targets ignore this parameter.
            /// </param>
            /// <remarks>
            /// The caller verifies the destination type before allowing a bulk copy. Individual
            /// stores preserve the elements already written if a later element is incompatible.
            /// </remarks>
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

            /// <summary>Copies a segment of this leaf using individual typed array stores.</summary>
            /// <param name="index">The zero-based index of the first element to copy in this leaf.</param>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index of the first destination element.</param>
            /// <param name="count">The positive number of elements to copy. Both ranges must be valid.</param>
            /// <exception cref="ArrayTypeMismatchException">An element cannot be stored in the destination array.</exception>
            /// <remarks>
            /// Separating individual stores from the span copy avoids reserving stack space for a
            /// temporary value of type <typeparamref name="T"/> when copying large elements in bulk.
            /// </remarks>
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
            /// <summary>Copies this leaf to a reference array, checking the conversion on the first store.</summary>
            /// <param name="array">The destination reference array.</param>
            /// <param name="index">The zero-based starting index of a destination range large enough for this leaf.</param>
            /// <param name="first">The first element of this leaf, already boxed if necessary. It must be non-null.</param>
            /// <remarks>
            /// The caller ensures that all non-null elements have the same runtime type.
            /// <c>Array.SetValue</c> performs the first store so that an incompatible
            /// array produces the same exception as the general copy path.
            /// </remarks>
            private void CopyReferenceArray(object?[] array, int index, object first)
            {
                array.SetValue(first, index);
                for (int i = 1; i < _count; i++)
                    array[index + i] = GetItemReference(i);
            }
#endif
        }
    }
}
