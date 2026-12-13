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

            /// <summary>Copies writable nodes in the sort range and shares frozen nodes.</summary>
            /// <param name="span">The portion of this node that the sort may change.</param>
            /// <returns>The private sort tree, with nodes outside the range frozen for sharing.</returns>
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

            internal static void ValidateInsertRange(Node root, int index, IEnumerable<T> collection)
            {
                ArgumentNullException.ThrowIfNull(collection);
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (index > root.Count)
                    throw new ArgumentOutOfRangeException();
            }

            internal static Node InsertRange(Node root, int index, IEnumerable<T> collection)
            {
                ValidateInsertRange(root, index, collection);
                if (collection is ImmutableTreeList<T> list)
                    return InsertTree(root, index, list._root);

                if (collection is Builder builder)
                    return InsertTree(root, index, builder);

                return ReadAndInsertSequence(root, index, collection);
            }

            internal static Node ReadAndInsertSequence(Node root, int index, IEnumerable<T> collection)
            {
                // A short array already supplies every item of the result leaf. Copy it directly,
                // including for wide values that would otherwise require a heap-backed tail buffer.
                if (root == Empty && collection is T[] array && array.Length <= LeafNode.Capacity)
                    return array.Length == 0 ? root : LeafNode.ReadArrayLeaf(array, 0, array.Length);

                return UseStackRangeBuffers
                    ? ReadAndInsertSequence<InlineRangeBuffer>(root, index, collection)
                    : ReadAndInsertSequence<HeapRangeBuffer>(root, index, collection);
            }

            // Choose the buffer type before entering the frame that contains the prepared range.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node ReadAndInsertSequence<TBuffer>(Node root, int index, IEnumerable<T> collection)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                (LeafNode? leaf, int offset) = GetSequenceInsertionPoint(root, index);
                int prefixLength = leaf == null ? 0 : LeafNode.Capacity - offset;
                LeafNode.ReadRange(collection, int.MaxValue - root.Count, prefixLength, out PreparedRange<TBuffer> range);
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

            internal static Node RemoveAll(Node root, Predicate<T> match)
            {
                Debug.Assert(root.IsFrozen, "Writable builders publish each point removal from their own loop.");
                if (root is IndexNode)
                    return RemoveAllFrozen(root, match);

                return RemoveAllFromLeaf(root, match);
            }

            // Keep the predicate's by-value argument off the multilevel removal path.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Node RemoveAllFromLeaf(Node root, Predicate<T> match)
            {
                int index = 0;
                while (root is LeafNode leaf && index < leaf.Count)
                {
                    if (match(leaf.GetItemReference(index)))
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

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal Node Reverse(TreeSpan span)
            {
                if (span.Count < 2)
                    return this;

                return span.Count >= 2 * LeafNode.Capacity && CanUseReverseBuffer()
                    ? ReverseBlocks(this, span)
                    : ReverseByIndex(span);
            }

            // The swap loop has by-value T temporaries that the other paths do not need.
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

            internal abstract int IndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer);

            internal abstract int LastIndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer);

            // When the rightmost path is full, the original node remains unchanged.
            // The returned node is then its new right sibling.
            internal abstract Node Append(T item, bool freeze, out bool split);

            internal abstract (Node currentNode, Node? splitNode) Insert(int index, T item, bool freeze = false);

            internal abstract Node RemoveLast(bool freeze = false);

            internal abstract (Node currentNode, Node? nextNode) RemoveAt(int index, Node? nextNode, bool freeze = false);

            internal abstract Node Sort(TreeSpan span, IComparer<T> comparer);

            internal abstract int FindIndex(TreeSpan span, Predicate<T> match);

            internal abstract int FindLastIndex(TreeSpan span, Predicate<T> match);

            internal abstract int BinarySearch(TreeSpan span, T item, IComparer<T> comparer);

            /// <summary>Converts this frozen subtree in list order and returns a frozen subtree of the same shape.</summary>
            /// <typeparam name="TOutput">The output element type.</typeparam>
            /// <param name="converter">The function to apply to each element.</param>
            /// <returns>The converted subtree.</returns>
            internal abstract ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter);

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

                internal override int IndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                    return -1;
                }

                [ExcludeFromCodeCoverage]
                internal override int LastIndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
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

                internal override int FindIndex(TreeSpan span, Predicate<T> match)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                    return -1;
                }

                internal override int FindLastIndex(TreeSpan span, Predicate<T> match)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                    return -1;
                }

                internal override int BinarySearch(TreeSpan span, T item, IComparer<T> comparer)
                {
                    Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                    return ~0;
                }

                internal override ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter)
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
