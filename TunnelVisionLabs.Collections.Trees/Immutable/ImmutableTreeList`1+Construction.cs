// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>Represents a materialized source range with separately buffered splice boundaries.</summary>
        /// <remarks>
        /// <para>
        /// In source order, the range consists of <see cref="Prefix"/>, <see cref="Leaves"/>,
        /// <see cref="BeforeTail"/>, and <see cref="Tail"/>. The default value represents an empty source.
        /// </para>
        /// <para>
        /// The prefix is sized for the expected insertion offset. A range that fits in a writable leaf can be
        /// copied directly from the buffers. If a callback leaves a nonempty leading boundary below half
        /// capacity, the splice can borrow the first middle leaf to rebuild that boundary. The reserved full
        /// leaf and tail buffer absorb the destination leaf's suffix and preserve the middle's right edge.
        /// </para>
        /// <para>
        /// The range owns its nodes until insertion. The splice may attach them to the result or extend the
        /// packed subtree in place.
        /// </para>
        /// </remarks>
        private struct PreparedRange
        {
            /// <summary>The first source items reserved for the expected insertion leaf.</summary>
            internal FixedArray8<T> Prefix;

            /// <summary>The number of valid items in <see cref="Prefix"/>, from zero through eight.</summary>
            internal int PrefixCount;

            /// <summary>
            /// The root of the packed middle, or <see langword="null"/> if there are no middle leaves.
            /// Every leaf is full. A nonempty middle is followed by <see cref="BeforeTail"/> and at least one tail item.
            /// </summary>
            internal Node? Leaves;

            /// <summary>
            /// The full leaf immediately before the tail buffer, or <see langword="null"/> if all items after
            /// the prefix fit in the tail buffer.
            /// </summary>
            internal LeafNode? BeforeTail;

            /// <summary>The final source items held for assembly with the destination leaf's suffix.</summary>
            internal FixedArray8<T> Tail;

            /// <summary>
            /// The number of valid items in <see cref="Tail"/>, from zero through eight. It is positive when
            /// <see cref="BeforeTail"/> is present.
            /// </summary>
            internal int TailCount;

            /// <summary>The total number of source items across all four segments.</summary>
            internal int Count;
        }

        private sealed partial class LeafNode
        {
            internal static int Capacity => default(FixedArray8<T>).Length;

            /// <summary>Reads the source once, reserving its boundary items separately from the packed middle.</summary>
            /// <param name="source">The sequence to read. Any enumerator is disposed before returning.</param>
            /// <param name="limit">The destination's available item capacity before reading.</param>
            /// <param name="prefixLength">The number of items to reserve for the expected insertion leaf.</param>
            /// <param name="range">
            /// The items in source order. The prefix, packed middle, held full leaf, and tail occur in that order.
            /// A range that fits in the fixed buffers requires no leaf allocations.
            /// </param>
            /// <param name="deferLimitForCallbacks">
            /// <see langword="true"/> to limit only the source count for inputs that can invoke callbacks;
            /// otherwise, <see langword="false"/> to enforce <paramref name="limit"/> while reading.
            /// </param>
            /// <exception cref="OverflowException">The source exceeds the applicable count limit.</exception>
            /// <remarks>
            /// The packed middle contains only full leaves. If it is present, a full leaf and a nonempty tail
            /// remain reserved so any destination suffix can be added without reopening the middle's last leaf.
            /// Builders validate the current destination again after the source has been disposed.
            /// </remarks>
            internal static void ReadRange(IEnumerable<T> source, int limit, int prefixLength, out PreparedRange range, bool deferLimitForCallbacks = false)
            {
                range = default;
                if (source is T[] array)
                {
                    ReadArray(array, limit, prefixLength, ref range);
                    return;
                }

                if (source is List<T> list && list.GetType() == typeof(List<T>))
                {
                    if (list.Count > limit)
                        throw new OverflowException();
                }
                else if (deferLimitForCallbacks)
                {
                    limit = int.MaxValue;
                }

                LeafNode? first = null;
                List<Node>? middle = null;
                using IEnumerator<T> enumerator = source.GetEnumerator();
                while (enumerator.MoveNext())
                {
                    if (range.Count == limit)
                        throw new OverflowException();

                    if (range.PrefixCount < prefixLength)
                    {
                        range.Prefix[range.PrefixCount++] = enumerator.Current;
                    }
                    else
                    {
                        if (range.TailCount == Capacity)
                        {
                            if (range.BeforeTail is LeafNode complete)
                            {
                                if (first == null)
                                    first = complete;
                                else
                                    (middle ??= new List<Node> { first }).Add(complete);
                            }

                            range.BeforeTail = new LeafNode { _data = range.Tail, _count = Capacity };
                            range.TailCount = 0;
                        }

                        range.Tail[range.TailCount++] = enumerator.Current;
                    }

                    range.Count++;
                }

                range.Leaves = middle == null ? first : IndexNode.Pack(middle);
            }

            /// <summary>Copies an array into the same reserved blocks used by <see cref="ReadRange"/>.</summary>
            /// <param name="array">The source storage, read in index order.</param>
            /// <param name="limit">The maximum accepted array length.</param>
            /// <param name="prefixLength">The number of items to reserve for the expected insertion leaf.</param>
            /// <param name="range">The initially empty range to fill.</param>
            /// <exception cref="OverflowException">The array exceeds <paramref name="limit"/>.</exception>
            private static void ReadArray(T[] array, int limit, int prefixLength, ref PreparedRange range)
            {
                if (array.Length > limit)
                    throw new OverflowException();

                range.Count = array.Length;
                range.PrefixCount = Math.Min(prefixLength, array.Length);
                if (range.PrefixCount != 0)
                    CopyArray(array, 0, range.PrefixCount, ref range.Prefix);

                int index = range.PrefixCount;
                int remaining = array.Length - index;
                if (remaining > Capacity)
                {
                    int middleCount = ((remaining - 1) / Capacity) - 1;
                    if (middleCount != 0)
                    {
                        var first = ReadFullArrayLeaf(array, index);
                        index += Capacity;
                        if (middleCount == 1)
                        {
                            range.Leaves = first;
                        }
                        else
                        {
                            var middle = new List<Node>(middleCount) { first };
                            for (int i = 1; i < middleCount; i++)
                            {
                                middle.Add(ReadFullArrayLeaf(array, index));
                                index += Capacity;
                            }

                            range.Leaves = IndexNode.Pack(middle);
                        }
                    }

                    range.BeforeTail = ReadFullArrayLeaf(array, index);
                    index += Capacity;
                }

                range.TailCount = array.Length - index;
                if (range.TailCount != 0)
                    CopyArray(array, index, range.TailCount, ref range.Tail);
            }

            /// <summary>Copies a full leaf from a contiguous array segment into private storage.</summary>
            /// <param name="array">The source array.</param>
            /// <param name="start">The zero-based start of a segment of at least one leaf's capacity.</param>
            /// <returns>A writable leaf filled with the next items from the array.</returns>
            private static LeafNode ReadFullArrayLeaf(T[] array, int start)
            {
                var leaf = new LeafNode { _count = Capacity };
                CopyArray(array, start, Capacity, ref leaf._data);
                return leaf;
            }

            /// <summary>Copies an array segment into slots starting at zero in a fixed buffer.</summary>
            /// <param name="array">The source array.</param>
            /// <param name="start">The zero-based offset in the array.</param>
            /// <param name="count">The number of items to copy within the source and destination bounds.</param>
            /// <param name="destination">The buffer receiving the items.</param>
            private static void CopyArray(T[] array, int start, int count, ref FixedArray8<T> destination)
            {
#if NET8_0_OR_GREATER
                ReadOnlySpan<T> source = new ReadOnlySpan<T>(array, start, count);
                source.CopyTo(destination);
#else
                for (int i = 0; i < count; i++)
                    destination[i] = array[start + i];
#endif
            }

            /// <summary>Inserts a buffered source that fits in this leaf's spare slots.</summary>
            /// <param name="offset">The insertion position from zero through the leaf's count.</param>
            /// <param name="range">The source, contained entirely in the prefix and tail buffers.</param>
            /// <returns>The writable replacement, which is this leaf when it was already writable.</returns>
            /// <remarks>The caller checks growth first and then updates the ancestor counts and offsets.</remarks>
            internal LeafNode InsertIntoLeaf(int offset, ref PreparedRange range)
            {
                LeafNode result = AsMutable();
                result._data.CopyTo(offset, ref result._data, offset + range.Count, _count - offset);
                range.Prefix.CopyTo(0, ref result._data, offset, range.PrefixCount);
                range.Tail.CopyTo(0, ref result._data, offset + range.PrefixCount, range.TailCount);
                result._count += range.Count;
                return result;
            }

            /// <summary>Prepares a leaf-aligned replacement using the destination's current boundaries.</summary>
            /// <param name="destination">The leaf to replace, or <see langword="null"/> for an empty tree.</param>
            /// <param name="offset">The offset in the destination leaf, or zero for an empty tree.</param>
            /// <param name="range">The nonempty prepared source. Its packed middle can be reused by the result.</param>
            /// <param name="hasSuccessor">
            /// <see langword="true"/> if an untouched leaf follows the replacement; otherwise, <see langword="false"/>.
            /// </param>
            /// <returns>A subtree containing the original prefix, the inserted items, and the original suffix.</returns>
            /// <remarks>
            /// If the insertion offset still matches the preparation, the reserved prefix fills the first leaf
            /// whenever there is a packed middle. If the new prefix is underfilled, at most the first middle leaf
            /// is borrowed. The reserved tail supplies the right edge without reopening the rest of the middle.
            /// </remarks>
            internal static Node PrepareSplice(LeafNode? destination, int offset, ref PreparedRange range, bool hasSuccessor)
            {
                if (destination == null && range.PrefixCount == 0)
                {
                    // With no destination boundary or reserved prefix, finish the packed tree in place.
                    var last = new LeafNode { _count = range.TailCount };
                    range.Tail.CopyTo(0, ref last._data, 0, range.TailCount);
                    if (range.BeforeTail == null)
                        return last;

                    Node packed = range.Leaves == null ? range.BeforeTail : IndexNode.AppendPackedLeaf(range.Leaves, range.BeforeTail);
                    return IndexNode.AppendPackedLeaf(packed, last);
                }

                int suffixCount = destination == null ? 0 : destination._count - offset;
                Node? middle = range.Leaves;
                if (middle == null)
                {
                    var local = new BoundaryLeaves(offset + range.Count + suffixCount, hasSuccessor);
                    if (destination != null)
                        local.Append(ref destination._data, 0, offset);

                    local.Append(ref range.Prefix, 0, range.PrefixCount);
                    AppendTail(ref local, destination, offset, suffixCount, ref range);
                    return local.Root!;
                }

                int headCount = offset + range.PrefixCount;
                LeafNode? borrowed = null;
                if (headCount > 0 && headCount < Capacity / 2)
                {
                    middle = Node.TakeFirstPreparedLeaf(middle, out borrowed);
                    headCount += borrowed._count;
                }

                var head = new BoundaryLeaves(headCount, hasSuccessor: true);
                if (destination != null)
                    head.Append(ref destination._data, 0, offset);

                head.Append(ref range.Prefix, 0, range.PrefixCount);
                if (borrowed != null)
                    head.Append(ref borrowed._data, 0, borrowed._count);

                var tail = new BoundaryLeaves(range.BeforeTail!.Count + range.TailCount + suffixCount, hasSuccessor);
                AppendTail(ref tail, destination, offset, suffixCount, ref range);
                return Node.JoinPrepared(Node.JoinPrepared(head.Root, middle), tail.Root)!;
            }

            /// <summary>Writes the reserved source tail and current destination suffix in order.</summary>
            /// <param name="output">The boundary writer with room for all remaining items.</param>
            /// <param name="destination">The leaf supplying the suffix, or <see langword="null"/> for an empty tree.</param>
            /// <param name="offset">The start of the suffix in the destination leaf.</param>
            /// <param name="suffixCount">The number of destination items to append.</param>
            /// <param name="range">The range holding the trailing source items.</param>
            private static void AppendTail(ref BoundaryLeaves output, LeafNode? destination, int offset, int suffixCount, ref PreparedRange range)
            {
                if (range.BeforeTail is LeafNode full)
                    output.AppendFullLeaf(full);

                output.Append(ref range.Tail, 0, range.TailCount);
                if (destination != null)
                    output.Append(ref destination._data, offset, suffixCount);
            }

            /// <summary>Assembles up to four adjacent boundary leaves with the required final occupancy.</summary>
            private struct BoundaryLeaves
            {
                private readonly bool _hasSuccessor;
                private int _remaining;
                private int _leafSize;
                private LeafNode? _current;
                private LeafNode? _first;
                private IndexNode? _parent;

                /// <summary>Initializes a new instance of the <see cref="BoundaryLeaves"/> struct.</summary>
                /// <param name="count">The total number of items that will be written, at most four leaves' worth.</param>
                /// <param name="hasSuccessor">
                /// <see langword="true"/> if a leaf follows the run; otherwise, <see langword="false"/>.
                /// </param>
                internal BoundaryLeaves(int count, bool hasSuccessor)
                {
                    _remaining = count;
                    _hasSuccessor = hasSuccessor;
                }

                /// <summary>Gets the root of the completed run, or <see langword="null"/> for an empty run.</summary>
                internal Node? Root => (Node?)_parent ?? _first;

                /// <summary>Copies a segment into the run, completing leaves in order.</summary>
                /// <param name="source">The fixed buffer supplying the segment.</param>
                /// <param name="offset">The zero-based start of the segment.</param>
                /// <param name="count">The number of items to append from the segment.</param>
                internal void Append(ref FixedArray8<T> source, int offset, int count)
                {
                    while (count != 0)
                    {
                        if (_current == null)
                        {
                            _leafSize = NextLeafSize();
                            _current = new LeafNode();
                        }

                        int copyCount = Math.Min(count, _leafSize - _current._count);
                        source.CopyTo(offset, ref _current._data, _current._count, copyCount);
                        _current._count += copyCount;
                        _remaining -= copyCount;
                        offset += copyCount;
                        count -= copyCount;
                        if (_current._count == _leafSize)
                        {
                            CompleteLeaf(_current);
                            _current = null;
                        }
                    }
                }

                /// <summary>Appends an owned full leaf, reusing it when it matches the next prepared boundary.</summary>
                /// <param name="leaf">The full leaf supplying the next items.</param>
                internal void AppendFullLeaf(LeafNode leaf)
                {
                    if (_current == null && NextLeafSize() == Capacity)
                    {
                        CompleteLeaf(leaf);
                        _remaining -= Capacity;
                    }
                    else
                    {
                        Append(ref leaf._data, 0, Capacity);
                    }
                }

                /// <summary>Chooses the next leaf's occupancy while leaving room for a legal final leaf.</summary>
                /// <returns>The number of items to write to the next leaf.</returns>
                private int NextLeafSize()
                {
                    if (_remaining <= Capacity || !_hasSuccessor)
                        return Math.Min(_remaining, Capacity);

                    return Math.Min(Capacity, _remaining - (Capacity / 2));
                }

                /// <summary>Attaches a completed leaf so its count is already final when the parent records it.</summary>
                /// <param name="leaf">The next completed leaf in the boundary run.</param>
                private void CompleteLeaf(LeafNode leaf)
                {
                    if (_first == null)
                        _first = leaf;
                    else if (_parent == null)
                        _parent = new IndexNode(_first, leaf);
                    else
                        _parent.AppendChild(leaf);
                }
            }
        }

        private sealed partial class IndexNode
        {
            /// <summary>Appends a leaf to a private, fully packed tree, allocating only missing index pages.</summary>
            /// <param name="root">The private root. Every existing leaf is full.</param>
            /// <param name="leaf">The assembled leaf to attach. The final leaf may be partial.</param>
            /// <returns>The original root if it can accept the leaf, or a new root one level taller.</returns>
            internal static IndexNode AppendPackedLeaf(Node root, LeafNode leaf)
            {
                if (root is not IndexNode page)
                    return new IndexNode(root, leaf);

                Node? sibling = page.AppendPackedLeaf(leaf);
                return sibling == null ? page : new IndexNode(page, sibling);
            }

            /// <summary>Adds a leaf on the right edge of a private packed index.</summary>
            /// <param name="leaf">The assembled leaf to attach.</param>
            /// <returns>A new right sibling if this page is full and its right edge has no space.</returns>
            /// <remarks>When a sibling is returned, the existing page and its descendants keep their counts.</remarks>
            private Node? AppendPackedLeaf(LeafNode leaf)
            {
                Node? sibling = _nodes[_state.NodeCount - 1] is IndexNode child ? child.AppendPackedLeaf(leaf) : leaf;
                if (sibling == null)
                {
                    _state.Count += leaf.Count;
                }
                else if (_state.NodeCount == _nodes.Length)
                {
                    return CreateAppendSibling(sibling);
                }
                else
                {
                    AppendChild(sibling);
                }

                return null;
            }

            /// <summary>Builds index levels over an ordered run of nodes at a common height.</summary>
            /// <param name="level">
            /// A nonempty private list of nodes with a combined count that fits in an <see cref="int"/>. The nodes
            /// must already meet the occupancy rules for their position, including the last node if it will have a
            /// successor. Packing replaces the list contents with the resulting root.
            /// </param>
            /// <returns>The existing node for a one-node run, or the root of the new index levels.</returns>
            /// <remarks>
            /// Each pass attaches consecutive nodes by reference to parents, filling each parent except the last.
            /// The write position stays behind the unread nodes. The join handles any underfilled index nodes at
            /// the new boundary while preserving the prepared leaves.
            /// </remarks>
            internal static Node Pack(List<Node> level)
            {
                int capacity = default(FixedArray8<Node>).Length;
                while (level.Count > 1)
                {
                    int write = 0;
                    int read = 0;
                    while (read < level.Count)
                    {
                        var parent = new IndexNode();
                        int count = Math.Min(capacity, level.Count - read);
                        for (int i = 0; i < count; i++)
                            parent.AppendChild(level[read++]);

                        level[write++] = parent;
                    }

                    level.RemoveRange(write, level.Count - write);
                }

                return level[0];
            }
        }
    }
}
