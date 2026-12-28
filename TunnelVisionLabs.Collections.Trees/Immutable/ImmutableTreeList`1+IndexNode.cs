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
    using System.Runtime.InteropServices;
    using System.Runtime.Intrinsics;
#endif
#if NETCOREAPP3_0
    using System.Runtime.Intrinsics.X86;
#endif

#if NETCOREAPP3_0_OR_GREATER
    using OffsetBuffer = System.Runtime.Intrinsics.Vector256<int>;
#else
    using OffsetBuffer = TunnelVisionLabs.Collections.Trees.Immutable.FixedArray8<int>;
#endif

    public partial class ImmutableTreeList<T>
    {
        private sealed partial class IndexNode : Node
        {
            private OffsetBuffer _offsets;
            private FixedArray8<Node> _nodes;

            // Group the scalar fields so the runtime can place the offset vector before them without padding.
            private NodeState _state;

            private IndexNode()
            {
            }

            private IndexNode(IndexNode node)
            {
                // Routing ignores offsets beyond the active child count.
                _offsets = node._offsets;
                node._nodes.CopyTo(ref _nodes);
                _state = node._state;
                _state.Frozen = false;
            }

            internal IndexNode(Node child1, Node child2)
            {
                _nodes[0] = child1;
                _nodes[1] = child2;
                SetOffset(1, child1.Count);
                _state.NodeCount = 2;
                _state.Count = child1.Count + child2.Count;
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
                        current.SetOffset(i, current._state.Count);
                        current._nodes[i] = children[pageIndex + i];
                        current._state.Count += current._nodes[i].Count;
                    }

                    current._state.NodeCount = pageSize;
                }
            }

            /// <summary>Specifies the search direction and how to find a match within a leaf.</summary>
            /// <typeparam name="TArgument">The type of the predicate or value passed to each leaf.</typeparam>
            private interface ILeafSearch<TArgument>
            {
                /// <summary>Gets a value indicating whether to search backward.</summary>
                /// <value>
                /// <see langword="true"/> to visit children and their elements in reverse order, or
                /// <see langword="false"/> to visit them in forward order.
                /// </value>
                bool Backward { get; }

                /// <summary>Finds the first match in the specified search direction.</summary>
                /// <param name="leaf">The leaf to search.</param>
                /// <param name="range">The range to search, relative to the start of <paramref name="leaf"/>.</param>
                /// <param name="argument">The predicate to apply or the value to locate.</param>
                /// <returns>
                /// The zero-based index of the match in <paramref name="leaf"/>, or -1 if no element
                /// in <paramref name="range"/> matches.
                /// </returns>
                int Find(LeafNode leaf, TreeSpan range, in TArgument argument);
            }

            internal override int Count => _state.Count;

            internal int NodeCount => _state.NodeCount;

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

            internal override bool IsFrozen => _state.Frozen;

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
                if (!_state.Frozen)
                {
                    for (int i = 0; i < NodeCount; i++)
                    {
                        _nodes[i].Freeze();
                    }

                    FreezeAfterChildren();
                }
            }

            internal void FreezeAfterChildren()
            {
                if (!_state.RegularChildShiftIsValid)
                {
                    _state.RegularChildShift = GetRegularChildShift();
                    _state.RegularChildShiftIsValid = true;
                }

                _state.Frozen = true;
            }

            private byte GetRegularChildShift()
            {
                if (_state.NodeCount < 2)
                    return 0;

                int stride = GetOffset(1);
                if (stride <= 0 || (stride & (stride - 1)) != 0)
                    return 0;

                int previousOffset = stride;
                for (int i = 2; i < _state.NodeCount; i++)
                {
                    int offset = GetOffset(i);
                    if (offset - previousOffset != stride)
                        return 0;

                    previousOffset = offset;
                }

                // Encode the shift plus one. Zero selects the general router.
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

            internal override Node SetItem(int index, T value, bool freeze = false)
            {
                if (freeze)
                    return SetItemAndFreeze(index, value);

                IndexNode root = AsMutable();
                IndexNode page = root;
                while (true)
                {
                    int childIndex = page.GetChildIndex(index);
                    index -= page.GetOffset(childIndex);
                    Node child = page._nodes[childIndex];
                    if (child is IndexNode childPage)
                    {
                        IndexNode writableChild = childPage.AsMutable();
                        if (writableChild != childPage)
                            page._nodes[childIndex] = writableChild;

                        page = writableChild;
                    }
                    else
                    {
                        Node changedLeaf = ((LeafNode)child).SetItem(index, value);
                        if (changedLeaf != child)
                            page._nodes[childIndex] = changedLeaf;

                        return root;
                    }
                }
            }

#if NETFRAMEWORK
            internal override Node SetItemAndFreeze(int index, T value)
            {
                Debug.Assert(IsFrozen, "Only an immutable list publishes a replacement immediately.");

                int childIndex = GetChildIndex(index);
                Node child = GetChildAndAdjustIndex(childIndex, ref index);
                Node replacement = child.SetItemAndFreeze(index, value);
                var result = new IndexNode();

                // Select each reference in a local so the Framework JIT writes each final field once.
                Node child0 = childIndex == 0 ? replacement : _nodes._item0;
                result._nodes._item0 = child0;
                Node child1 = childIndex == 1 ? replacement : _nodes._item1;
                result._nodes._item1 = child1;
                Node child2 = childIndex == 2 ? replacement : _nodes._item2;
                result._nodes._item2 = child2;
                Node child3 = childIndex == 3 ? replacement : _nodes._item3;
                result._nodes._item3 = child3;
                Node child4 = childIndex == 4 ? replacement : _nodes._item4;
                result._nodes._item4 = child4;
                Node child5 = childIndex == 5 ? replacement : _nodes._item5;
                result._nodes._item5 = child5;
                Node child6 = childIndex == 6 ? replacement : _nodes._item6;
                result._nodes._item6 = child6;
                Node child7 = childIndex == 7 ? replacement : _nodes._item7;
                result._nodes._item7 = child7;

                // The children are frozen and their sizes are unchanged, so the cached routing still applies.
                result._offsets = _offsets;
                result._state = _state;
                return result;
            }

            private Node GetChildAndAdjustIndex(int childIndex, ref int index)
            {
                switch (childIndex)
                {
                case 0:
                    index -= _offsets.Item0;
                    return _nodes.Item0;
                case 1:
                    index -= _offsets.Item1;
                    return _nodes.Item1;
                case 2:
                    index -= _offsets.Item2;
                    return _nodes.Item2;
                case 3:
                    index -= _offsets.Item3;
                    return _nodes.Item3;
                case 4:
                    index -= _offsets.Item4;
                    return _nodes.Item4;
                case 5:
                    index -= _offsets.Item5;
                    return _nodes.Item5;
                case 6:
                    index -= _offsets.Item6;
                    return _nodes.Item6;
                case 7:
                    index -= _offsets.Item7;
                    return _nodes.Item7;
                default:
                    throw new IndexOutOfRangeException();
                }
            }
#else
            private IndexNode SetItemAndFreeze(int index, T value)
            {
                Debug.Assert(IsFrozen, "Only an immutable list publishes a replacement immediately.");

                IndexNode root = new IndexNode(this);
                IndexNode page = root;
                FixedArray8<IndexNode> ancestors = default;
                Stack<IndexNode>? overflow = null;
                int depth = 0;
                while (true)
                {
                    int childIndex = page.GetChildIndex(index);
                    index -= page.GetOffset(childIndex);
                    Node child = page._nodes[childIndex];
                    Debug.Assert(child.IsFrozen, "The original path is frozen.");
                    if (child is not IndexNode childPage)
                    {
                        page._nodes[childIndex] = ((LeafNode)child).SetItem(index, value, freeze: true);
                        page._state.Frozen = true;
                        break;
                    }

                    if (depth < ancestors.Length)
                    {
                        ancestors[depth++] = page;
                    }
                    else
                    {
                        (overflow ??= new Stack<IndexNode>()).Push(page);
                    }

                    var replacement = new IndexNode(childPage);
                    page._nodes[childIndex] = replacement;
                    page = replacement;
                }

                // Siblings still point to frozen nodes. Freeze each ancestor after its replacement child.
                while (overflow != null && overflow.Count > 0)
                    overflow.Pop()._state.Frozen = true;

                while (depth > 0)
                    ancestors[--depth]._state.Frozen = true;

                return root;
            }
#endif

            private int GetChildIndex(int index)
            {
                // The inclusive end of an empty span at the start of the list is -1.
                if (index < 0)
                    return -1;

                // The last child can have a different size, and insertions can ask for Count.
                if (_state.RegularChildShift != 0)
                    return Math.Min(index >> (_state.RegularChildShift - 1), _state.NodeCount - 1);

#if NETCOREAPP3_0_OR_GREATER
                if (Vector128.IsHardwareAccelerated)
                {
                    Debug.Assert(_state.NodeCount > 0 && _state.NodeCount <= Vector256<int>.Count, "The vector must cover every active child.");

                    int mask;
#if NETCOREAPP3_0
                    // A direct check avoids stack temporaries from the unused AVX2 path on .NET Core 3.0.
                    if (Avx2.IsSupported)
#else
                    if (Vector256.IsHardwareAccelerated)
#endif
                    {
                        Vector256<int> greater = Vector256.GreaterThan(_offsets, Vector256.Create(index));
                        mask = (int)Vector256.ExtractMostSignificantBits(greater);
                    }
                    else
                    {
                        Vector128<int> lower = _offsets.GetLower();
                        Vector128<int> upper = _offsets.GetUpper();
                        Vector128<int> rank = Vector128.Create(index);
                        int lowerMask = (int)Vector128.ExtractMostSignificantBits(Vector128.GreaterThan(lower, rank));
                        int upperMask = (int)Vector128.ExtractMostSignificantBits(Vector128.GreaterThan(upper, rank));
                        mask = lowerMask | (upperMask << Vector128<int>.Count);
                    }

                    // The first set bit marks the child after the match. The sentinel
                    // caps the result at the last active child even with stale offsets.
                    return BitOperations.TrailingZeroCount((uint)(mask | (1 << _state.NodeCount))) - 1;
                }
#endif

                if (_state.NodeCount <= 1)
                    return 0;

                int scalarMask = GetGreaterOffsetBit(index, _offsets.Item1)
                    | (GetGreaterOffsetBit(index, _offsets.Item2) << 1)
                    | (GetGreaterOffsetBit(index, _offsets.Item3) << 2)
                    | (GetGreaterOffsetBit(index, _offsets.Item4) << 3)
                    | (GetGreaterOffsetBit(index, _offsets.Item5) << 4)
                    | (GetGreaterOffsetBit(index, _offsets.Item6) << 5)
                    | (GetGreaterOffsetBit(index, _offsets.Item7) << 6);

                // The sentinel caps the result at the last child even when unused offsets are stale.
                return ScalarChildRouting.GetFirstSetBitIndex(scalarMask | (1 << (_state.NodeCount - 1)));
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int GetGreaterOffsetBit(int index, int offset)
            {
                // The difference between two nonnegative int values fits in an int.
                // The .NET Framework 4.8.1 x64 JIT uses sub and shr to extract the bit.
                // The equivalent offset > index ? 1 : 0 takes cmp, setg, and movzx.
                return (int)((uint)unchecked(index - offset) >> 31);
            }

            internal override (LeafNode leafNode, int offset) GetLeafNode(int index)
            {
                Debug.Assert(index >= 0 && index < Count, $"Assertion failed: {nameof(index)} >= 0 && {nameof(index)} < {nameof(Count)}");

                if (index == 0)
                    return (FirstLeaf, 0);

                int pageIndex = GetChildIndex(index);
                return _nodes[pageIndex].GetLeafNode(index - GetOffset(pageIndex));
            }

            /// <summary>Finds the leaf containing the specified element and identifies the leaf's parent.</summary>
            /// <param name="index">
            /// The zero-based index of the element in this subtree. The index must be less than <see cref="Count"/>.
            /// </param>
            /// <param name="offset">When this method returns, contains the zero-based index of the element in the leaf.</param>
            /// <param name="parent">When this method returns, contains the immediate parent of the leaf.</param>
            /// <param name="slot">
            /// When this method returns, contains the zero-based index of the leaf in <paramref name="parent"/>.
            /// </param>
            /// <returns>The leaf containing the element at <paramref name="index"/>.</returns>
            internal LeafNode LocateLeaf(int index, out int offset, out IndexNode parent, out int slot)
            {
                parent = this;
                while (true)
                {
                    slot = index == 0 ? 0 : parent.GetChildIndex(index);
                    if (slot != 0)
                        index -= parent.GetOffset(slot);

                    Node child = parent._nodes[slot];
                    if (child is LeafNode leaf)
                    {
                        offset = index;
                        return leaf;
                    }

                    parent = (IndexNode)child;
                }
            }

            /// <summary>Gets the leaf that follows the specified child of this node.</summary>
            /// <param name="slot">
            /// On entry, the zero-based index of the current leaf in this node. On return, the index
            /// of the next leaf in this node, or the original index if the current leaf is the last child.
            /// </param>
            /// <returns>The next child of this node, or <see langword="null"/> if the current leaf is the last child.</returns>
            /// <remarks>All children of this node must be leaves.</remarks>
            internal LeafNode? NextLeaf(ref short slot)
            {
                int next = slot + 1;
                if (next == _state.NodeCount)
                    return null;

                slot = (short)next;
                return (LeafNode)_nodes[next];
            }

            internal override int IndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                if (span.IsEmpty)
                    return -1;

                if (span.Count == Count && _nodes[0] is LeafNode)
                {
                    for (int i = 0; i < _state.NodeCount; i++)
                    {
                        var leaf = (LeafNode)_nodes[i];
                        int found = leaf.IndexOf(item, leaf.Span, equalityComparer);
                        if (found >= 0)
                            return GetOffset(i) + found;
                    }

                    return -1;
                }

                int slot = span.Start == 0 ? 0 : GetChildIndex(span.Start);
                int offset = GetOffset(slot);
                int first = span.Start - offset;
                int remaining = span.Count;
                while (remaining != 0)
                {
                    Node child = _nodes[slot];
                    int count = Math.Min(remaining, child.Count - first);
                    var range = new TreeSpan(first, count);
                    int found = child.IndexOf(item, range, equalityComparer);
                    if (found >= 0)
                        return offset + found;

                    remaining -= count;
                    offset += child.Count;
                    first = 0;
                    slot++;
                }

                return -1;
            }

            internal override int LastIndexOf(T item, TreeSpan span, IEqualityComparer<T> equalityComparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");

                if (span.IsEmpty)
                    return -1;

                int end = span.EndInclusive;
                int slot = _state.NodeCount - 1;
                if (end != Count - 1)
                {
                    Node child = _nodes[0];
                    if (end < child.Count)
                        return child.LastIndexOf(item, span, equalityComparer);

                    slot = GetChildIndex(end);
                }

                while (end >= span.Start)
                {
                    int offset = GetOffset(slot);
                    Node child = _nodes[slot];
                    int first = Math.Max(span.Start - offset, 0);
                    var range = new TreeSpan(first, end - offset - first + 1);
                    int found = child.LastIndexOf(item, range, equalityComparer);
                    if (found >= 0)
                        return offset + found;

                    end = offset - 1;
                    slot--;
                }

                return -1;
            }

            internal override Node Append(T item, bool freeze, out bool split)
            {
                Debug.Assert(!freeze || IsFrozen, "An immutable append starts from a frozen path.");

                int childCount = _state.NodeCount;
                int lastIndex = childCount - 1;
                Node lastChild = _nodes[lastIndex];
                Node updated = lastChild.Append(item, freeze, out bool childSplit);
                split = childSplit && childCount == _nodes.Length;
                if (split)
                {
                    IndexNode sibling = CreateAppendSibling(updated);
                    if (freeze)
                        sibling.FreezeAfterChildren();

                    return sibling;
                }

                IndexNode result = AsMutable();
                if (childSplit)
                {
                    result.SetOffset(childCount, _state.Count);
                    result._nodes[childCount] = updated;
                    result._state.NodeCount++;
                }
                else if (updated != lastChild)
                {
                    result._nodes[lastIndex] = updated;
                }

                result._state.Count++;
                if (freeze)
                    result.FreezeAfterChildren();

                return result;
            }

            internal override (Node currentNode, Node? splitNode) Insert(int index, T item, bool freeze = false)
            {
                Debug.Assert(!freeze || IsFrozen, "An immutable insertion starts from a frozen path.");

                int pageIndex = GetChildIndex(index);
#if NETFRAMEWORK
                int childOffset = index;
                Node child = GetChildAndAdjustIndex(pageIndex, ref childOffset);
#else
                int childOffset = index - GetOffset(pageIndex);
                Node child = _nodes[pageIndex];
#endif
                (Node currentChild, Node? splitChild) = child.Insert(childOffset, item, freeze);

                IndexNode result = AsMutable();
                if (currentChild != child)
                    result._nodes[pageIndex] = currentChild;

                // The original child and its new sibling together contain one extra element.
                // InsertIndex will account for the sibling after this node accounts for the left child.
                int delta = 1 - (splitChild?.Count ?? 0);
                if (pageIndex + 1 < result._state.NodeCount)
                    result.AdjustOffsets(pageIndex + 1, delta);

                result._state.Count += delta;
                (IndexNode current, IndexNode? siblingNode) = splitChild == null
                    ? (result, null)
                    : result.InsertIndex(false, pageIndex + 1, splitChild);

                if (freeze)
                {
                    current.FreezeAfterChildren();
                    siblingNode?.FreezeAfterChildren();
                }

                return (current, siblingNode);
            }

            private static IndexNode CreateAppendSibling(Node child)
            {
                var sibling = new IndexNode();
                sibling._nodes[0] = child;
                sibling._state.NodeCount = 1;
                sibling._state.Count = child.Count;
                return sibling;
            }

            internal override Node RemoveLast(bool freeze = false)
            {
                Debug.Assert(_state.Count > 1, $"Assertion failed: _state.Count > 1");

                IndexNode result = AsMutable();
                Node lastNode = result._nodes[result._state.NodeCount - 1];
                if (lastNode.Count == 1)
                {
                    result._state.NodeCount--;
                    result.SetOffset(result._state.NodeCount, default);
                    result._nodes[result._state.NodeCount] = null!;
                }
                else
                {
                    result._nodes[result._state.NodeCount - 1] = lastNode.RemoveLast(freeze);
                }

                result._state.Count--;
                if (freeze)
                    result.FreezeAfterChildren();

                return result;
            }

            internal override (Node currentNode, Node? nextNode) RemoveAt(int index, Node? nextNode, bool freeze = false)
            {
                Debug.Assert(!freeze || IsFrozen, "An immutable removal starts from a frozen path.");

                int pageIndex = GetChildIndex(index);
                int successorIndex = pageIndex + 1;
#if NETFRAMEWORK
                int childOffset = index;
                Node child = GetChildAndAdjustIndex(pageIndex, ref childOffset);
#else
                int childOffset = index - GetOffset(pageIndex);
                Node child = _nodes[pageIndex];
#endif
                Node? successor = successorIndex < _state.NodeCount ? _nodes[successorIndex] : nextNode?.FirstChild;
                int successorCount = successor?.Count ?? 0;
                (Node changedChild, Node? changedSuccessor) = child.RemoveAt(childOffset, successor, freeze);

                IndexNode result = AsMutable();
                if (changedChild != child)
                    result._nodes[pageIndex] = changedChild;

                if (changedSuccessor == successor && (changedSuccessor?.Count ?? 0) == successorCount)
                {
                    if (successorIndex < result._state.NodeCount)
                        result.AdjustOffsets(successorIndex, -1);

                    result._state.Count--;
                    if (freeze)
                        result.FreezeAfterChildren();

                    return (result, nextNode);
                }

                IndexNode? next = result.RebalanceAfterRemoval(pageIndex, successorCount, changedSuccessor, (IndexNode?)nextNode);
                if (freeze)
                {
                    result.FreezeAfterChildren();
                    if (next != null && !next.IsFrozen)
                        next.FreezeAfterChildren();
                }

                return (result, next);
            }

            private IndexNode? RebalanceAfterRemoval(int pageIndex, int successorCount, Node? changedSuccessor, IndexNode? nextIndex)
            {
                int successorIndex = pageIndex + 1;
                bool hasLocalSuccessor = successorIndex < _state.NodeCount;
                if (changedSuccessor != null)
                {
                    // The added elements in the edited child came from its successor.
                    int movedCount = successorCount - changedSuccessor.Count;
                    if (hasLocalSuccessor)
                    {
                        _nodes[successorIndex] = changedSuccessor;
                        SetOffset(successorIndex, GetOffset(successorIndex) + movedCount - 1);
                        if (successorIndex + 1 < _state.NodeCount)
                            AdjustOffsets(successorIndex + 1, -1);

                        _state.Count--;
                    }
                    else
                    {
                        Debug.Assert(nextIndex is not null, "The successor belongs to the next index node.");
                        nextIndex = nextIndex.AsMutable();
                        nextIndex._nodes[0] = changedSuccessor;
                        if (nextIndex._state.NodeCount > 1)
                            nextIndex.AdjustOffsets(1, -movedCount);

                        _state.Count += movedCount - 1;
                        nextIndex._state.Count -= movedCount;
                    }

                    return nextIndex;
                }

                if (hasLocalSuccessor)
                {
                    // Remove the merged child and shift the later children back by one element.
                    int remaining = _state.NodeCount - successorIndex - 1;
                    if (remaining != 0)
                    {
                        _nodes.CopyTo(successorIndex + 1, ref _nodes, successorIndex, remaining);
                        CopyOffsetsTo(successorIndex + 1, ref _offsets, successorIndex, remaining);
                    }

                    RemoveLastChild();
                    _state.Count--;
                    if (remaining != 0)
                        AdjustOffsets(successorIndex, -1);
                }
                else
                {
                    Debug.Assert(nextIndex is not null, "The merged child belonged to the next index node.");
                    if (nextIndex._state.NodeCount == 1)
                    {
                        _state.Count += successorCount - 1;
                        return null;
                    }

                    // Fill the first slot of the next index with the merged child.
                    nextIndex = nextIndex.AsMutable();
                    Node mergedChild = _nodes[pageIndex];
                    nextIndex._nodes[0] = mergedChild;
                    nextIndex.AdjustOffsets(1, mergedChild.Count - successorCount);
                    nextIndex._state.Count += mergedChild.Count - successorCount;
                    _state.Count = GetOffset(pageIndex);
                    RemoveLastChild();
                }

                if (_state.NodeCount >= _nodes.Length / 2 || nextIndex == null)
                    return nextIndex;

                int firstSlot = _state.NodeCount;
                int nextCount = nextIndex._state.NodeCount;
                bool merge = firstSlot + nextCount <= _nodes.Length;
                int transferCount = merge ? nextCount : nextCount - (_nodes.Length / 2);
                int elementCount = merge ? nextIndex.Count : nextIndex.GetOffset(transferCount);

                nextIndex._nodes.CopyTo(0, ref _nodes, firstSlot, transferCount);
                nextIndex.CopyOffsetsTo(0, ref _offsets, firstSlot, transferCount);
                _state.NodeCount += transferCount;

                // Offsets copied from the next node are relative to its start.
                AdjustOffsets(firstSlot, _state.Count);
                _state.Count += elementCount;

                if (merge)
                    return null;

                nextIndex = nextIndex.AsMutable();
                int kept = nextCount - transferCount;
                nextIndex._nodes.CopyTo(transferCount, ref nextIndex._nodes, 0, kept);
                nextIndex.CopyOffsetsTo(transferCount, ref nextIndex._offsets, 0, kept);
                nextIndex._nodes.MarkAsUnused(kept, transferCount);
                nextIndex._state.NodeCount = kept;
                nextIndex.AdjustOffsets(0, -elementCount);
                nextIndex._state.Count -= elementCount;
                return nextIndex;
            }

            private void RemoveLastChild()
            {
                _state.NodeCount--;
                _nodes[_state.NodeCount] = null!;
            }

            internal override Node Sort(TreeSpan span, IComparer<T> comparer)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

                if (IsFrozen)
                    return AsMutable().Sort(span, comparer);

                int firstPage = GetChildIndex(span.Start);
                int lastPage = firstPage;
                for (int i = firstPage; i < _state.NodeCount; i++)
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
                    int lastPageOfSegment = Math.Min(_state.NodeCount - 1, firstPageOfSegment + segmentPageCount - 1);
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

                if (span.IsEmpty)
                    return -1;

                int slot = span.Start == 0 ? 0 : GetChildIndex(span.Start);
                int offset = GetOffset(slot);
                int first = span.Start - offset;
                int remaining = span.Count;
                while (remaining != 0)
                {
                    Node child = _nodes[slot];
                    int count = Math.Min(remaining, child.Count - first);
                    var range = new TreeSpan(first, count);
                    int found = child.FindIndex(range, match);
                    if (found >= 0)
                        return offset + found;

                    remaining -= count;
                    offset += child.Count;
                    first = 0;
                    slot++;
                }

                return -1;
            }

            internal override int FindLastIndex(TreeSpan span, Predicate<T> match)
            {
                Debug.Assert(span.IsSubspanOf(Span), $"Assertion failed: {nameof(span)}.IsSubspanOf({nameof(Span)})");
                Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

                if (span.IsEmpty)
                    return -1;

                int end = span.EndInclusive;
                int slot = _state.NodeCount - 1;
                if (end != Count - 1)
                {
                    Node child = _nodes[0];
                    if (end < child.Count)
                        return child.FindLastIndex(span, match);

                    slot = GetChildIndex(end);
                }

                while (end >= span.Start)
                {
                    int offset = GetOffset(slot);
                    Node child = _nodes[slot];
                    int first = Math.Max(span.Start - offset, 0);
                    var range = new TreeSpan(first, end - offset - first + 1);
                    int found = child.FindLastIndex(range, match);
                    if (found >= 0)
                        return offset + found;

                    end = offset - 1;
                    slot--;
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

                Debug.Assert(lowPage >= 0 && lowPage < _state.NodeCount, $"Assertion failed: {nameof(lowPage)} >= 0 && {nameof(lowPage)} < {nameof(_state.NodeCount)}");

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
                for (int i = _state.NodeCount - 1; i >= 0; i--)
                {
                    convertedNextChild = _nodes[i].ConvertAll(converter, convertedNextChild);
                    result._nodes[i] = convertedNextChild;
                }

                CopyOffsetsTo(0, ref result._offsets, 0, _state.NodeCount);
                result._state.Count = _state.Count;
                result._state.NodeCount = _state.NodeCount;
                return result;
            }

            private static (Node currentNode, Node? nextNode) TrimExcessImpl(IndexNode currentNode, IndexNode? nextNode)
            {
                for (int i = 0; i < currentNode._state.NodeCount; i++)
                {
                    Node originalChild = currentNode._nodes[i];
                    int originalChildCount = originalChild.Count;
                    Node? originalNextChild = i < currentNode._state.NodeCount - 1 ? currentNode._nodes[i + 1] : nextNode?.FirstChild;
                    (Node currentChild, Node? nextChild) = originalChild.TrimExcessImpl(originalNextChild);
                    if (originalChildCount == currentChild.Count)
                        continue;

                    currentNode = currentNode.AsMutable();
                    currentNode._nodes[i] = currentChild;
                    if (nextChild == null)
                    {
                        if (i < currentNode._state.NodeCount - 1)
                        {
                            // nextChild belonged to currentNode
                            for (int j = i + 1; j < currentNode._state.NodeCount - 1; j++)
                            {
                                currentNode.SetOffset(j, currentNode.GetOffset(j + 1));
                                currentNode._nodes[j] = currentNode._nodes[j + 1];
                            }

                            currentNode.SetOffset(currentNode._state.NodeCount - 1, default);
                            currentNode._nodes[currentNode._state.NodeCount - 1] = null!;
                            currentNode._state.NodeCount--;
                        }
                        else
                        {
                            // nextChild belonged to nextNode
                            Debug.Assert(nextNode is object, $"Assertion failed: {nameof(nextNode)} is object");

                            if (nextNode._state.NodeCount == 1)
                            {
                                int movedCount = currentChild.Count - originalChildCount;
                                currentNode._state.Count += movedCount;
                                nextNode = null;
                            }
                            else
                            {
                                int movedCount = currentChild.Count - originalChildCount;
                                nextNode = nextNode.AsMutable();
                                for (int j = 0; j < nextNode._state.NodeCount - 1; j++)
                                {
                                    nextNode.SetOffset(j, nextNode.GetOffset(j + 1) - movedCount);
                                    nextNode._nodes[j] = nextNode._nodes[j + 1];
                                }

                                nextNode.SetOffset(nextNode._state.NodeCount - 1, default);
                                nextNode._nodes[nextNode._state.NodeCount - 1] = null!;
                                nextNode._state.NodeCount--;
                                currentNode._state.Count += movedCount;
                                nextNode._state.Count -= movedCount;
                            }
                        }
                    }
                    else
                    {
                        Debug.Assert(nextChild.Count > 0, $"Assertion failed: nextChild.Count > 0");

                        if (i < currentNode._state.NodeCount - 1)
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
                            for (int j = 1; j < nextNode._state.NodeCount; j++)
                            {
                                nextNode.SetOffset(j, nextNode.GetOffset(j) - movedCount);
                            }

                            currentNode._state.Count += movedCount;
                            nextNode._state.Count -= movedCount;
                        }
                    }

                    // Process the current node again since changes were made
                    i--;
                }

                if (currentNode._state.NodeCount < currentNode._nodes.Length && nextNode != null)
                {
                    currentNode = currentNode.AsMutable();
                    nextNode = nextNode.AsMutable();
                    int elementsToMove = Math.Min(currentNode._nodes.Length - currentNode._state.NodeCount, nextNode.NodeCount);
                    nextNode._nodes.CopyTo(0, ref currentNode._nodes, currentNode._state.NodeCount, elementsToMove);
                    for (int i = currentNode._state.NodeCount; i < currentNode._state.NodeCount + elementsToMove; i++)
                    {
                        currentNode.SetOffset(i, currentNode.GetOffset(i - 1) + currentNode._nodes[i - 1].Count);
                    }

                    currentNode._state.NodeCount += elementsToMove;
                    currentNode._state.Count = currentNode.GetOffset(currentNode._state.NodeCount - 1) + currentNode._nodes[currentNode._state.NodeCount - 1].Count;

                    nextNode._nodes.CopyTo(elementsToMove, ref nextNode._nodes, 0, nextNode._state.NodeCount - elementsToMove);
                    nextNode._state.NodeCount -= elementsToMove;
                    nextNode.MarkOffsetsAsUnused(nextNode._state.NodeCount, elementsToMove);
                    nextNode._nodes.MarkAsUnused(nextNode._state.NodeCount, elementsToMove);
                    for (int i = 1; i < nextNode._state.NodeCount; i++)
                    {
                        nextNode.SetOffset(i, nextNode.GetOffset(i - 1) + nextNode._nodes[i - 1].Count);
                    }

                    if (nextNode._state.NodeCount > 0)
                        nextNode._state.Count = nextNode.GetOffset(nextNode._state.NodeCount - 1) + nextNode._nodes[nextNode._state.NodeCount - 1].Count;
                    else
                        nextNode = null;
                }

                return (currentNode, nextNode);
            }

            internal override (Node currentNode, Node? nextNode) TrimExcessImpl(Node? nextNode)
            {
                return TrimExcessImpl(this, (IndexNode?)nextNode);
            }

            /// <summary>Searches a range of the builder for an element that satisfies a predicate.</summary>
            /// <param name="root">The root of the builder when the search begins.</param>
            /// <param name="span">The range to search, relative to the start of <paramref name="root"/>.</param>
            /// <param name="match">The predicate to apply to each element until it returns <see langword="true"/>.</param>
            /// <param name="backward">
            /// <see langword="true"/> to search from the end of the range, or <see langword="false"/>
            /// to search from the beginning.
            /// </param>
            /// <returns>
            /// The zero-based index in <paramref name="root"/> of the first match in the search
            /// direction, or -1 if the range is empty or no element satisfies <paramref name="match"/>.
            /// </returns>
            /// <remarks>
            /// The search retains <paramref name="root"/> even if <paramref name="match"/> modifies
            /// the builder. A writable index node uses each child's current bounds. Within a leaf,
            /// the search range is fixed on entry. The returned index may no longer be valid in
            /// the modified builder.
            /// </remarks>
            internal static int SearchBuilder(Node root, TreeSpan span, Predicate<T> match, bool backward)
            {
                if (root is IndexNode { IsFrozen: false } page && !span.IsEmpty)
                {
                    return backward
                        ? page.SearchWritable(span, default(ReversePredicateSearch), in match)
                        : page.SearchWritable(span, default(ForwardPredicateSearch), in match);
                }

                return backward ? root.FindLastIndex(span, match) : root.FindIndex(span, match);
            }

            /// <summary>Searches a range of the builder for an element equal to the specified value.</summary>
            /// <param name="root">The root of the builder when the search begins.</param>
            /// <param name="span">The range to search, relative to the start of <paramref name="root"/>.</param>
            /// <param name="item">The value to locate.</param>
            /// <param name="comparer">
            /// The equality comparer to use. Each comparison takes <paramref name="item"/> as its
            /// first argument and the element being examined as its second.
            /// </param>
            /// <param name="backward">
            /// <see langword="true"/> to search from the end of the range, or <see langword="false"/>
            /// to search from the beginning.
            /// </param>
            /// <returns>
            /// The zero-based index in <paramref name="root"/> of the first equal element in the
            /// search direction, or -1 if the range is empty or no element equals <paramref name="item"/>.
            /// </returns>
            /// <remarks>
            /// The search retains <paramref name="root"/> even if <paramref name="comparer"/> modifies
            /// the builder. A writable index node uses each child's current bounds. Within a leaf,
            /// the search range is fixed on entry. The returned index may no longer be valid in
            /// the modified builder.
            /// </remarks>
            internal static int SearchBuilder(Node root, TreeSpan span, in T item, IEqualityComparer<T> comparer, bool backward)
            {
                if (root is IndexNode { IsFrozen: false } page && !span.IsEmpty)
                {
                    return backward
                        ? page.SearchWritable(span, new ReverseValueSearch(comparer), in item)
                        : page.SearchWritable(span, new ForwardValueSearch(comparer), in item);
                }

                return backward ? root.LastIndexOf(item, span, comparer) : root.IndexOf(item, span, comparer);
            }

            /// <summary>Searches a subtree whose child boundaries can change during the search.</summary>
            /// <typeparam name="TSearch">The type that specifies the direction and searches each leaf.</typeparam>
            /// <typeparam name="TArgument">The type of the predicate or value passed to each leaf.</typeparam>
            /// <param name="span">The nonempty range to search, relative to the start of this node.</param>
            /// <param name="search">The search to perform on each leaf.</param>
            /// <param name="argument">The predicate to apply or the value to locate.</param>
            /// <returns>
            /// The zero-based index of the first match in the search direction, relative to this
            /// node, or -1 if no match is found.
            /// </returns>
            /// <remarks>
            /// A predicate or equality comparison can change the size or position of a child.
            /// Before visiting a child, the search intersects its current bounds with the original
            /// range. When a child reports a match, the search reads the offset of that child slot
            /// again to translate the result to an index in this node.
            /// <para>
            /// Passing <paramref name="argument"/> by reference avoids copying a large search value
            /// at each level of the tree.
            /// </para>
            /// </remarks>
            private int SearchWritable<TSearch, TArgument>(TreeSpan span, TSearch search, in TArgument argument)
                where TSearch : struct, ILeafSearch<TArgument>
            {
                bool backward = search.Backward;
                int step = backward ? -1 : 1;
                int firstIndex = span.Start;
                int endExclusive = span.EndExclusive;
                int start = backward ? endExclusive - 1 : firstIndex;
                int slot;
                if (endExclusive < _state.Count && endExclusive <= _nodes[0].Count)
                {
                    // Child zero has the same coordinates as its parent, even after an edit.
                    Node child = _nodes[0];
                    int found = child is LeafNode leaf
                        ? search.Find(leaf, span, in argument)
                        : ((IndexNode)child).SearchWritable(span, search, in argument);
                    if (found >= 0 || backward || _state.NodeCount < 2 || endExclusive <= GetOffset(1))
                        return found;

                    // A callback shortened the first child and brought its successor into range.
                    slot = 1;
                }
                else if (backward && endExclusive == _state.Count)
                {
                    slot = _state.NodeCount - 1;
                }
                else if (start == 0 || _state.NodeCount == 1 || start < GetOffset(1))
                {
                    slot = 0;
                }
                else
                {
                    slot = GetChildIndex(start);
                }

                // Siblings have the same height. A complete leaf page can be scanned
                // without mapping offsets as long as it still fits the original range.
                if (firstIndex == 0 && endExclusive == _state.Count && _nodes[slot] is LeafNode)
                {
                    int capacity = LeafNode.Capacity;
                    var fullLeaf = new TreeSpan(0, capacity);
                    for (; (uint)slot < (uint)_state.NodeCount && _state.Count <= endExclusive; slot += step)
                    {
                        var leaf = (LeafNode)_nodes[slot];
                        int found = leaf.Count == capacity
                            ? search.Find(leaf, fullLeaf, in argument)
                            : search.Find(leaf, leaf.Span, in argument);
                        if (found >= 0)
                            return GetOffset(slot) + found;
                    }
                }

                for (; slot >= 0; slot += step)
                {
                    if (slot >= _state.NodeCount)
                    {
                        if (!backward || _state.NodeCount == 0)
                            break;

                        slot = _state.NodeCount - 1;
                    }

                    Node child = _nodes[slot];
                    int offset = slot == 0 ? 0 : GetOffset(slot);
                    int first = Math.Max(0, firstIndex - offset);
                    int limit = Math.Min(child.Count, endExclusive - offset);
                    if (first >= limit)
                        break;

                    var range = TreeSpan.FromBounds(first, limit);
                    int found = child is LeafNode partialLeaf
                        ? search.Find(partialLeaf, range, in argument)
                        : ((IndexNode)child).SearchWritable(range, search, in argument);
                    if (found >= 0)
                        return slot == 0 ? found : GetOffset(slot) + found;
                }

                return -1;
            }

            private TreeSpan MapSpanDownToChild(TreeSpan span, int childIndex)
            {
                Debug.Assert(childIndex >= 0 && childIndex < _state.NodeCount, $"Assertion failed: {nameof(childIndex)} >= 0 && {nameof(childIndex)} < {nameof(_state.NodeCount)}");

                // Offset the input span
                TreeSpan mappedFullSpan = span.Offset(-GetOffset(childIndex));

                // Return the intersection
                return TreeSpan.Intersect(mappedFullSpan, _nodes[childIndex].Span);
            }

            private (IndexNode currentNode, IndexNode? splitNode) InsertIndex(bool isAppend, int index, Node node)
            {
                Debug.Assert(!IsFrozen, $"Assertion failed: !{nameof(IsFrozen)}");

                if (_state.NodeCount < _nodes.Length)
                {
                    if (index < _state.NodeCount)
                    {
                        _nodes.CopyTo(index, ref _nodes, index + 1, _state.NodeCount - index);
                        CopyOffsetsTo(index, ref _offsets, index + 1, _state.NodeCount - index);
                    }
                    else
                    {
                        SetOffset(_state.NodeCount, Count);
                    }

                    _nodes[index] = node;
                    _state.NodeCount++;

                    int delta = node.Count;
                    if (index + 1 < _state.NodeCount)
                        AdjustOffsets(index + 1, delta);

                    _state.Count += delta;
                    return (this, null);
                }

                if (isAppend)
                {
                    // A new sibling can hold the appended child without changing this node.
                    return (this, CreateAppendSibling(node));
                }
                else
                {
                    // split the node
                    IndexNode splitNode = new IndexNode();
                    int splitPoint = _state.NodeCount / 2;

                    bool forceNext = false;
#if true
                    Debug.Assert(_nodes.Length == 8, "Immutable collections use a fixed branching factor of 8, so the algorithm does not need to account for odd-value branching factors.");
#else
                    if ((_state.NodeCount + 1) / 2 > splitPoint && index > splitPoint)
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

                    _nodes.CopyTo(splitPoint, ref splitNode._nodes, 0, _state.NodeCount - splitPoint);
                    CopyOffsetsTo(splitPoint, ref splitNode._offsets, 0, _state.NodeCount - splitPoint);
                    _nodes.MarkAsUnused(splitPoint, _state.NodeCount - splitPoint);
                    MarkOffsetsAsUnused(splitPoint, _state.NodeCount - splitPoint);

                    splitNode._state.NodeCount = _state.NodeCount - splitPoint;
                    int adjustment = splitNode.GetOffset(0);
                    splitNode.AdjustOffsets(0, -adjustment);

                    splitNode._state.Count = _state.Count - adjustment;

                    _state.NodeCount = splitPoint;
                    _state.Count = adjustment;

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
                Debug.Assert(_state.NodeCount >= 0 && _state.NodeCount <= _nodes.Length, $"Assertion failed: {nameof(_state.NodeCount)} >= 0 && {nameof(_state.NodeCount)} <= {nameof(_nodes)}.Length");
                Debug.Assert(!_state.Frozen || _state.RegularChildShiftIsValid, "A frozen node has computed its routing shift.");
                Debug.Assert(_state.RegularChildShift == (_state.RegularChildShiftIsValid ? GetRegularChildShift() : 0), "The routing shift matches the active offsets when valid.");

                // Only the last node is allowed to have a reduced number of children
                Debug.Assert(_state.NodeCount >= (_nodes.Length + 1) / 2 || nextNode == null, $"Assertion failed: {nameof(_state.NodeCount)} >= ({nameof(_nodes)}.Length + 1) / 2 || {nameof(nextNode)} == null");

                int sum = 0;
                for (int i = 0; i < _state.NodeCount; i++)
                {
                    Debug.Assert(!_state.Frozen || _nodes[i].IsFrozen, "A frozen index node has frozen children.");
                    _nodes[i].Validate(rules, i < _state.NodeCount - 1 ? _nodes[i + 1] : nextNode?.FirstChild);

                    Debug.Assert(GetOffset(i) == sum, $"Assertion failed: {nameof(_offsets)}[i] == {nameof(sum)}");

                    sum += _nodes[i].Count;
                }

                Debug.Assert(_state.Count == sum, $"Assertion failed: {nameof(_state.Count)} == {nameof(sum)}");

                for (int i = _state.NodeCount; i < _nodes.Length; i++)
                {
                    Debug.Assert(!RuntimeHelpers.IsReferenceOrContainsReferences<int>() || GetOffset(i) == 0, $"Assertion failed: {nameof(_offsets)}[i] == 0 when unused slots must be cleared");
                    Debug.Assert(_nodes[i] == null, $"Assertion failed: {nameof(_nodes)}[i] == null");
                }

                if (rules.HasFlag(ValidationRules.RequirePacked))
                {
                    Debug.Assert(nextNode == null || _state.NodeCount == _nodes.Length, $"Assertion failed: {nameof(nextNode)} == null || {nameof(_state.NodeCount)} == {nameof(_nodes)}.Length");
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
                _state.InvalidateRegularChildShift();
#if NETCOREAPP3_0_OR_GREATER
                _offsets = _offsets.WithElement(index, value);
#else
                _offsets[index] = value;
#endif
            }

            private void AdjustOffsets(int index, int delta)
            {
                int count = _state.NodeCount;
                Debug.Assert(index >= 0 && index < count, "The offset range starts at an active child.");

                _state.InvalidateRegularChildShift();
#if NET8_0_OR_GREATER
                if (Vector256.IsHardwareAccelerated)
                {
                    // Routing ignores offsets beyond the active child count.
                    var lanes = Vector256.Create(0, 1, 2, 3, 4, 5, 6, 7);
                    var mask = Vector256.GreaterThan(lanes, Vector256.Create(index - 1));
                    _offsets += mask & Vector256.Create(delta);
                    return;
                }
#endif

#if NETCOREAPP3_0_OR_GREATER
                Span<int> offsets = MemoryMarshal.Cast<Vector256<int>, int>(MemoryMarshal.CreateSpan(ref _offsets, 1));
                for (int i = index; i < count; i++)
                    offsets[i] += delta;
#elif NETFRAMEWORK
                // Inactive offsets do not participate in routing.
                switch (index)
                {
                case 0:
                    _offsets._item0 += delta;
                    goto case 1;
                case 1:
                    _offsets._item1 += delta;
                    goto case 2;
                case 2:
                    _offsets._item2 += delta;
                    goto case 3;
                case 3:
                    _offsets._item3 += delta;
                    goto case 4;
                case 4:
                    _offsets._item4 += delta;
                    goto case 5;
                case 5:
                    _offsets._item5 += delta;
                    goto case 6;
                case 6:
                    _offsets._item6 += delta;
                    goto case 7;
                case 7:
                    _offsets._item7 += delta;
                    break;
                }
#else
                for (int i = index; i < count; i++)
                    _offsets[i] += delta;
#endif
            }

            private void CopyOffsetsTo(int sourceIndex, ref OffsetBuffer destination, int destinationIndex, int count)
            {
#if NETCOREAPP3_0_OR_GREATER
                Span<int> sourceOffsets = MemoryMarshal.Cast<Vector256<int>, int>(MemoryMarshal.CreateSpan(ref _offsets, 1));
                Span<int> destinationOffsets = MemoryMarshal.Cast<Vector256<int>, int>(MemoryMarshal.CreateSpan(ref destination, 1));
                sourceOffsets.Slice(sourceIndex, count).CopyTo(destinationOffsets.Slice(destinationIndex, count));
#else
                _offsets.CopyTo(sourceIndex, ref destination, destinationIndex, count);
#endif
            }

            private void MarkOffsetsAsUnused(int index, int count)
            {
#if !NETCOREAPP3_0_OR_GREATER
                _offsets.MarkAsUnused(index, count);
#endif
            }

            /// <summary>Searches leaves in forward order for an element that satisfies a predicate.</summary>
            private readonly struct ForwardPredicateSearch : ILeafSearch<Predicate<T>>
            {
                /// <summary>Gets a value indicating whether to search backward.</summary>
                /// <value>Always <see langword="false"/>.</value>
                public bool Backward => false;

                /// <summary>Finds the first element in the range that satisfies a predicate.</summary>
                /// <param name="leaf">The leaf to search.</param>
                /// <param name="range">The range to search, relative to the start of <paramref name="leaf"/>.</param>
                /// <param name="match">The predicate to apply to each element until it returns <see langword="true"/>.</param>
                /// <returns>The zero-based index of the first match in <paramref name="leaf"/>, or -1 if no match is found.</returns>
                public int Find(LeafNode leaf, TreeSpan range, in Predicate<T> match) => leaf.FindIndex(range, match);
            }

            /// <summary>Searches leaves in reverse order for an element that satisfies a predicate.</summary>
            private readonly struct ReversePredicateSearch : ILeafSearch<Predicate<T>>
            {
                /// <summary>Gets a value indicating whether to search backward.</summary>
                /// <value>Always <see langword="true"/>.</value>
                public bool Backward => true;

                /// <summary>Finds the last element in the range that satisfies a predicate.</summary>
                /// <param name="leaf">The leaf to search.</param>
                /// <param name="range">The range to search, relative to the start of <paramref name="leaf"/>.</param>
                /// <param name="match">The predicate to apply to each element until it returns <see langword="true"/>.</param>
                /// <returns>The zero-based index of the last match in <paramref name="leaf"/>, or -1 if no match is found.</returns>
                public int Find(LeafNode leaf, TreeSpan range, in Predicate<T> match) => leaf.FindLastIndex(range, match);
            }

            /// <summary>Searches leaves in forward order for an element equal to the specified value.</summary>
            private readonly struct ForwardValueSearch : ILeafSearch<T>
            {
                /// <summary>The comparer used to test each element for equality with the search value.</summary>
                private readonly IEqualityComparer<T> _comparer;

                /// <summary>Initializes a new instance of the <see cref="ForwardValueSearch"/> struct.</summary>
                /// <param name="comparer">The equality comparer to use for each leaf.</param>
                internal ForwardValueSearch(IEqualityComparer<T> comparer) => _comparer = comparer;

                /// <summary>Gets a value indicating whether to search backward.</summary>
                /// <value>Always <see langword="false"/>.</value>
                public bool Backward => false;

                /// <summary>Finds the first element in the range equal to the specified value.</summary>
                /// <param name="leaf">The leaf to search.</param>
                /// <param name="range">The range to search, relative to the start of <paramref name="leaf"/>.</param>
                /// <param name="item">The value to compare with each element using the supplied comparer.</param>
                /// <returns>The zero-based index of the first match in <paramref name="leaf"/>, or -1 if no match is found.</returns>
                public int Find(LeafNode leaf, TreeSpan range, in T item) => leaf.IndexOf(item, range, _comparer);
            }

            /// <summary>Searches leaves in reverse order for an element equal to the specified value.</summary>
            private readonly struct ReverseValueSearch : ILeafSearch<T>
            {
                /// <summary>The comparer used to test each element for equality with the search value.</summary>
                private readonly IEqualityComparer<T> _comparer;

                /// <summary>Initializes a new instance of the <see cref="ReverseValueSearch"/> struct.</summary>
                /// <param name="comparer">The equality comparer to use for each leaf.</param>
                internal ReverseValueSearch(IEqualityComparer<T> comparer) => _comparer = comparer;

                /// <summary>Gets a value indicating whether to search backward.</summary>
                /// <value>Always <see langword="true"/>.</value>
                public bool Backward => true;

                /// <summary>Finds the last element in the range equal to the specified value.</summary>
                /// <param name="leaf">The leaf to search.</param>
                /// <param name="range">The range to search, relative to the start of <paramref name="leaf"/>.</param>
                /// <param name="item">The value to compare with each element using the supplied comparer.</param>
                /// <returns>The zero-based index of the last match in <paramref name="leaf"/>, or -1 if no match is found.</returns>
                public int Find(LeafNode leaf, TreeSpan range, in T item) => leaf.LastIndexOf(item, range, _comparer);
            }

            private struct NodeState
            {
                private int _nodeCount;

                internal int NodeCount
                {
                    get => _nodeCount;
                    set
                    {
                        _nodeCount = value;
                        InvalidateRegularChildShift();
                    }
                }

                internal int Count { get; set; }

                internal bool Frozen { get; set; }

                internal byte RegularChildShift { get; set; }

                internal bool RegularChildShiftIsValid { get; set; }

                internal void InvalidateRegularChildShift()
                {
                    RegularChildShift = 0;
                    RegularChildShiftIsValid = false;
                }
            }
        }
    }
}
