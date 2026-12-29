// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;

    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
            internal static readonly Node Empty = new EmptyNode();

            internal TreeSpan Span => new TreeSpan(0, Count);

            internal abstract int Count
            {
                get;
            }

            internal abstract LeafNode? FirstLeaf
            {
                get;
            }

            internal abstract Node? FirstChild
            {
                get;
            }

            internal abstract bool IsFrozen
            {
                get;
            }

            internal abstract T this[int index]
            {
                get;
            }

            internal abstract void Freeze();

            /// <summary>Copies the writable nodes along the paths to the elements to sort.</summary>
            /// <param name="span">The nonempty range to sort, relative to the start of this node.</param>
            /// <returns>A root that allows the caller to sort the range without changing the original tree.</returns>
            /// <remarks>
            /// Frozen nodes can be shared because the sort copies them before writing to them.
            /// The two trees can also share writable nodes outside the range. If a comparison
            /// modifies the builder, the caller must discard the working tree.
            /// </remarks>
            internal virtual Node CopyWritableSortRange(TreeSpan span) => this;

            internal abstract Node SetItem(int index, T value, bool freeze = false);

#if NETFRAMEWORK
            internal abstract Node SetItemAndFreeze(int index, T value);
#endif

            internal static Node Add(Node root, T item, bool freeze = false)
            {
                _ = checked(root.Count + 1);
                Node updated = root.Append(item, freeze, out bool split);
                return split ? GrowRoot(root, updated, freeze) : updated;
            }

            internal static Node Insert(Node root, int index, T item, bool freeze = false)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (index > root.Count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                if (index == root.Count)
                    return Add(root, item, freeze);

                _ = checked(root.Count + 1);
                (Node newRoot, Node? splitNode) = root.Insert(index, item, freeze);
                if (splitNode == null)
                    return newRoot;

                Debug.Assert(newRoot != null, $"Assertion failed: {nameof(newRoot)} != null");
                Debug.Assert(splitNode != null, $"Assertion failed: {nameof(splitNode)} != null");
                Debug.Assert(newRoot.Count + splitNode.Count > default(FixedArray8<int>).Length, $"Assertion failed: {nameof(newRoot)}.Count + {nameof(splitNode)}.Count > default(FixedArray8<int>).Length");
                return GrowRoot(newRoot, splitNode, freeze);
            }

            private static Node GrowRoot(Node left, Node right, bool freeze)
            {
                var result = new IndexNode(left, right);
                if (freeze)
                    result.FreezeAfterChildren();

                return result;
            }

            /// <summary>
            /// Inserts the elements of the specified collection into a tree at the specified index.
            /// </summary>
            /// <param name="root">The root of the destination tree.</param>
            /// <param name="index">The zero-based index at which to insert the elements.</param>
            /// <param name="collection">The collection of elements to insert.</param>
            /// <param name="destination">
            /// The builder that owns <paramref name="root"/>, or <see langword="null"/> for an immutable list.
            /// </param>
            /// <returns>The root of the resulting tree, or <paramref name="root"/> if the collection is empty.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="collection"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is less than zero or greater than <c>root.Count</c>.
            /// </exception>
            /// <exception cref="InvalidOperationException">
            /// The destination builder was modified while enumerating <paramref name="collection"/>.
            /// </exception>
            /// <exception cref="OverflowException">The resulting number of elements exceeds <see cref="int.MaxValue"/>.</exception>
            /// <remarks>
            /// An immutable tree list or a snapshot of a builder can supply whole subtrees. Other sources
            /// are read once in sequence order. The caller must freeze the result before publishing it
            /// as an immutable list.
            /// </remarks>
            internal static Node InsertRange(Node root, int index, IEnumerable<T> collection, Builder? destination = null)
            {
                ArgumentNullException.ThrowIfNull(collection);
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (index > root.Count)
                    throw new ArgumentOutOfRangeException();

                if (collection is ImmutableTreeList<T> list)
                    return InsertTree(root, index, list._root);

                if (collection is Builder builder)
                    return InsertTree(root, index, builder);

                // A short array already supplies every item of the result leaf. Copy it directly,
                // including for wide values that would otherwise require a heap-backed tail buffer.
                if (root == Empty && collection is T[] array && array.Length <= LeafNode.Capacity)
                    return array.Length == 0 ? root : LeafNode.ReadArrayLeaf(array, 0, array.Length);

                return UseStackRangeBuffers
                    ? ReadAndInsertSequence<InlineRangeBuffer>(root, index, collection, destination)
                    : ReadAndInsertSequence<HeapRangeBuffer>(root, index, collection, destination);
            }

            /// <summary>
            /// Buffers a sequence for the specified insertion point and inserts it into the tree.
            /// </summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="root">The root of the destination tree.</param>
            /// <param name="index">
            /// The zero-based index at which to insert the elements. The index must be between zero and
            /// <c>root.Count</c>, inclusive.
            /// </param>
            /// <param name="collection">The sequence of elements to insert.</param>
            /// <param name="destination">
            /// The builder that owns <paramref name="root"/>, or <see langword="null"/> for an immutable list.
            /// </param>
            /// <returns>The root of the resulting tree, or <paramref name="root"/> if the sequence is empty.</returns>
            /// <exception cref="InvalidOperationException">
            /// The destination builder was modified while enumerating <paramref name="collection"/>.
            /// </exception>
            /// <exception cref="OverflowException">The resulting number of elements exceeds <see cref="int.MaxValue"/>.</exception>
            /// <remarks>
            /// The caller selects the buffer type before entering this method so that a large element type
            /// does not require space for inline buffers in the caller's stack frame.
            /// </remarks>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node ReadAndInsertSequence<TBuffer>(Node root, int index, IEnumerable<T> collection, Builder? destination)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                (LeafNode? leaf, int offset) = GetSequenceInsertionPoint(root, index);
                int prefixLength = leaf == null ? 0 : LeafNode.Capacity - offset;
                int version = destination?.Version ?? 0;
                LeafNode.ReadRange(collection, int.MaxValue - root.Count, prefixLength, out PreparedRange<TBuffer> range);

                // Even disposing the source enumerator can modify the builder. Check before using the saved insertion point.
                if (destination != null && destination.Version != version)
                    throw new InvalidOperationException("The builder was modified while enumerating the source collection.");

                return InsertSequence(root, index, ref range, leaf, offset);
            }

            internal static Node RemoveAt(Node root, int index, bool freeze = false)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (index >= root.Count)
                    throw new ArgumentOutOfRangeException();

                if (index == root.Count - 1)
                {
                    if (index == 0)
                        return Empty;

                    root = root.RemoveLast(freeze);
                }
                else
                {
                    (root, _) = root.RemoveAt(index, null, freeze);
                }

                while (root.FirstChild != null && ((IndexNode)root).NodeCount == 1)
                {
                    root = root.FirstChild;
                }

                return root;
            }

            internal static Node RemoveRange(Node root, int index, int count)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > root.Count - count)
                    throw new ArgumentException();

                if (count == root.Count)
                    return Empty;

                if (count == 0)
                    return root;
                if (count == 1)
                    return RemoveAt(root, index);
                if (index == 0)
                    return Slice(root, count, root.Count - count);
                if (count <= LeafNode.Capacity)
                {
                    // Reuse the writable path across short removals. Working backwards also
                    // lets a suffix use the dedicated last-item removal for every item.
                    for (int i = index + count - 1; i >= index; i--)
                        root = RemoveAt(root, i);

                    return root;
                }

                if (index == root.Count - count)
                    return Slice(root, 0, index);

                return TreePart.RemoveRange(root, GetHeight(root), index, count);
            }

            /// <summary>Removes all elements of a frozen tree that satisfy the specified predicate.</summary>
            /// <param name="root">The frozen root of the source tree, or <see cref="Empty"/> for an empty tree.</param>
            /// <param name="match">The predicate to apply once to each element in list order.</param>
            /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
            /// <returns>
            /// The root of the resulting tree, or <paramref name="root"/> if no elements match.
            /// The caller must freeze the result before publishing it as an immutable list.
            /// </returns>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            internal static Node RemoveAll(Node root, Predicate<T> match, Builder? builder)
            {
                Debug.Assert(root.IsFrozen, "Writable builders publish each point removal from their own loop.");
                var predicate = new RemovalPredicate(match, builder);
                if (root is IndexNode)
                    return RemoveAllFrozen(root, predicate);

                return RemoveAllFromLeaf(root, predicate);
            }

            /// <summary>Removes matching elements from a tree with at most one leaf.</summary>
            /// <param name="root">The frozen source leaf, or <see cref="Empty"/> for an empty tree.</param>
            /// <param name="match">The predicate to apply once to each element in list order.</param>
            /// <returns>The remaining leaf, or <see cref="Empty"/> if no elements remain.</returns>
            /// <remarks>
            /// Keeping this method separate avoids reserving stack space for the predicate's argument
            /// when processing a multilevel tree.
            /// </remarks>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node RemoveAllFromLeaf(Node root, in RemovalPredicate match)
            {
                int index = 0;
                while (root is LeafNode leaf && index < leaf.Count)
                {
                    if (match.Invoke(in leaf.GetItemReference(index)))
                        root = RemoveAt(root, index);
                    else
                        index++;
                }

                return root;
            }

            internal static Node TrimExcess(Node root)
            {
                (Node newRoot, Node? mustBeNull) = root.TrimExcessImpl(null);
                Debug.Assert(mustBeNull == null, $"Assertion failed: {nameof(mustBeNull)} == null");
                while (newRoot.FirstChild != null && ((IndexNode)newRoot).NodeCount == 1)
                {
                    newRoot = newRoot.FirstChild;
                }

                return newRoot;
            }

            internal abstract (LeafNode leafNode, int offset) GetLeafNode(int index);

            /// <summary>Gets a read-only reference to an element in this subtree.</summary>
            /// <param name="index">The zero-based index relative to this node.</param>
            /// <returns>A reference to the element's slot in its leaf.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is negative or greater than or equal to <see cref="Count"/>.
            /// </exception>
            internal ref readonly T ItemRef(int index)
            {
                if ((uint)index >= (uint)Count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                (LeafNode leaf, int offset) = GetLeafNode(index);
                return ref leaf.GetItemReference(offset);
            }

            /// <summary>Reverses the order of the elements in the specified range of this node.</summary>
            /// <param name="span">The range to reverse, relative to the start of this node.</param>
            /// <returns>
            /// This node if the range contains fewer than two elements, or the writable root of the
            /// resulting tree otherwise.
            /// </returns>
            /// <remarks>
            /// The reversal updates writable nodes in place and copies frozen nodes along the affected paths.
            /// The caller must freeze the result before publishing it as an immutable list.
            /// </remarks>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal Node Reverse(TreeSpan span)
            {
                if (span.Count < 2)
                    return this;

                return span.Count >= 2 * LeafNode.Capacity && CanUseReverseBuffer()
                    ? ReverseBlocks(this, span)
                    : ReverseByIndex(span);
            }

            /// <summary>Reverses a range by swapping individual elements at opposite ends.</summary>
            /// <param name="span">The range of at least two elements to reverse, relative to the start of this node.</param>
            /// <returns>The root of the tree with the range reversed. A writable root is updated in place.</returns>
            /// <remarks>
            /// Keeping the swap loop separate avoids reserving stack space for temporary values of
            /// type <typeparamref name="T"/> when the reversal does not require individual swaps.
            /// </remarks>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private Node ReverseByIndex(TreeSpan span)
            {
                Node newNode = this;
                int firstIndex = span.Start;
                int lastIndex = firstIndex + span.Count - 1;
                while (lastIndex > firstIndex)
                {
                    T temp = newNode[firstIndex];
                    newNode = newNode.SetItem(firstIndex, newNode[lastIndex]);
                    newNode = newNode.SetItem(lastIndex, temp);
                    firstIndex++;
                    lastIndex--;
                }

                return newNode;
            }

            /// <summary>Searches a range of this node in forward order for the specified value.</summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="span">The range to search, relative to the start of this node.</param>
            /// <param name="equalityComparer">
            /// The comparer that receives <paramref name="item"/> first and the current element second.
            /// </param>
            /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
            /// <returns>The zero-based index of the first match in this node, or -1 if no element matches.</returns>
            /// <exception cref="InvalidOperationException">The comparison modified the builder.</exception>
            internal abstract int IndexOf(in T item, TreeSpan span, IEqualityComparer<T> equalityComparer, Builder? builder);

            /// <summary>Searches a range of this node in reverse order for the specified value.</summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="span">The range to search, relative to the start of this node.</param>
            /// <param name="equalityComparer">
            /// The comparer that receives <paramref name="item"/> first and the current element second.
            /// </param>
            /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
            /// <returns>The zero-based index of the last match in this node, or -1 if no element matches.</returns>
            /// <exception cref="InvalidOperationException">The comparison modified the builder.</exception>
            internal abstract int LastIndexOf(in T item, TreeSpan span, IEqualityComparer<T> equalityComparer, Builder? builder);

            // When the rightmost path is full, the original node remains unchanged.
            // The returned node is then its new right sibling.
            internal abstract Node Append(T item, bool freeze, out bool split);

            internal abstract (Node currentNode, Node? splitNode) Insert(int index, T item, bool freeze = false);

            internal abstract Node RemoveLast(bool freeze = false);

            internal abstract (Node currentNode, Node? nextNode) RemoveAt(int index, Node? nextNode, bool freeze = false);

            internal abstract Node Sort(TreeSpan span, IComparer<T> comparer);

            /// <summary>Searches a range of this node in forward order for a matching element.</summary>
            /// <param name="span">The range to search, relative to the start of this node.</param>
            /// <param name="match">The predicate to apply to each element until it returns <see langword="true"/>.</param>
            /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
            /// <returns>The zero-based index of the first match in this node, or -1 if no element matches.</returns>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            internal abstract int FindIndex(TreeSpan span, Predicate<T> match, Builder? builder);

            /// <summary>Searches a range of this node in reverse order for a matching element.</summary>
            /// <param name="span">The range to search, relative to the start of this node.</param>
            /// <param name="match">The predicate to apply to each element until it returns <see langword="true"/>.</param>
            /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
            /// <returns>The zero-based index of the last match in this node, or -1 if no element matches.</returns>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            internal abstract int FindLastIndex(TreeSpan span, Predicate<T> match, Builder? builder);

            /// <summary>Performs a binary search for a value in a sorted range of this node.</summary>
            /// <param name="span">The range to search, relative to the start of this node.</param>
            /// <param name="item">The value to locate.</param>
            /// <param name="comparer">The comparer that defines the sort order of the range.</param>
            /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
            /// <returns>
            /// The zero-based index of a matching element in this node, or the bitwise complement
            /// of the insertion index if no element matches.
            /// </returns>
            /// <exception cref="InvalidOperationException">
            /// A comparison modified the builder, or a comparison at a child boundary threw an exception.
            /// </exception>
            internal abstract int BinarySearch(TreeSpan span, T item, IComparer<T> comparer, Builder? builder);

            /// <summary>Converts the elements of this subtree in list order.</summary>
            /// <typeparam name="TOutput">The type of the converted elements.</typeparam>
            /// <param name="converter">The function to apply once to each element.</param>
            /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
            /// <returns>A frozen subtree with the same shape and the converted elements in the same positions.</returns>
            /// <exception cref="InvalidOperationException">The converter modified the builder.</exception>
            internal abstract ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter, Builder? builder);

            internal abstract (Node currentNode, Node? nextNode) TrimExcessImpl(Node? nextNode);

            internal abstract void Validate(ValidationRules rules, Node? nextNode);

            private sealed class EmptyNode : Node
            {
                internal override int Count => 0;

                internal override LeafNode? FirstLeaf => null;

                internal override Node? FirstChild => null;

                internal override bool IsFrozen => true;

                [ExcludeFromCodeCoverage]
                internal override T this[int index]
                {
                    get
                    {
                        throw ExceptionUtilities.Unreachable;
                    }
                }

                internal override void Freeze()
                {
                }

                [ExcludeFromCodeCoverage]
                internal override Node SetItem(int index, T value, bool freeze = false)
                {
                    throw ExceptionUtilities.Unreachable;
                }

#if NETFRAMEWORK
                [ExcludeFromCodeCoverage]
                internal override Node SetItemAndFreeze(int index, T value)
                {
                    throw ExceptionUtilities.Unreachable;
                }
#endif

                [ExcludeFromCodeCoverage]
                internal override (LeafNode leafNode, int offset) GetLeafNode(int index)
                {
                    throw ExceptionUtilities.Unreachable;
                }

                /// <inheritdoc/>
                internal override int IndexOf(in T item, TreeSpan span, IEqualityComparer<T> equalityComparer, Builder? builder)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                    return -1;
                }

                /// <inheritdoc/>
                [ExcludeFromCodeCoverage]
                internal override int LastIndexOf(in T item, TreeSpan span, IEqualityComparer<T> equalityComparer, Builder? builder)
                {
                    throw ExceptionUtilities.Unreachable;
                }

                internal override Node Append(T item, bool freeze, out bool split)
                {
                    split = false;
                    return LeafNode.CreateSingleton(item, freeze);
                }

                [ExcludeFromCodeCoverage]
                internal override (Node currentNode, Node? splitNode) Insert(int index, T item, bool freeze = false)
                {
                    throw ExceptionUtilities.Unreachable;
                }

                [ExcludeFromCodeCoverage]
                internal override Node RemoveLast(bool freeze = false)
                {
                    throw ExceptionUtilities.Unreachable;
                }

                [ExcludeFromCodeCoverage]
                internal override (Node currentNode, Node? nextNode) RemoveAt(int index, Node? nextNode, bool freeze = false)
                {
                    throw ExceptionUtilities.Unreachable;
                }

                internal override Node Sort(TreeSpan span, IComparer<T> comparer)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                    return this;
                }

                /// <inheritdoc/>
                internal override int FindIndex(TreeSpan span, Predicate<T> match, Builder? builder)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                    return -1;
                }

                /// <inheritdoc/>
                internal override int FindLastIndex(TreeSpan span, Predicate<T> match, Builder? builder)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                    return -1;
                }

                /// <inheritdoc/>
                internal override int BinarySearch(TreeSpan span, T item, IComparer<T> comparer, Builder? builder)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                    return ~0;
                }

                /// <inheritdoc/>
                internal override ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter, Builder? builder)
                {
                    return ImmutableTreeList<TOutput>.Node.Empty;
                }

                internal override (Node currentNode, Node? nextNode) TrimExcessImpl(Node? nextNode)
                {
                    Debug.Assert(nextNode == null, $"Assertion failed: {nameof(nextNode)} == null");

                    return (this, null);
                }

                internal override void Validate(ValidationRules rules, Node? nextNode)
                {
                    Debug.Assert(this == Empty, $"Assertion failed: this == {nameof(Empty)}");
                    Debug.Assert(nextNode == null, $"Assertion failed: {nameof(nextNode)} == null");
                }
            }
        }
    }
}
