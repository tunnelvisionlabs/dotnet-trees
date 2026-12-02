// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
#if NETCOREAPP3_0_OR_GREATER
    using System.Numerics;
#endif
    using System.Runtime.CompilerServices;
#if NETCOREAPP3_0_OR_GREATER
    using System.Runtime.Intrinsics;
    using System.Runtime.Intrinsics.X86;
#endif

#if NETCOREAPP3_0_OR_GREATER
    using OffsetBuffer = System.Runtime.Intrinsics.Vector256<int>;
#else
    using OffsetBuffer = TunnelVisionLabs.Collections.Trees.Immutable.FixedArray8<int>;
#endif

    public partial class ImmutableTreeList<T>
    {
        private sealed class IndexNode : Node
        {
            private OffsetBuffer _offsets;
            private FixedArray8<Node> _nodes;
            private int _nodeCount;
            private int _count;
            private bool _frozen;
            private byte _regularChildShift;

            private IndexNode()
            {
            }

            private IndexNode(IndexNode node)
            {
                node.CopyOffsetsTo(0, ref _offsets, 0, node.NodeCount);
                node._nodes.Copy(ref _nodes, node.NodeCount);
                _nodeCount = node._nodeCount;
                _count = node._count;

                // The copy is mutable, so Freeze will compute its routing shift from its final offsets.
            }

            internal IndexNode(Node child1, Node child2)
            {
                _nodes[0] = child1;
                _nodes[1] = child2;
                SetOffset(1, child1.Count);
                _nodeCount = 2;
                _count = child1.Count + child2.Count;
            }

            internal IndexNode(ImmutableTreeList<Node>.Node children, out ImmutableTreeList<Node>.Node? lastNode)
            {
                if (children.Count > OffsetCapacity)
                {
                    lastNode = ImmutableTreeList<Node>.Node.Empty;
                }
                else
                {
                    lastNode = null;
                }

                for (int pageIndex = 0; pageIndex < children.Count; pageIndex += OffsetCapacity)
                {
                    IndexNode current = pageIndex == 0 ? this : new IndexNode();
                    if (lastNode != null)
                        lastNode = ImmutableTreeList<Node>.Node.Insert(lastNode, lastNode.Count, current);

                    int pageSize = Math.Min(children.Count - pageIndex, OffsetCapacity);
                    for (int i = 0; i < pageSize; i++)
                    {
                        current.SetOffset(i, current._count);
                        current._nodes[i] = children[pageIndex + i];
                        current._count += current._nodes[i].Count;
                    }

                    current._nodeCount = pageSize;
                }
            }

            internal override int Count => _count;

            internal int NodeCount => _nodeCount;

            internal override LeafNode FirstLeaf
            {
                get
                {
                    LeafNode? firstLeaf = _nodes[0].FirstLeaf;
                    Debug.Assert(firstLeaf is object, $"Assertion failed: {nameof(firstLeaf)} is object");
                    return firstLeaf;
                }
            }

            internal override Node FirstChild => _nodes[0];

            internal override bool IsFrozen => _frozen;

            private int OffsetCapacity
            {
                get
                {
#if NETCOREAPP3_0_OR_GREATER
                    return Vector256<int>.Count;
#else
                    return _offsets.Length;
#endif
                }
            }

            internal override T this[int index]
            {
                get
                {
                    Node node = this;
                    while (node is IndexNode page)
                    {
                        int pageIndex = page.GetChildIndex(index);
#if NETFRAMEWORK
                        switch (pageIndex)
                        {
                        case 0:
                            index -= page._offsets.Item0;
                            node = page._nodes.Item0;
                            break;
                        case 1:
                            index -= page._offsets.Item1;
                            node = page._nodes.Item1;
                            break;
                        case 2:
                            index -= page._offsets.Item2;
                            node = page._nodes.Item2;
                            break;
                        case 3:
                            index -= page._offsets.Item3;
                            node = page._nodes.Item3;
                            break;
                        case 4:
                            index -= page._offsets.Item4;
                            node = page._nodes.Item4;
                            break;
                        case 5:
                            index -= page._offsets.Item5;
                            node = page._nodes.Item5;
                            break;
                        case 6:
                            index -= page._offsets.Item6;
                            node = page._nodes.Item6;
                            break;
                        case 7:
                            index -= page._offsets.Item7;
                            node = page._nodes.Item7;
                            break;
                        default:
                            throw new IndexOutOfRangeException();
                        }
#else
                        index -= page.GetOffset(pageIndex);
                        node = page._nodes[pageIndex];
#endif
                    }

                    return ((LeafNode)node)[index];
                }
            }

            internal override void Freeze()
            {
                if (!_frozen)
                {
                    for (int i = 0; i < NodeCount; i++)
                    {
                        _nodes[i].Freeze();
                    }

                    _regularChildShift = GetRegularChildShift();
                    _frozen = true;
                }
            }

            private byte GetRegularChildShift()
            {
                if (_nodeCount < 2)
                    return 0;

                int stride = GetOffset(1);
                if (stride <= 0 || (stride & (stride - 1)) != 0)
                    return 0;

                int previousOffset = stride;
                for (int i = 2; i < _nodeCount; i++)
                {
                    int offset = GetOffset(i);
                    if (offset - previousOffset != stride)
                        return 0;

                    previousOffset = offset;
                }

                // Encode the shift plus one so zero is reserved for mutable or irregular nodes.
                byte shift = 1;
                while (stride > 1)
                {
                    stride >>= 1;
                    shift++;
                }

                return shift;
            }

            private IndexNode AsMutable()
            {
                return IsFrozen ? new IndexNode(this) : this;
            }

            internal override Node SetItem(int index, T value)
            {
                int pageIndex = GetChildIndex(index);
                Node node = _nodes[pageIndex].SetItem(index - GetOffset(pageIndex), value);
                if (node == _nodes[pageIndex])
                    return this;

                IndexNode mutableNode = AsMutable();
                mutableNode._nodes[pageIndex] = node;
                return mutableNode;
            }

            private int GetChildIndex(int index)
            {
                // The inclusive end of an empty span at the start of the list is -1.
                if (index < 0)
                    return -1;

                // The last child can have a different size, and insertions can ask for Count.
                if (_regularChildShift != 0)
                    return Math.Min(index >> (_regularChildShift - 1), _nodeCount - 1);

#if NETCOREAPP3_0_OR_GREATER
#if NET8_0_OR_GREATER
                if (Avx2.IsSupported || Vector128.IsHardwareAccelerated)
#else
                if (Avx2.IsSupported || Sse2.IsSupported)
#endif
                {
                    Debug.Assert(_nodeCount > 0 && _nodeCount <= Vector256<int>.Count, "The vector must cover every active child.");

                    int mask;
                    if (Avx2.IsSupported)
                    {
                        Vector256<int> greater = Avx2.CompareGreaterThan(_offsets, Vector256.Create(index));
                        mask = Avx.MoveMask(greater.AsSingle());
                    }
                    else
                    {
                        Vector128<int> lower = _offsets.GetLower();
                        Vector128<int> upper = _offsets.GetUpper();
                        Vector128<int> rank = Vector128.Create(index);
#if NET8_0_OR_GREATER
                        int lowerMask = (int)Vector128.GreaterThan(lower, rank).ExtractMostSignificantBits();
                        int upperMask = (int)Vector128.GreaterThan(upper, rank).ExtractMostSignificantBits();
#else
                        int lowerMask = Sse.MoveMask(Sse2.CompareGreaterThan(lower, rank).AsSingle());
                        int upperMask = Sse.MoveMask(Sse2.CompareGreaterThan(upper, rank).AsSingle());
#endif
                        mask = lowerMask | (upperMask << Vector128<int>.Count);
                    }

                    // The first set bit marks the child after the match. The sentinel
                    // caps the result at the last active child even with stale offsets.
                    return BitOperations.TrailingZeroCount((uint)(mask | (1 << _nodeCount))) - 1;
                }
#endif

#if NETFRAMEWORK
                if (_nodeCount <= 1)
                    return 0;

                int mask = GetGreaterOffsetBit(index, _offsets.Item1)
                    | (GetGreaterOffsetBit(index, _offsets.Item2) << 1)
                    | (GetGreaterOffsetBit(index, _offsets.Item3) << 2)
                    | (GetGreaterOffsetBit(index, _offsets.Item4) << 3)
                    | (GetGreaterOffsetBit(index, _offsets.Item5) << 4)
                    | (GetGreaterOffsetBit(index, _offsets.Item6) << 5)
                    | (GetGreaterOffsetBit(index, _offsets.Item7) << 6);

                // The sentinel caps the result at the last child even when unused offsets are stale.
                return FrameworkChildRouting.GetFirstSetBitIndex(mask | (1 << (_nodeCount - 1)));
#else
                // Find the last child whose starting offset is at or below the index.
                // An insertion at Count also belongs to the last child.
                int low = 0;
                int high = _nodeCount;
                while (low + 1 < high)
                {
                    int middle = (low + high) >> 1;
                    if (GetOffset(middle) <= index)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                return low;
#endif
            }

#if NETFRAMEWORK
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int GetGreaterOffsetBit(int index, int offset)
            {
                // The difference between two nonnegative int values fits in an int.
                // The .NET Framework 4.8.1 x64 JIT uses sub and shr to extract the bit.
                // The equivalent offset > index ? 1 : 0 takes cmp, setg, and movzx.
                return (int)((uint)unchecked(index - offset) >> 31);
            }
#endif

            internal override (LeafNode leafNode, int offset) GetLeafNode(int index)
            {
                Debug.Assert(index >= 0 && index < Count, $"Assertion failed: {nameof(index)} >= 0 && {nameof(index)} < {nameof(Count)}");

                if (index == 0)
                    return (FirstLeaf, 0);

                int pageIndex = GetChildIndex(index);
                return _nodes[pageIndex].GetLeafNode(index - GetOffset(pageIndex));
            }

            internal override int IndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                for (int i = GetChildIndex(span.Start); i < _nodeCount; i++)
                {
                    TreeSpan mappedSpan = MapSpanDownToChild(span, i);
                    if (mappedSpan.IsEmpty)
                        return -1;

                    int foundIndex = _nodes[i].IndexOf(item, mappedSpan, equalityComparer);
                    if (foundIndex >= 0)
                        return GetOffset(i) + foundIndex;
                }

                return -1;
            }

            internal override int LastIndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                for (int i = GetChildIndex(span.EndInclusive); i >= 0; i--)
                {
                    TreeSpan mappedSpan = MapSpanDownToChild(span, i);
                    if (mappedSpan.IsEmpty)
                        return -1;

                    int foundIndex = _nodes[i].LastIndexOf(item, mappedSpan, equalityComparer);
                    if (foundIndex >= 0)
                        return GetOffset(i) + foundIndex;
                }

                return -1;
            }

            internal override (Node currentNode, Node? splitNode) Insert(bool isAppend, int index, T item)
            {
                if (IsFrozen)
                    return AsMutable().Insert(isAppend, index, item);

                int pageIndex = GetChildIndex(index);
                (Node currentChild, Node? splitChild) = _nodes[pageIndex].Insert(isAppend, index - GetOffset(pageIndex), item);
                _nodes[pageIndex] = currentChild;
                if (splitChild == null)
                {
                    for (int i = pageIndex + 1; i < _nodeCount; i++)
                        SetOffset(i, GetOffset(i) + 1);

                    _count++;
                    return (currentNode: this, null);
                }

                for (int i = pageIndex + 1; i < _nodeCount; i++)
                    SetOffset(i, GetOffset(i - 1) + _nodes[i - 1].Count);

                _count = GetOffset(_nodeCount - 1) + _nodes[_nodeCount - 1].Count;
                return InsertIndex(isAppend, pageIndex + 1, splitChild);
            }

            internal override ImmutableTreeList<Node>.Node InsertRange(bool isAppend, int index, IEnumerable<T> collection)
            {
                if (IsFrozen)
                {
                    IndexNode mutable = AsMutable();
                    ImmutableTreeList<Node>.Node mutableResult = mutable.InsertRange(isAppend, index, collection);
                    if (mutableResult.Count == 1 && mutableResult[0].Count == Count)
                    {
                        // If no changes were made to the mutable copy, return as though no changes were made at all
                        return ImmutableTreeList<Node>.Node.Insert(ImmutableTreeList<Node>.Node.Empty, 0, this);
                    }

                    return mutableResult;
                }

                ImmutableTreeList<Node>.Node result = ImmutableTreeList<Node>.Node.Insert(ImmutableTreeList<Node>.Node.Empty, 0, this);
                int pageIndex = GetChildIndex(index);
                int previousCount = _nodes[pageIndex].Count;
                ImmutableTreeList<Node>.Node impactedChildren = _nodes[pageIndex].InsertRange(isAppend, index - GetOffset(pageIndex), collection);
                _nodes[pageIndex] = impactedChildren[0];
                if (impactedChildren.Count == 1)
                {
                    int insertionCount = _nodes[pageIndex].Count - previousCount;
                    for (int i = pageIndex + 1; i < _nodeCount; i++)
                        SetOffset(i, GetOffset(i) + insertionCount);

                    _count += insertionCount;
                    return result;
                }

                for (int i = pageIndex + 1; i < _nodeCount; i++)
                    SetOffset(i, GetOffset(i - 1) + _nodes[i - 1].Count);

                _count = GetOffset(_nodeCount - 1) + _nodes[_nodeCount - 1].Count;
                pageIndex++;

                IndexNode insertionNode = this;
                int insertionNodeIndex = 0;
                for (int i = 1; i < impactedChildren.Count; i++)
                {
                    Node item = impactedChildren[i];
                    Debug.Assert(item != null, "Assertion failed: item != null");
                    Debug.Assert(pageIndex >= 0 && pageIndex <= insertionNode._nodes.Length, "Assertion failed: pageIndex >= 0 && pageIndex <= insertionNode._nodes.Length");

                    Debug.Assert(!insertionNode.IsFrozen, $"Assertion failed: !{nameof(insertionNode)}.IsFrozen");
                    (_, Node? newLastIndex) = insertionNode.InsertIndex(isAppend, pageIndex, item);
                    if (newLastIndex != null)
                    {
                        // this insertion resulted in a split, so at minimum 'pageIndex' must be updated
                        if (insertionNodeIndex != result.Count - 1)
                        {
                            result = ImmutableTreeList<Node>.Node.Insert(result, insertionNodeIndex + 1, newLastIndex);

                            // We were not inserting into the last node (an earlier split in the InsertRange operation
                            // resulted in insertions prior to the last node)
                            //
                            // When we reach this point, a previous index insertion caused a split which did not change
                            // the insertion node. Afterwards, we continued inserting and have now reached a point where
                            // the page is splitting a second time. It is impossible for this split to be caused by an
                            // insertion in the first half of the list. The primary difference between this situation
                            // and similar code in LeafNode is the first insertion index - for LeafNode it is possible
                            // to start inserting at index 0, but for IndexNode the first possible insertion is index 1.
                            Debug.Assert(pageIndex >= insertionNode._nodeCount, $"Assertion failed: {nameof(pageIndex)} >= {nameof(insertionNode)}._nodeCount");
                            pageIndex = pageIndex + 1 - insertionNode._nodeCount;
                            insertionNode = (IndexNode)newLastIndex;
                            insertionNodeIndex++;
                        }
                        else if (pageIndex < insertionNode._nodeCount)
                        {
                            // The split resulted in a new last node, but no change in the insertion node.
                            pageIndex++;
                            result = ImmutableTreeList<Node>.Node.Insert(result, insertionNodeIndex + 1, newLastIndex);
                        }
                        else
                        {
                            // The split resulted in a new last node which becomes the new insertion node.
                            pageIndex = pageIndex + 1 - insertionNode._nodeCount;
                            result = ImmutableTreeList<Node>.Node.Insert(result, insertionNodeIndex + 1, newLastIndex);
                            insertionNode = (IndexNode)newLastIndex;
                            insertionNodeIndex++;
                        }
                    }
                    else
                    {
                        pageIndex++;
                    }
                }

                return result;
            }

            internal override Node RemoveLast()
            {
                Debug.Assert(_count > 1, $"Assertion failed: _count > 1");

                IndexNode result = AsMutable();
                Node lastNode = result._nodes[result._nodeCount - 1];
                if (lastNode.Count == 1)
                {
                    result._nodeCount--;
                    result.SetOffset(result._nodeCount, default);
                    result._nodes[result._nodeCount] = null!;
                }
                else
                {
                    result._nodes[result._nodeCount - 1] = lastNode.RemoveLast();
                }

                result._count--;
                return result;
            }

            internal override (Node currentNode, Node? nextNode) RemoveAt(int index, Node? nextNode)
            {
                if (IsFrozen)
                    return AsMutable().RemoveAt(index, nextNode);

                int pageIndex = GetChildIndex(index);
                Node? originalNextChild = pageIndex < _nodeCount - 1 ? _nodes[pageIndex + 1] : nextNode?.FirstChild;
                int? originalNextChildCount = originalNextChild?.Count;
                (Node modifiedChild, Node? modifiedNextChild) = _nodes[pageIndex].RemoveAt(index - GetOffset(pageIndex), originalNextChild);
                _nodes[pageIndex] = modifiedChild;
                if (modifiedNextChild == originalNextChild && modifiedNextChild?.Count == originalNextChildCount)
                {
                    for (int i = pageIndex + 1; i < _nodeCount; i++)
                        SetOffset(i, GetOffset(i) - 1);

                    _count--;
                    return (this, nextNode);
                }

                IndexNode? nextIndex = (IndexNode?)nextNode;

                bool removedChild = modifiedNextChild == null;
                if (!removedChild)
                {
                    Debug.Assert(modifiedNextChild is object, $"Assertion failed: {nameof(modifiedNextChild)} is object");

                    bool affectedNextPage;
                    if (pageIndex < _nodeCount - 1)
                    {
                        affectedNextPage = false;
                        _nodes[pageIndex + 1] = modifiedNextChild;
                    }
                    else
                    {
                        // nextIndex cannot be null if (pageIndex == _nodeCount - 1), because there is no way we needed
                        // to rebalance the children nodes for that case. This method would have already returned above.
                        Debug.Assert(nextIndex is object, $"Assertion failed: {nameof(nextIndex)} is object");

                        affectedNextPage = true;
                        nextIndex = nextIndex.AsMutable();
                        nextIndex._nodes[0] = modifiedNextChild;
                    }

                    // This assertion can only fail if RemoveAt(int) is used when RemoveLast() is needed.
                    Debug.Assert(_nodes[pageIndex].Count > 0, $"Assertion failed: _nodes[pageIndex].Count > 0");

                    // The children were rebalanced, but that only affects node counts at this level
                    for (int i = pageIndex; i < _nodeCount; i++)
                    {
                        SetOffset(i, i == 0 ? 0 : GetOffset(i - 1) + _nodes[i - 1].Count);
                    }

                    _count = GetOffset(_nodeCount - 1) + _nodes[_nodeCount - 1].Count;

                    if (affectedNextPage)
                    {
                        Debug.Assert(nextIndex is object, $"Per the explanation above, {nameof(nextIndex)} cannot be null when {nameof(affectedNextPage)} is true.");

                        for (int i = 1; i < nextIndex._nodeCount; i++)
                        {
                            nextIndex.SetOffset(i, nextIndex.GetOffset(i - 1) + nextIndex._nodes[i - 1].Count);
                        }

                        nextIndex._count = nextIndex.GetOffset(nextIndex._nodeCount - 1) + nextIndex._nodes[nextIndex._nodeCount - 1].Count;
                    }

                    return (this, nextIndex);
                }
                else
                {
                    bool removedFromNextPage = pageIndex == _nodeCount - 1;
                    if (removedFromNextPage)
                    {
                        // nextIndex cannot be null if (pageIndex == _nodeCount - 1), because there is no way we needed
                        // to rebalance the children nodes for that case. This method would have already returned above.
                        Debug.Assert(nextIndex is object, $"Assertion failed: {nameof(nextIndex)} is object");

                        if (nextIndex._nodeCount == 1)
                        {
                            // Removed the only child of the next page
                            _count = GetOffset(_nodeCount - 1) + _nodes[_nodeCount - 1].Count;
                            return (this, null);
                        }

                        nextIndex = nextIndex.AsMutable();

                        // The general strategy when the first node is removed from the next page is to move the last
                        // node of the current page to the first node of the next. This trivially works as long as it
                        // doesn't force a rebalancing of the current page
                        nextIndex._nodes[0] = _nodes[_nodeCount - 1];
                        _count = GetOffset(_nodeCount - 1);
                        SetOffset(_nodeCount - 1, 0);
                        _nodes[_nodeCount - 1] = null!;
                        _nodeCount--;
                        for (int i = 1; i < nextIndex._nodeCount; i++)
                        {
                            nextIndex.SetOffset(i, nextIndex.GetOffset(i - 1) + nextIndex._nodes[i - 1].Count);
                        }

                        nextIndex._count = nextIndex.GetOffset(nextIndex._nodeCount - 1) + nextIndex._nodes[nextIndex._nodeCount - 1].Count;
                    }
                    else
                    {
                        for (int i = pageIndex + 1; i < _nodeCount - 1; i++)
                        {
                            SetOffset(i, GetOffset(i - 1) + _nodes[i - 1].Count);
                            _nodes[i] = _nodes[i + 1];
                        }

                        SetOffset(_nodeCount - 1, 0);
                        _nodes[_nodeCount - 1] = null!;
                        _nodeCount--;
                        _count = GetOffset(_nodeCount - 1) + _nodes[_nodeCount - 1].Count;
                    }

                    if (_nodeCount < _nodes.Length / 2 && nextIndex != null)
                    {
                        if (_nodeCount + nextIndex._nodeCount <= _nodes.Length)
                        {
                            // Merge nodes and remove the next node
                            nextIndex._nodes.Copy(0, ref _nodes, _nodeCount, nextIndex._nodeCount);
                            for (int i = 0; i < nextIndex._nodeCount; i++)
                                SetOffset(_nodeCount + i, GetOffset(_nodeCount + i - 1) + _nodes[_nodeCount + i - 1].Count);

                            _nodeCount += nextIndex._nodeCount;
                            _count += nextIndex.Count;
                            return (this, null);
                        }
                        else
                        {
                            // Rebalance nodes
                            nextIndex = nextIndex.AsMutable();
                            int minimumNodeCount = _nodes.Length / 2;
                            int transferCount = nextIndex._nodeCount - minimumNodeCount;
                            nextIndex._nodes.Copy(0, ref _nodes, _nodeCount, transferCount);
                            nextIndex._nodes.Copy(transferCount, ref nextIndex._nodes, 0, nextIndex._nodeCount - transferCount);
                            nextIndex.MarkOffsetsAsUnused(nextIndex._nodeCount - transferCount, transferCount);
                            nextIndex._nodes.MarkAsUnused(nextIndex._nodeCount - transferCount, transferCount);
                            for (int i = 0; i < transferCount; i++)
                            {
                                SetOffset(_nodeCount + i, GetOffset(_nodeCount + i - 1) + _nodes[_nodeCount + i - 1].Count);
                            }

                            _nodeCount += transferCount;
                            nextIndex._nodeCount -= transferCount;
                            _count = GetOffset(_nodeCount - 1) + _nodes[_nodeCount - 1].Count;

                            for (int i = 1; i < nextIndex._nodeCount; i++)
                            {
                                nextIndex.SetOffset(i, nextIndex.GetOffset(i - 1) + nextIndex._nodes[i - 1].Count);
                            }

                            nextIndex._count = nextIndex.GetOffset(nextIndex._nodeCount - 1) + nextIndex._nodes[nextIndex._nodeCount - 1].Count;
                            return (this, nextIndex);
                        }
                    }

                    // No rebalancing was done, but if we removed the child node from the next page then it was still
                    // impacted due to moving a child from the current page to the next.
                    return (this, nextIndex);
                }
            }

            internal override Node Sort(TreeSpan span, IComparer<T> comparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                if (IsFrozen)
                    return AsMutable().Sort(span, comparer);

                int firstPage = GetChildIndex(span.Start);
                int lastPage = firstPage;
                for (int i = firstPage; i < _nodeCount; i++)
                {
                    TreeSpan mappedSpan = MapSpanDownToChild(span, i);
                    if (mappedSpan.IsEmpty)
                        break;

                    lastPage = i;
                    _nodes[i] = _nodes[i].Sort(mappedSpan, comparer);
                }

                if (firstPage != lastPage)
                {
                    // Need to merge the results
                    int pageCount = lastPage - firstPage + 1;
                    for (int mergeSegmentSize = 1; mergeSegmentSize < pageCount; mergeSegmentSize *= 2)
                    {
                        for (int firstSegment = firstPage; firstSegment < lastPage; firstSegment += mergeSegmentSize * 2)
                        {
                            int secondSegment = firstSegment + mergeSegmentSize;
                            if (secondSegment > lastPage)
                                break;

                            TreeSpan firstSpan = GetSegmentSpan(span, firstSegment, mergeSegmentSize);
                            TreeSpan secondSpan = GetSegmentSpan(span, secondSegment, mergeSegmentSize);
                            MergeSegments(firstSpan, secondSpan);
                        }
                    }
                }

                return this;

                // Local functions
                TreeSpan GetSegmentSpan(TreeSpan bounds, int firstPageOfSegment, int segmentPageCount)
                {
                    int lastPageOfSegment = Math.Min(_nodeCount - 1, firstPageOfSegment + segmentPageCount - 1);
                    int startIndex = GetOffset(firstPageOfSegment);
                    int endIndexExclusive = GetOffset(lastPageOfSegment) + _nodes[lastPageOfSegment].Count;
                    return TreeSpan.Intersect(bounds, TreeSpan.FromBounds(startIndex, endIndexExclusive));
                }

                void MergeSegments(TreeSpan first, TreeSpan second)
                {
                    Debug.Assert(first.IsSubspanOf(Span), $"Assertion failed: {nameof(first)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(second.IsSubspanOf(Span), $"Assertion failed: {nameof(second)}.IsSubspanOf({nameof(Span)})");
                    Debug.Assert(first.EndExclusive == second.Start, $"Assertion failed: first.EndExclusive == second.Start");

                    // Stop immediately if already ordered
                    if (comparer.Compare(this[first.EndInclusive], this[second.Start]) <= 0)
                        return;

                    int i = first.Start;
                    int j = second.Start;
                    while (true)
                    {
                        if (i == first.EndExclusive)
                        {
                            break;
                        }

                        Debug.Assert(j < second.EndExclusive, $"Assertion failed: j < second.EndExclusive");

                        int c = comparer.Compare(this[i], this[j]);
                        if (c == 0)
                        {
                            i++;
                        }
                        else if (c < 0)
                        {
                            i++;
                        }
                        else
                        {
                            T temp = this[i];
                            Node mustBeThis = SetItem(i, this[j]);
                            Debug.Assert(mustBeThis == this, $"Assertion failed: mustBeThis == this");
                            mustBeThis = SetItem(j, temp);
                            Debug.Assert(mustBeThis == this, $"Assertion failed: mustBeThis == this");
                            i++;
                            while (i < first.EndExclusive && j < second.EndExclusive - 1 && comparer.Compare(temp, this[j + 1]) > 0)
                            {
                                j++;
                                T temp2 = this[i];
                                mustBeThis = SetItem(i, this[j]);
                                Debug.Assert(mustBeThis == this, $"Assertion failed: mustBeThis == this");
                                mustBeThis = SetItem(j, temp2);
                                Debug.Assert(mustBeThis == this, $"Assertion failed: mustBeThis == this");
                                i++;
                            }

                            if (j > 1 && j + 1 < second.EndExclusive)
                                MergeSegments(TreeSpan.FromBounds(second.Start, j + 1), TreeSpan.FromBounds(j + 1, second.EndExclusive));

                            j = second.Start;
                        }
                    }
                }
            }

            internal override int FindIndex(TreeSpan span, Predicate<T> match)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                for (int i = GetChildIndex(span.Start); i < _nodeCount; i++)
                {
                    TreeSpan mappedSpan = MapSpanDownToChild(span, i);
                    if (mappedSpan.IsEmpty)
                        return -1;

                    int foundIndex = _nodes[i].FindIndex(mappedSpan, match);
                    if (foundIndex >= 0)
                        return GetOffset(i) + foundIndex;
                }

                return -1;
            }

            internal override int FindLastIndex(TreeSpan span, Predicate<T> match)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                for (int i = GetChildIndex(span.EndInclusive); i >= 0; i--)
                {
                    TreeSpan mappedSpan = MapSpanDownToChild(span, i);
                    if (mappedSpan.IsEmpty)
                        return -1;

                    int foundIndex = _nodes[i].FindLastIndex(mappedSpan, match);
                    if (foundIndex >= 0)
                        return GetOffset(i) + foundIndex;
                }

                return -1;
            }

            internal override int BinarySearch(TreeSpan span, T item, IComparer<T> comparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                // Since accessing FirstLeaf is O(1), at each index level we are only looking for the correct child page
                int firstPage = GetChildIndex(span.Start);
                int lastPage = GetChildIndex(span.EndInclusive);

                int lowPage = firstPage;
                int highPage = lastPage;
                while (lowPage < highPage)
                {
                    // Avoid choosing page == lowPage because we won't have enough information to make progress
                    int page = lowPage + ((highPage - lowPage + 1) >> 1);
                    Debug.Assert(page > firstPage, $"Assertion failed: {nameof(page)} > {nameof(firstPage)}");

                    T value = _nodes[page].FirstLeaf![0];

                    int c;
                    try
                    {
                        c = comparer.Compare(value, item);
                    }
                    catch (Exception e)
                    {
                        throw new InvalidOperationException("Failed to compare two elements in the list.", e);
                    }

                    if (c == 0)
                    {
                        // Binary search allows any index once found
                        return GetOffset(page);
                    }

                    if (c < 0)
                    {
                        lowPage = page;
                    }
                    else
                    {
                        highPage = page - 1;
                    }
                }

                Debug.Assert(lowPage >= 0 && lowPage < _nodeCount, $"Assertion failed: {nameof(lowPage)} >= 0 && {nameof(lowPage)} < {nameof(_nodeCount)}");

                int result = _nodes[lowPage].BinarySearch(MapSpanDownToChild(span, lowPage), item, comparer);
                if (result < 0)
                {
                    return ~(~result + GetOffset(lowPage));
                }
                else
                {
                    return result + GetOffset(lowPage);
                }
            }

            internal override ImmutableTreeList<TOutput>.Node ConvertAll<TOutput>(Func<T, TOutput> converter, ImmutableTreeList<TOutput>.Node? convertedNextNode)
            {
                var result = new ImmutableTreeList<TOutput>.IndexNode();

                ImmutableTreeList<TOutput>.Node? convertedNextChild = convertedNextNode?.FirstChild;
                for (int i = _nodeCount - 1; i >= 0; i--)
                {
                    convertedNextChild = _nodes[i].ConvertAll(converter, convertedNextChild);
                    result._nodes[i] = convertedNextChild;
                }

                CopyOffsetsTo(0, ref result._offsets, 0, _nodeCount);
                result._count = _count;
                result._nodeCount = _nodeCount;
                return result;
            }

            private static (Node currentNode, Node? nextNode) TrimExcessImpl(IndexNode currentNode, IndexNode? nextNode)
            {
                for (int i = 0; i < currentNode._nodeCount; i++)
                {
                    Node originalChild = currentNode._nodes[i];
                    int originalChildCount = originalChild.Count;
                    Node? originalNextChild = i < currentNode._nodeCount - 1 ? currentNode._nodes[i + 1] : nextNode?.FirstChild;
                    (Node currentChild, Node? nextChild) = originalChild.TrimExcessImpl(originalNextChild);
                    if (originalChildCount == currentChild.Count)
                        continue;

                    currentNode = currentNode.AsMutable();
                    currentNode._nodes[i] = currentChild;
                    if (nextChild == null)
                    {
                        if (i < currentNode._nodeCount - 1)
                        {
                            // nextChild belonged to currentNode
                            for (int j = i + 1; j < currentNode._nodeCount - 1; j++)
                            {
                                currentNode.SetOffset(j, currentNode.GetOffset(j + 1));
                                currentNode._nodes[j] = currentNode._nodes[j + 1];
                            }

                            currentNode.SetOffset(currentNode._nodeCount - 1, default);
                            currentNode._nodes[currentNode._nodeCount - 1] = null!;
                            currentNode._nodeCount--;
                        }
                        else
                        {
                            // nextChild belonged to nextNode
                            Debug.Assert(nextNode is object, $"Assertion failed: {nameof(nextNode)} is object");

                            if (nextNode._nodeCount == 1)
                            {
                                int movedCount = currentChild.Count - originalChildCount;
                                currentNode._count += movedCount;
                                nextNode = null;
                            }
                            else
                            {
                                int movedCount = currentChild.Count - originalChildCount;
                                nextNode = nextNode.AsMutable();
                                for (int j = 0; j < nextNode._nodeCount - 1; j++)
                                {
                                    nextNode.SetOffset(j, nextNode.GetOffset(j + 1) - movedCount);
                                    nextNode._nodes[j] = nextNode._nodes[j + 1];
                                }

                                nextNode.SetOffset(nextNode._nodeCount - 1, default);
                                nextNode._nodes[nextNode._nodeCount - 1] = null!;
                                nextNode._nodeCount--;
                                currentNode._count += movedCount;
                                nextNode._count -= movedCount;
                            }
                        }
                    }
                    else
                    {
                        Debug.Assert(nextChild.Count > 0, $"Assertion failed: nextChild.Count > 0");

                        if (i < currentNode._nodeCount - 1)
                        {
                            // nextChild belongs to currentNode, and the number of nodes in currentChild and nextChild
                            // didn't change.
                            currentNode._nodes[i + 1] = nextChild;
                            currentNode.SetOffset(i + 1, currentNode.GetOffset(i) + currentChild.Count);
                        }
                        else
                        {
                            // nextChild belongs to nextNode
                            Debug.Assert(nextNode is object, $"Assertion failed: {nameof(nextNode)} is object");

                            nextNode = nextNode.AsMutable();
                            int movedCount = currentChild.Count - originalChildCount;
                            nextNode._nodes[0] = nextChild;
                            for (int j = 1; j < nextNode._nodeCount; j++)
                            {
                                nextNode.SetOffset(j, nextNode.GetOffset(j) - movedCount);
                            }

                            currentNode._count += movedCount;
                            nextNode._count -= movedCount;
                        }
                    }

                    // Process the current node again since changes were made
                    i--;
                }

                if (currentNode._nodeCount < currentNode._nodes.Length && nextNode != null)
                {
                    currentNode = currentNode.AsMutable();
                    nextNode = nextNode.AsMutable();
                    int elementsToMove = Math.Min(currentNode._nodes.Length - currentNode._nodeCount, nextNode.NodeCount);
                    nextNode._nodes.Copy(0, ref currentNode._nodes, currentNode._nodeCount, elementsToMove);
                    for (int i = currentNode._nodeCount; i < currentNode._nodeCount + elementsToMove; i++)
                    {
                        currentNode.SetOffset(i, currentNode.GetOffset(i - 1) + currentNode._nodes[i - 1].Count);
                    }

                    currentNode._nodeCount += elementsToMove;
                    currentNode._count = currentNode.GetOffset(currentNode._nodeCount - 1) + currentNode._nodes[currentNode._nodeCount - 1].Count;

                    nextNode._nodes.Copy(elementsToMove, ref nextNode._nodes, 0, nextNode._nodeCount - elementsToMove);
                    nextNode._nodeCount -= elementsToMove;
                    nextNode.MarkOffsetsAsUnused(nextNode._nodeCount, elementsToMove);
                    nextNode._nodes.MarkAsUnused(nextNode._nodeCount, elementsToMove);
                    for (int i = 1; i < nextNode._nodeCount; i++)
                    {
                        nextNode.SetOffset(i, nextNode.GetOffset(i - 1) + nextNode._nodes[i - 1].Count);
                    }

                    if (nextNode._nodeCount > 0)
                        nextNode._count = nextNode.GetOffset(nextNode._nodeCount - 1) + nextNode._nodes[nextNode._nodeCount - 1].Count;
                    else
                        nextNode = null;
                }

                return (currentNode, nextNode);
            }

            internal override (Node currentNode, Node? nextNode) TrimExcessImpl(Node? nextNode)
            {
                return TrimExcessImpl(this, (IndexNode?)nextNode);
            }

            private TreeSpan MapSpanDownToChild(TreeSpan span, int childIndex)
            {
                Debug.Assert(childIndex >= 0 && childIndex < _nodeCount, $"Assertion failed: {nameof(childIndex)} >= 0 && {nameof(childIndex)} < {nameof(_nodeCount)}");

                // Offset the input span
                TreeSpan mappedFullSpan = span.Offset(-GetOffset(childIndex));

                // Return the intersection
                return TreeSpan.Intersect(mappedFullSpan, _nodes[childIndex].Span);
            }

            private (Node currentNode, Node? splitNode) InsertIndex(bool isAppend, int index, Node node)
            {
                Debug.Assert(!IsFrozen, $"Assertion failed: !{nameof(IsFrozen)}");

                if (_nodeCount < _nodes.Length)
                {
                    if (index < _nodeCount)
                    {
                        _nodes.Copy(index, ref _nodes, index + 1, _nodeCount - index);
                        CopyOffsetsTo(index, ref _offsets, index + 1, _nodeCount - index);
                    }
                    else
                    {
                        SetOffset(_nodeCount, Count);
                    }

                    _nodes[index] = node;
                    _nodeCount++;

                    int delta = node.Count;
                    for (int i = index + 1; i < _nodeCount; i++)
                        SetOffset(i, GetOffset(i) + delta);

                    _count += delta;
                    return (this, null);
                }

                if (isAppend)
                {
                    // optimize the case of adding at the end of the overall list
                    IndexNode result = new IndexNode();
                    result._nodes[0] = node;
                    result._nodeCount = 1;
                    result._count = node.Count;
                    return (this, result);
                }
                else
                {
                    // split the node
                    IndexNode splitNode = new IndexNode();
                    int splitPoint = _nodeCount / 2;

                    bool forceNext = false;
#if true
                    Debug.Assert(_nodes.Length == 8, "Immutable collections use a fixed branching factor of 8, so the algorithm does not need to account for odd-value branching factors.");
#else
                    if ((_nodeCount + 1) / 2 > splitPoint && index > splitPoint)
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

                    _nodes.Copy(splitPoint, ref splitNode._nodes, 0, _nodeCount - splitPoint);
                    CopyOffsetsTo(splitPoint, ref splitNode._offsets, 0, _nodeCount - splitPoint);
                    _nodes.MarkAsUnused(splitPoint, _nodeCount - splitPoint);
                    MarkOffsetsAsUnused(splitPoint, _nodeCount - splitPoint);

                    splitNode._nodeCount = _nodeCount - splitPoint;
                    int adjustment = splitNode.GetOffset(0);
                    for (int i = 0; i < splitNode._nodeCount; i++)
                        splitNode.SetOffset(i, splitNode.GetOffset(i) - adjustment);

                    splitNode._count = _count - adjustment;

                    _nodeCount = splitPoint;
                    _count = adjustment;

                    // insert the new element into the correct half
                    if (!forceNext && index <= splitPoint)
                        InsertIndex(false, index, node);
                    else
                        splitNode.InsertIndex(false, index - splitPoint, node);

                    return (this, splitNode);
                }
            }

            internal override void Validate(ValidationRules rules, Node? nextNode)
            {
                Debug.Assert(_nodes.Length >= 2, $"Assertion failed: {nameof(_nodes.Length)} >= 2");
                Debug.Assert(OffsetCapacity == _nodes.Length, $"Assertion failed: {nameof(OffsetCapacity)} == {nameof(_nodes)}.Length");
                Debug.Assert(_nodeCount >= 0 && _nodeCount <= _nodes.Length, $"Assertion failed: {nameof(_nodeCount)} >= 0 && {nameof(_nodeCount)} <= {nameof(_nodes)}.Length");

                // Only the last node is allowed to have a reduced number of children
                Debug.Assert(_nodeCount >= (_nodes.Length + 1) / 2 || nextNode == null, $"Assertion failed: {nameof(_nodeCount)} >= ({nameof(_nodes)}.Length + 1) / 2 || {nameof(nextNode)} == null");

                int sum = 0;
                for (int i = 0; i < _nodeCount; i++)
                {
                    _nodes[i].Validate(rules, i < _nodeCount - 1 ? _nodes[i + 1] : nextNode?.FirstChild);

                    Debug.Assert(GetOffset(i) == sum, $"Assertion failed: {nameof(_offsets)}[i] == {nameof(sum)}");

                    sum += _nodes[i].Count;
                }

                Debug.Assert(_count == sum, $"Assertion failed: {nameof(_count)} == {nameof(sum)}");

                for (int i = _nodeCount; i < _nodes.Length; i++)
                {
                    Debug.Assert(!RuntimeHelpers.IsReferenceOrContainsReferences<int>() || GetOffset(i) == 0, $"Assertion failed: {nameof(_offsets)}[i] == 0 when unused slots must be cleared");
                    Debug.Assert(_nodes[i] == null, $"Assertion failed: {nameof(_nodes)}[i] == null");
                }

                if (rules.HasFlag(ValidationRules.RequirePacked))
                {
                    Debug.Assert(nextNode == null || _nodeCount == _nodes.Length, $"Assertion failed: {nameof(nextNode)} == null || {nameof(_nodeCount)} == {nameof(_nodes)}.Length");
                }
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private int GetOffset(int index)
            {
#if NETCOREAPP3_0_OR_GREATER
                return _offsets.GetElement(index);
#else
                return _offsets[index];
#endif
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private void SetOffset(int index, int value)
            {
#if NETCOREAPP3_0_OR_GREATER
                _offsets = _offsets.WithElement(index, value);
#else
                _offsets[index] = value;
#endif
            }

            private void CopyOffsetsTo(int sourceIndex, ref OffsetBuffer destination, int destinationIndex, int count)
            {
#if NETCOREAPP3_0_OR_GREATER
                // Insertion can shift offsets within the same node.
                Vector256<int> source = _offsets;
                for (int i = 0; i < count; i++)
                {
                    destination = destination.WithElement(destinationIndex + i, source.GetElement(sourceIndex + i));
                }
#else
                _offsets.Copy(sourceIndex, ref destination, destinationIndex, count);
#endif
            }

            private void MarkOffsetsAsUnused(int index, int count)
            {
#if !NETCOREAPP3_0_OR_GREATER
                _offsets.MarkAsUnused(index, count);
#endif
            }
        }
    }
}
