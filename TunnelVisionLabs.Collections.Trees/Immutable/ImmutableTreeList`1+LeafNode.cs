// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Runtime.CompilerServices;

    public partial class ImmutableTreeList<T>
    {
        private sealed partial class LeafNode : Node
        {
            private FixedArray8<T> _data;
            private int _count;
            private bool _frozen;

            internal LeafNode()
            {
            }

            private LeafNode(LeafNode node)
            {
                node._data.CopyTo(ref _data);
                _count = node.Count;
            }

            internal override int Count => _count;

            internal override LeafNode FirstLeaf => this;

            internal override Node? FirstChild => null;

            internal override bool IsFrozen => _frozen;

            internal override T this[int index] => _data[index];

            internal override void Freeze()
            {
                _frozen = true;
            }

            private LeafNode AsMutable()
            {
                return IsFrozen ? new LeafNode(this) : this;
            }

            internal override Node SetItem(int index, T value, bool freeze = false)
            {
                LeafNode mutableNode = AsMutable();
                mutableNode._data[index] = value;
                if (freeze)
                    mutableNode.Freeze();

                return mutableNode;
            }

#if NETFRAMEWORK
            internal override Node SetItemAndFreeze(int index, T value)
            {
                Debug.Assert(IsFrozen, "Only an immutable list publishes a replacement immediately.");

                var result = new LeafNode();
                T item0 = index == 0 ? value : _data._item0;
                result._data._item0 = item0;
                T item1 = index == 1 ? value : _data._item1;
                result._data._item1 = item1;
                T item2 = index == 2 ? value : _data._item2;
                result._data._item2 = item2;
                T item3 = index == 3 ? value : _data._item3;
                result._data._item3 = item3;
                T item4 = index == 4 ? value : _data._item4;
                result._data._item4 = item4;
                T item5 = index == 5 ? value : _data._item5;
                result._data._item5 = item5;
                T item6 = index == 6 ? value : _data._item6;
                result._data._item6 = item6;
                T item7 = index == 7 ? value : _data._item7;
                result._data._item7 = item7;

                result._count = _count;
                result._frozen = true;
                return result;
            }
#endif

            internal void CopyToArray(Array array, int index)
            {
                _data.CopyTo(0, array, index, _count);
            }

            internal override (LeafNode leafNode, int offset) GetLeafNode(int index)
            {
                Debug.Assert(index >= 0, $"Assertion failed: {nameof(index)} >= 0");
                Debug.Assert(index < Count, $"Assertion failed: {nameof(index)} < {nameof(Count)}");

                return (this, index);
            }

            internal override int IndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                return _data.IndexOf(item, span.Start, span.Count, equalityComparer);
            }

            internal override int LastIndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                return _data.LastIndexOf(item, span.EndInclusive, span.Count, equalityComparer);
            }

            internal override ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter, ImmutableTreeList<TOutput>.Node? convertedNextNode)
            {
                var result = new ImmutableTreeList<TOutput>.LeafNode();

                for (int i = _count - 1; i >= 0; i--)
                {
                    result._data[i] = converter(_data[i]);
                }

                result._count = _count;
                return result;
            }

            internal static LeafNode CreateSingleton(T item, bool freeze)
            {
                var leaf = new LeafNode();
                leaf._data[0] = item;
                leaf._count = 1;
                leaf._frozen = freeze;
                return leaf;
            }

            internal override Node Append(T item, bool freeze, out bool split)
            {
                split = _count == _data.Length;
                if (split)
                    return CreateSingleton(item, freeze);

                LeafNode result = AsMutable();
                result._data[_count] = item;
                result._count++;
                result._frozen = freeze;
                return result;
            }

            internal override (Node currentNode, Node? splitNode) Insert(int index, T item, bool freeze = false)
            {
                if (_count < _data.Length)
                {
                    LeafNode mutableNode = AsMutable();
                    if (index < _count)
                        mutableNode._data.CopyTo(index, ref mutableNode._data, index + 1, _count - index);

                    mutableNode._data[index] = item;
                    mutableNode._count++;
                    if (freeze)
                        mutableNode._frozen = true;

                    return (currentNode: mutableNode, splitNode: null);
                }

                LeafNode left = AsMutable();
                (LeafNode current, LeafNode sibling) = left.InsertWithSplit(index, item);
                if (freeze)
                {
                    left._frozen = true;
                    sibling._frozen = true;
                }

                return (current, sibling);
            }

            private (LeafNode currentNode, LeafNode splitNode) InsertWithSplit(int index, T item)
            {
                Debug.Assert(!IsFrozen, $"Assertion failed: {nameof(IsFrozen)}");

                // split the node
                LeafNode splitNode = new LeafNode();
                int splitPoint = _count / 2;

                bool forceNext = false;
#if true
                Debug.Assert(_count == 8, "Immutable collections use a fixed branching factor of 8, so the algorithm does not need to account for odd-value branching factors.");
#else
                if ((_count + 1) / 2 > splitPoint && index > splitPoint)
                {
                    // When splitting a node with an odd branching factor, prior to insertion one split node will
                    // have (b-1)/2 nodes and the other will have (b+1)/2 nodes. Since the minimum number of nodes
                    // after insertion is (b+1)/2, the split point uniquely determines the insertion point. This
                    // block handles the case where the insertion point is index (b+1)/2 by forcing it to the first
                    // node of the next page instead of adding it (where it fits) at the end of the first page.
                    splitPoint++;
                    forceNext = true;
                }
#endif

                _data.CopyTo(splitPoint, ref splitNode._data, 0, _count - splitPoint);
                _data.MarkAsUnused(splitPoint, _count - splitPoint);

                splitNode._count = _count - splitPoint;
                _count = splitPoint;

                // insert the new element into the correct half
                if (!forceNext && index <= splitPoint)
                {
                    var (mustBeThis, mustBeNull) = Insert(index, item);
                    Debug.Assert(mustBeThis == this, $"Assertion failed: {nameof(mustBeThis)} == this");
                    Debug.Assert(mustBeNull == null, $"Assertion failed: {nameof(mustBeNull)} == null");
                }
                else
                {
                    var (mustBeSplitNode, mustBeNull) = splitNode.Insert(index - splitPoint, item);
                    Debug.Assert(mustBeSplitNode == splitNode, $"Assertion failed: {nameof(mustBeSplitNode)} == {nameof(splitNode)}");
                    Debug.Assert(mustBeNull == null, $"Assertion failed: {nameof(mustBeNull)} == null");
                }

                return (currentNode: this, splitNode);
            }

            internal override ImmutableTreeList<Node>.Node InsertRange(bool isAppend, int index, IEnumerable<T> collection)
            {
                Node insertionNode = AsMutable();
                int insertionNodeIndex = 0;
                ImmutableTreeList<Node>.Node lastLeaf = ImmutableTreeList<Node>.Node.Insert(ImmutableTreeList<Node>.Node.Empty, 0, insertionNode);
                foreach (T item in collection)
                {
                    Debug.Assert(index >= 0 && index <= ((LeafNode)insertionNode)._data.Length, "Assertion failed: index >= 0 && index <= ((LeafNode)insertionNode)._data.Length");

                    Node? newLastLeaf;
                    if (isAppend)
                    {
                        Node appended = insertionNode.Append(item, freeze: false, out bool split);
                        Debug.Assert(split || appended == insertionNode, "The insertion leaf is writable.");
                        newLastLeaf = split ? appended : null;
                    }
                    else
                    {
                        (_, newLastLeaf) = insertionNode.Insert(index, item);
                    }

                    if (newLastLeaf != null)
                    {
                        // this insertion resulted in a split, so at minimum 'index' must be updated
                        if (insertionNodeIndex != lastLeaf.Count - 1)
                        {
                            lastLeaf = ImmutableTreeList<Node>.Node.Insert(lastLeaf, insertionNodeIndex + 1, newLastLeaf);

                            // We were not inserting into the last leaf (an earlier split in the InsertRange operation
                            // resulted in insertions prior to the last leaf)
                            if (index < insertionNode.Count)
                            {
                                // The split does not change the insertion node.
                                index++;
                            }
                            else
                            {
                                index = index + 1 - insertionNode.Count;
                                insertionNode = newLastLeaf;
                                insertionNodeIndex++;
                            }
                        }
                        else if (index < insertionNode.Count)
                        {
                            // The split resulted in a new last leaf, but no change in the insertion node.
                            index++;
                            lastLeaf = ImmutableTreeList<Node>.Node.Insert(lastLeaf, insertionNodeIndex + 1, newLastLeaf);
                        }
                        else
                        {
                            // The split resulted in a new last leaf which becomes the new insertion node.
                            index = index + 1 - insertionNode.Count;
                            lastLeaf = ImmutableTreeList<Node>.Node.Insert(lastLeaf, insertionNodeIndex + 1, newLastLeaf);
                            insertionNode = newLastLeaf;
                            insertionNodeIndex++;
                        }
                    }
                    else
                    {
                        index++;
                    }
                }

                return lastLeaf;
            }

            internal override Node RemoveLast(bool freeze = false)
            {
                Debug.Assert(_count > 1, $"Assertion failed: {nameof(_count)} > 1");

                LeafNode result = AsMutable();
                result._count--;
                result._data[result._count] = default!;
                if (freeze)
                    result._frozen = true;

                return result;
            }

            internal override (Node currentNode, Node? nextNode) RemoveAt(int index, Node? nextNode, bool freeze = false)
            {
                LeafNode result = AsMutable();
                int remaining = --result._count;
                if (index < remaining)
                    result._data.CopyTo(index + 1, ref result._data, index, remaining - index);

                if (remaining >= result._data.Length / 2 || nextNode == null)
                {
                    result._data.MarkAsUnused(remaining, 1);
                    if (freeze)
                        result._frozen = true;

                    return (result, nextNode);
                }

                LeafNode successor = (LeafNode)nextNode;
                int successorCount = successor._count;
                if (remaining + successorCount <= result._data.Length)
                {
                    successor._data.CopyTo(0, ref result._data, remaining, successorCount);
                    result._count += successorCount;
                    if (freeze)
                        result._frozen = true;

                    return (result, null);
                }

                int minimumNodeCount = result._data.Length / 2;
                int transferCount = successorCount - minimumNodeCount;
                successor._data.CopyTo(0, ref result._data, remaining, transferCount);
                result._count += transferCount;

                LeafNode trimmed = successor.AsMutable();
                trimmed._data.CopyTo(transferCount, ref trimmed._data, 0, minimumNodeCount);
                trimmed._data.MarkAsUnused(minimumNodeCount, transferCount);
                trimmed._count = minimumNodeCount;
                if (freeze)
                {
                    result._frozen = true;
                    trimmed._frozen = true;
                }

                return (result, trimmed);
            }

            internal override Node Sort(TreeSpan span, IComparer<T> comparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                LeafNode mutableNode = AsMutable();
                mutableNode._data.Sort(span.Start, span.Count, comparer);
                return mutableNode;
            }

            internal override int FindIndex(TreeSpan span, Predicate<T> match)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                return _data.FindIndex(span.Start, span.Count, match);
            }

            internal override int FindLastIndex(TreeSpan span, Predicate<T> match)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                return _data.FindLastIndex(span.EndInclusive, span.Count, match);
            }

            internal override int BinarySearch(TreeSpan span, T item, IComparer<T> comparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                return _data.BinarySearch(span.Start, span.Count, item, comparer);
            }

            internal override (Node currentNode, Node? nextNode) TrimExcessImpl(Node? nextNode)
            {
                if (_count == _data.Length || nextNode == null)
                    return (this, nextNode);

                if (IsFrozen)
                    return AsMutable().TrimExcessImpl(nextNode);

                LeafNode? nextLeaf = ((LeafNode)nextNode).AsMutable();
                int elementsToMove = Math.Min(_data.Length - _count, nextNode.Count);
                nextLeaf._data.CopyTo(0, ref _data, _count, elementsToMove);
                _count += elementsToMove;

                if (elementsToMove == nextLeaf._count)
                {
                    nextLeaf = null;
                }
                else
                {
                    nextLeaf._data.CopyTo(elementsToMove, ref nextLeaf._data, 0, nextLeaf._count - elementsToMove);
                    nextLeaf._count -= elementsToMove;
                    nextLeaf._data.MarkAsUnused(nextLeaf._count, elementsToMove);
                }

                return (this, nextLeaf);
            }

            internal override void Validate(ValidationRules rules, Node? nextNode)
            {
                Debug.Assert(_data.Length >= 2, $"Assertion failed: {nameof(_data.Length)} >= 2");
                Debug.Assert(_count >= 0 && _count <= _data.Length, $"Assertion failed: {nameof(_count)} >= 0 && {nameof(_count)} <= {nameof(_data)}.Length");

                // Only the last node is allowed to have a reduced number of children
                Debug.Assert(_count >= (_data.Length + 1) / 2 || nextNode == null, $"Assertion failed: {nameof(_count)} >= ({nameof(_data)}.Length + 1) / 2 || {nameof(nextNode)} == null");

                // MarkAsUnused may leave values in unused slots when T contains no references.
                if (default(T) == null && RuntimeHelpers.IsReferenceOrContainsReferences<T>())
                {
                    for (int i = _count; i < _data.Length; i++)
                        Debug.Assert(_data[i] == null, $"Assertion failed: {nameof(_data)}[i] == null");
                }

                if (rules.HasFlag(ValidationRules.RequirePacked))
                {
                    Debug.Assert(nextNode == null || _count == _data.Length, $"Assertion failed: {nameof(nextNode)} == null || {nameof(_count)} == {nameof(_data)}.Length");
                }
            }
        }
    }
}
