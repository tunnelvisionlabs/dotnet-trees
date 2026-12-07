// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;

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

            /// <summary>
            /// Checks whether a source with a known count fits in the destination without enumerating or copying it.
            /// </summary>
            /// <param name="count">The current number of elements in the destination.</param>
            /// <param name="collection">The source of the elements to insert.</param>
            /// <param name="addedCount">The exact source count if available, or -1 otherwise.</param>
            /// <returns>
            /// <see langword="true"/> if an exact source count was checked and fits; otherwise,
            /// <see langword="false"/> if the caller still needs to validate the range.
            /// </returns>
            /// <exception cref="OverflowException">The combined count exceeds <see cref="int.MaxValue"/>.</exception>
            /// <remarks>
            /// Arrays, tree builders, and exact <see cref="List{T}"/> instances can be copied without invoking user
            /// callbacks. For other buffered sources, validate against the current destination count after reading
            /// the source, since a callback may have edited the destination.
            /// Immutable tree sources use the count check in the structural join.
            /// </remarks>
            internal static bool TryValidateKnownRangeGrowth(int count, IEnumerable<T> collection, out int addedCount)
            {
                addedCount = collection switch
                {
                    T[] array => array.Length,
                    Builder builder => builder.Count,
                    List<T> list when list.GetType() == typeof(List<T>) => list.Count,
                    _ => -1,
                };
                if (addedCount < 0)
                    return false;

                _ = checked(count + addedCount);
                return true;
            }

            internal static Node InsertRange(Node root, int index, IEnumerable<T> collection)
            {
                ValidateInsertRange(root, index, collection);

                if (collection is ImmutableTreeList<T> list)
                    return InsertTree(root, index, list._root);

                if (!TryValidateKnownRangeGrowth(root.Count, collection, out _))
                {
                    // Builders buffer these sources before inserting, so a failure here only discards private copies.
                    Debug.Assert(root.IsFrozen, "An unbuffered source requires an immutable destination.");
                    collection = CheckRangeLength(collection, int.MaxValue - root.Count);
                }

                if (root == Empty)
                    return LeafNode.ReadPacked(collection);

                if (index < root.Count)
                {
                    int smallBatchLimit = 2 * default(FixedArray8<T>).Length;

                    // Immutable receivers can build an independent source before copying any nodes.
                    // Builders already buffer sources that can invoke callbacks.
                    bool readBeforeInserting = collection switch
                    {
                        T[] array => array.Length > smallBatchLimit,
                        List<T> counted => root.IsFrozen && counted.Count > smallBatchLimit,
                        _ => true,
                    };
                    if (readBeforeInserting)
                        return InsertTree(root, index, LeafNode.ReadPacked(collection));
                }

                return InsertRangeCore(root, index, collection);
            }

            private static Node InsertRangeCore(Node root, int index, IEnumerable<T> collection)
            {
                ImmutableTreeList<Node>.Node? splitNode = root.InsertRange(index == root.Count, index, collection);
                while (splitNode != null)
                {
                    if (splitNode.Count == 1)
                    {
                        root = splitNode[0];
                        break;
                    }
                    else
                    {
                        // Make a new level, walking nodes on the previous root level from 'node' to 'splitNode'
                        IndexNode newRoot = new IndexNode(splitNode, out splitNode);
                        root = newRoot;
                    }
                }

                if (root.Count == 0)
                    return Empty;

                return root;
            }

            /// <summary>
            /// Yields the source elements in order and rejects the first element beyond the destination's capacity.
            /// </summary>
            /// <param name="collection">The source to read in a single pass.</param>
            /// <param name="remaining">The number of additional elements the destination can hold.</param>
            /// <returns>A deferred sequence that checks the limit during enumeration.</returns>
            /// <exception cref="OverflowException">Enumeration encounters more than <paramref name="remaining"/> elements.</exception>
            /// <remarks>
            /// The sequence can yield a prefix before throwing. Read it into a private tree before editing a builder.
            /// For a frozen destination, insertions made while reading affect only private copies.
            /// </remarks>
            internal static IEnumerable<T> CheckRangeLength(IEnumerable<T> collection, int remaining)
            {
                foreach (T item in collection)
                {
                    if (remaining == 0)
                        throw new OverflowException();

                    remaining--;
                    yield return item;
                }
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

                Node result = root;
                for (int i = 0; i < count; i++)
                {
                    result = RemoveAt(result, index + count - i - 1);
                }

                return result;
            }

            internal static Node RemoveAll(Node root, Predicate<T> match)
            {
                for (int i = 0; i < root.Count; i++)
                {
                    if (match(root[i]))
                    {
                        root = RemoveAt(root, i);
                        i--;
                    }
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

            internal Node Reverse(TreeSpan span)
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

            internal abstract ImmutableTreeList<Node>.Node InsertRange(bool isAppend, int index, IEnumerable<T> collection);

            internal abstract Node RemoveLast(bool freeze = false);

            internal abstract (Node currentNode, Node? nextNode) RemoveAt(int index, Node? nextNode, bool freeze = false);

            internal abstract Node Sort(TreeSpan span, IComparer<T> comparer);

            internal abstract int FindIndex(TreeSpan span, Predicate<T> match);

            internal abstract int FindLastIndex(TreeSpan span, Predicate<T> match);

            internal abstract int BinarySearch(TreeSpan span, T item, IComparer<T> comparer);

            internal ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter)
            {
                return ConvertAll(converter, null);
            }

            internal abstract ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter, ImmutableTreeList<TOutput>.Node? convertedNextNode);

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
                internal override ImmutableTreeList<Node>.Node InsertRange(bool isAppend, int index, IEnumerable<T> collection)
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

                internal override ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter, ImmutableTreeList<TOutput>.Node? convertedNextNode)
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
