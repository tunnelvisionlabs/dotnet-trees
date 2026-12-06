// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>Provides stable, writable item storage for one splice boundary.</summary>
        /// <typeparam name="TBuffer">The slot passed by reference to the splice.</typeparam>
        private interface IRangeBuffer<TBuffer>
        {
            // Passing the slot by reference lets a value-type implementation return its inline field.
            ref FixedArray8<T> GetItems(ref TBuffer slot);
        }

        // Allow up to 16 KiB for the two source buffers and three boundary snapshots together.
        // Measure managed storage, including references and padding, on every library target.
        private static bool UseStackRangeBuffers => Unsafe.SizeOf<T>() <= (16 * 1024) / (5 * 8);

        // The typed enumerator caches a T. Scan wide elements directly in their source leaves.
        private static bool UseWideFilter => Unsafe.SizeOf<T>() > 256;

        private static ref FixedArray8<T> GetItems<TBuffer>(ref TBuffer slot)
            where TBuffer : struct, IRangeBuffer<TBuffer>
            => ref slot.GetItems(ref slot);

        private static ImmutableTreeList<T> Filter(Enumerator enumerator, Predicate<T> match)
        {
            LeafNode.PackedLeaves leaves = default;
            using (enumerator)
            {
                while (enumerator.MoveNext())
                {
                    T value = enumerator.Current;
                    if (match(value))
                        leaves.Add(value);
                }
            }

            return leaves.ToImmutable();
        }

        private ImmutableTreeList<T> FilterWide(Predicate<T> match, Builder? builder)
        {
            if (IsEmpty)
                return Empty;

            LeafNode.PackedLeaves leaves = default;
            leaves.AppendWideMatches(_root, match, builder, builder?.Version ?? 0);
            return leaves.ToImmutable();
        }

        private struct InlineRangeBuffer : IRangeBuffer<InlineRangeBuffer>
        {
            private FixedArray8<T> _items;

            public ref FixedArray8<T> GetItems(ref InlineRangeBuffer slot) => ref slot._items;
        }

        private struct HeapRangeBuffer : IRangeBuffer<HeapRangeBuffer>
        {
            private Storage? _storage;

            public ref FixedArray8<T> GetItems(ref HeapRangeBuffer slot) => ref (slot._storage ??= new Storage()).Items;

            // A leaf-sized value can exceed the CLR limit on array element size. An object field can hold it.
            private sealed class Storage
            {
                private FixedArray8<T> _items;

                internal ref FixedArray8<T> Items => ref _items;
            }
        }

        /// <summary>Represents a materialized source range with separately buffered splice boundaries.</summary>
        /// <typeparam name="TBuffer">Stores each boundary inline or in a lazily allocated object, according to the managed size of <typeparamref name="T"/>.</typeparam>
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
        /// The range owns its nodes until insertion. Each completed leaf becomes a leaf of the result. Index pages
        /// are built once the destination path and final leaf boundaries are known.
        /// </para>
        /// </remarks>
        private struct PreparedRange<TBuffer>
        {
            /// <summary>The first source items reserved for the expected insertion leaf.</summary>
            internal TBuffer Prefix;

            /// <summary>The number of valid items in <see cref="Prefix"/>, from zero through eight.</summary>
            internal int PrefixCount;

            /// <summary>
            /// The ordered middle leaves.
            /// Every leaf is full. A nonempty middle is followed by <see cref="BeforeTail"/> and at least one tail item.
            /// </summary>
            internal NodeRun Leaves;

            /// <summary>
            /// The full leaf immediately before the tail buffer, or <see langword="null"/> if all items after
            /// the prefix fit in the tail buffer.
            /// </summary>
            internal LeafNode? BeforeTail;

            /// <summary>The final source items held for assembly with the destination leaf's suffix.</summary>
            internal TBuffer Tail;

            /// <summary>
            /// The number of valid items in <see cref="Tail"/>, from zero through eight. It is positive when
            /// <see cref="BeforeTail"/> is present.
            /// </summary>
            internal int TailCount;

            /// <summary>The total number of source items across all four segments.</summary>
            internal int Count;
        }

        /// <summary>Holds ordered replacement nodes of one height until their final parents are known.</summary>
        private struct NodeRun
        {
            private FixedArray8<Node> _first;
            private List<Node>? _rest;
            private int _start;

            /// <summary>Initializes a new instance of the <see cref="NodeRun"/> struct.</summary>
            /// <param name="prefixSlots">Inline slots reserved for leaves preceding the packed middle.</param>
            internal NodeRun(int prefixSlots)
            {
                _start = prefixSlots;
            }

            /// <summary>Gets the number of nodes across inline and overflow storage.</summary>
            internal int Count { get; private set; }

            /// <summary>Gets the node at a zero-based position.</summary>
            internal Node this[int index]
            {
                get
                {
                    int slot = _start + index;
                    return slot < _first.Length ? _first[slot] : _rest![slot - _first.Length];
                }
            }

            /// <summary>Chooses the next page size, reserving four slots for a short interior final page.</summary>
            /// <param name="remaining">The number of items or children left to place.</param>
            /// <param name="hasSuccessor">Whether another page follows the run at the same height.</param>
            /// <returns>The number of slots in the next page.</returns>
            internal static int NextSize(int remaining, bool hasSuccessor)
            {
                int capacity = LeafNode.Capacity;
                return remaining > capacity && hasSuccessor
                    ? Math.Min(capacity, remaining - (capacity / 2))
                    : Math.Min(capacity, remaining);
            }

            /// <summary>Reserves overflow storage before adding nodes when their count is known.</summary>
            /// <param name="count">The expected total node count.</param>
            internal void Reserve(int count)
            {
                int overflow = _start + count - _first.Length;
                if (overflow > 0)
                    _rest = new List<Node>(overflow);
            }

            /// <summary>Replaces a completed group of children with its parent at an already-read position.</summary>
            /// <param name="index">The parent's position in the compacted run.</param>
            /// <param name="node">The completed parent.</param>
            internal void Set(int index, Node node)
            {
                int slot = _start + index;
                if (slot < _first.Length)
                    _first[slot] = node;
                else
                    _rest![slot - _first.Length] = node;
            }

            /// <summary>Sets the length after packing parents over their children in this private run.</summary>
            /// <param name="count">The number of completed parents.</param>
            internal void Truncate(int count) => Count = count;

            /// <summary>Splices the assembled leading leaves into the reserved inline slots.</summary>
            /// <param name="head">The completed leading leaves, including any borrowed leaf.</param>
            /// <param name="borrowed">Whether its items include the first middle leaf.</param>
            internal void ReplacePrefix(ref NodeRun head, bool borrowed)
            {
                if (borrowed)
                {
                    _start++;
                    Count--;
                }

                for (int i = head.Count - 1; i >= 0; i--)
                {
                    _first[--_start] = head[i];
                    Count++;
                }
            }

            /// <summary>Appends a completed node at the current height.</summary>
            /// <param name="node">The next node in sequence order.</param>
            internal void Add(Node node)
            {
                int slot = _start + Count;
                if (slot < _first.Length)
                    _first[slot] = node;
                else
                    (_rest ??= new List<Node>()).Add(node);

                Count++;
            }
        }

        private sealed partial class LeafNode
        {
            internal static int Capacity => default(FixedArray8<int>).Length;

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
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void ReadRange<TBuffer>(IEnumerable<T> source, int limit, int prefixLength, out PreparedRange<TBuffer> range, bool deferLimitForCallbacks = false)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                range = default;

                // Even after a callback, the destination prefix and reserved source prefix span at most two leaves.
                range.Leaves = new NodeRun(prefixSlots: 2);
                if (source is T[] array)
                {
                    ReadArray(array, limit, prefixLength, ref range);
                    return;
                }

                ReadEnumerable(source, limit, prefixLength, ref range, deferLimitForCallbacks);
            }

            // Keep the by-value IEnumerator<T>.Current return slot out of array operations.
            private static void ReadEnumerable<TBuffer>(IEnumerable<T> source, int limit, int prefixLength, ref PreparedRange<TBuffer> range, bool deferLimitForCallbacks)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                if (source is List<T> list && list.GetType() == typeof(List<T>))
                {
                    if (list.Count > limit)
                        throw new OverflowException();
                }
                else if (deferLimitForCallbacks)
                {
                    limit = int.MaxValue;
                }

                using IEnumerator<T> enumerator = source.GetEnumerator();
                while (enumerator.MoveNext())
                {
                    if (range.Count == limit)
                        throw new OverflowException();

                    T item = enumerator.Current;
                    if (range.PrefixCount < prefixLength)
                    {
                        GetItems(ref range.Prefix)[range.PrefixCount++] = item;
                    }
                    else
                    {
                        if (range.TailCount == Capacity)
                        {
                            if (range.BeforeTail is LeafNode complete)
                                range.Leaves.Add(complete);

                            range.BeforeTail = new LeafNode { _count = Capacity };
                            range.BeforeTail._data = GetItems(ref range.Tail);
                            range.TailCount = 0;
                        }

                        GetItems(ref range.Tail)[range.TailCount++] = item;
                    }

                    range.Count++;
                }
            }

            /// <summary>Copies an array into the same reserved blocks used by <see cref="ReadRange{TBuffer}"/>.</summary>
            /// <param name="array">The source storage, read in index order.</param>
            /// <param name="limit">The maximum accepted array length.</param>
            /// <param name="prefixLength">The number of items to reserve for the expected insertion leaf.</param>
            /// <param name="range">The initially empty range to fill.</param>
            /// <exception cref="OverflowException">The array exceeds <paramref name="limit"/>.</exception>
            private static void ReadArray<TBuffer>(T[] array, int limit, int prefixLength, ref PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                if (array.Length > limit)
                    throw new OverflowException();

                range.Count = array.Length;
                range.PrefixCount = Math.Min(prefixLength, array.Length);
                if (range.PrefixCount != 0)
                    CopyArray(array, 0, range.PrefixCount, ref GetItems(ref range.Prefix));

                int index = range.PrefixCount;
                int remaining = array.Length - index;
                if (remaining > Capacity)
                {
                    int middleCount = ((remaining - 1) / Capacity) - 1;
                    if (middleCount != 0)
                        range.Leaves.Reserve(middleCount + 3);
                    for (int i = 0; i < middleCount; i++)
                    {
                        range.Leaves.Add(ReadArrayLeaf(array, index, Capacity));
                        index += Capacity;
                    }

                    range.BeforeTail = ReadArrayLeaf(array, index, Capacity);
                    index += Capacity;
                }

                range.TailCount = array.Length - index;
                if (range.TailCount != 0)
                    CopyArray(array, index, range.TailCount, ref GetItems(ref range.Tail));
            }

            /// <summary>Copies an array segment directly into its writable result leaf.</summary>
            /// <param name="array">The source array.</param>
            /// <param name="start">The zero-based start of the segment.</param>
            /// <param name="count">The number of items in the segment, from one through the leaf capacity.</param>
            /// <returns>A leaf containing exactly the specified items.</returns>
            internal static LeafNode ReadArrayLeaf(T[] array, int start, int count)
            {
                var leaf = new LeafNode { _count = count };
                CopyArray(array, start, count, ref leaf._data);
                return leaf;
            }

            /// <summary>Copies an array segment into a fixed buffer.</summary>
            /// <param name="array">The source array.</param>
            /// <param name="start">The zero-based offset in the array.</param>
            /// <param name="count">The number of items to copy within the source and destination bounds.</param>
            /// <param name="destination">The buffer receiving the items.</param>
            /// <param name="destinationIndex">The zero-based offset in the buffer.</param>
            private static void CopyArray(T[] array, int start, int count, ref FixedArray8<T> destination, int destinationIndex = 0)
            {
#if NET8_0_OR_GREATER
                ReadOnlySpan<T> source = new ReadOnlySpan<T>(array, start, count);
                Span<T> items = destination;
                source.CopyTo(items.Slice(destinationIndex, count));
#else
                for (int i = 0; i < count; i++)
                    destination[destinationIndex + i] = array[start + i];
#endif
            }

            /// <summary>Inserts a buffered source that fits in this leaf's spare slots.</summary>
            /// <param name="offset">The insertion position from zero through the leaf's count.</param>
            /// <param name="range">The source, contained entirely in the prefix and tail buffers.</param>
            /// <returns>The writable replacement, which is this leaf when it was already writable.</returns>
            /// <remarks>The caller checks growth first and then updates the ancestor counts and offsets.</remarks>
            internal LeafNode InsertIntoLeaf<TBuffer>(int offset, ref PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                LeafNode result = AsMutable();
                if (offset < _count)
                    result._data.CopyTo(offset, ref result._data, offset + range.Count, _count - offset);
                if (range.PrefixCount != 0)
                    GetItems(ref range.Prefix).CopyTo(0, ref result._data, offset, range.PrefixCount);
                if (range.TailCount != 0)
                    GetItems(ref range.Tail).CopyTo(0, ref result._data, offset + range.PrefixCount, range.TailCount);

                result._count += range.Count;
                return result;
            }

            /// <summary>Completes an aligned source when there is no destination boundary to rebalance.</summary>
            /// <param name="range">The nonempty range prepared with a zero-length prefix.</param>
            /// <returns>The packed root, retaining each leaf built while reading the source.</returns>
            internal static Node FinishPacked<TBuffer>(ref PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                var last = new LeafNode { _count = range.TailCount };
                GetItems(ref range.Tail).CopyTo(0, ref last._data, 0, range.TailCount);
                if (range.BeforeTail == null)
                    return last;
                if (range.Leaves.Count == 0)
                    return new IndexNode(range.BeforeTail, last);

                range.Leaves.Add(range.BeforeTail);
                range.Leaves.Add(last);
                return IndexNode.BuildRoot(ref range.Leaves);
            }

            /// <summary>Writes the final leaves replacing the insertion leaf, in destination order.</summary>
            /// <param name="destination">The current insertion leaf, or <see langword="null"/> for an empty list.</param>
            /// <param name="offset">The insertion point in that leaf.</param>
            /// <param name="range">The fully enumerated, privately owned source.</param>
            /// <param name="hasSuccessor">Whether another destination leaf follows the replacement.</param>
            /// <param name="leaves">Receives the replacement leaves with their final counts.</param>
            internal static void PrepareSplice<TBuffer>(LeafNode? destination, int offset, ref PreparedRange<TBuffer> range, bool hasSuccessor, out NodeRun leaves)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                leaves = default;
                if (offset == Capacity)
                {
                    // A full last leaf can retain its identity along with its frozen ancestors.
                    leaves.Add(destination!);
                    destination = null;
                    offset = 0;
                }

                if (destination == null && range.PrefixCount == 0)
                {
                    // Empty construction and a full append edge already have aligned source leaves.
                    range.Leaves.ReplacePrefix(ref leaves, borrowed: false);
                    leaves = range.Leaves;
                    if (range.BeforeTail != null)
                        leaves.Add(range.BeforeTail);

                    var last = new LeafNode { _count = range.TailCount };
                    GetItems(ref range.Tail).CopyTo(0, ref last._data, 0, range.TailCount);
                    leaves.Add(last);
                    return;
                }

                int suffixCount = (destination?.Count ?? 0) - offset;
                int headCount = offset + range.PrefixCount;

                // With no destination the prefix is nonempty and both destination slices have length zero.
                scoped ref FixedArray8<T> original = ref (destination == null ? ref GetItems(ref range.Prefix) : ref destination._data);
                TBuffer savedDestination = default;
                LeafNode? writable = destination?.IsFrozen == false ? destination : null;
                if (writable != null)
                {
                    // A frozen leaf remains readable. Save a writable leaf before overwriting its items.
                    ref FixedArray8<T> snapshot = ref GetItems(ref savedDestination);
                    snapshot = original;
                    original = ref snapshot;
                }

                LeafNode? full = range.BeforeTail;
                TBuffer fullData = default;
                if (full != null)
                    GetItems(ref fullData) = full._data;

                if (range.Leaves.Count == 0)
                {
                    var local = new BoundaryLeaves(offset + range.Count + suffixCount, hasSuccessor, full, writable);
                    local.Append(ref original, 0, offset, ref leaves);
                    if (range.PrefixCount != 0)
                        local.Append(ref GetItems(ref range.Prefix), 0, range.PrefixCount, ref leaves);
                    if (full != null)
                        local.Append(ref GetItems(ref fullData), 0, Capacity, ref leaves);

                    if (range.TailCount != 0)
                        local.Append(ref GetItems(ref range.Tail), 0, range.TailCount, ref leaves);
                    local.Append(ref original, offset, suffixCount, ref leaves);
                    return;
                }

                // A callback can move the insertion point. Only a short leading run needs a middle leaf.
                bool borrow = headCount > 0 && headCount < Capacity / 2;
                LeafNode? borrowed = borrow ? (LeafNode)range.Leaves[0] : null;
                TBuffer borrowedData = default;
                if (borrowed != null)
                    GetItems(ref borrowedData) = borrowed._data;

                var head = new BoundaryLeaves(headCount + (borrowed?.Count ?? 0), true, borrowed, writable);
                head.Append(ref original, 0, offset, ref leaves);
                if (range.PrefixCount != 0)
                    head.Append(ref GetItems(ref range.Prefix), 0, range.PrefixCount, ref leaves);
                if (borrowed != null)
                    head.Append(ref GetItems(ref borrowedData), 0, Capacity, ref leaves);

                range.Leaves.ReplacePrefix(ref leaves, borrow);
                leaves = range.Leaves;

                var tail = new BoundaryLeaves(Capacity + range.TailCount + suffixCount, hasSuccessor, full, head.UnusedLeaf);
                tail.Append(ref GetItems(ref fullData), 0, Capacity, ref leaves);
                tail.Append(ref GetItems(ref range.Tail), 0, range.TailCount, ref leaves);
                tail.Append(ref original, offset, suffixCount, ref leaves);
            }

            /// <summary>Packs a boundary run whose length and final occupancy are already known.</summary>
            private struct BoundaryLeaves
            {
                private readonly bool _hasSuccessor;
                private int _remaining;
                private int _leafSize;
                private LeafNode? _current;
                private LeafNode? _reuse;
                private LeafNode? _next;

                /// <summary>Initializes a new instance of the <see cref="BoundaryLeaves"/> struct.</summary>
                /// <param name="count">The number of items to distribute.</param>
                /// <param name="hasSuccessor">Whether the final leaf must also be at least half full.</param>
                /// <param name="owned">A prepared leaf whose data the caller saved before writing.</param>
                /// <param name="destination">A writable destination leaf available after the owned leaf is used.</param>
                internal BoundaryLeaves(int count, bool hasSuccessor, LeafNode? owned, LeafNode? destination)
                {
                    _remaining = count;
                    _hasSuccessor = hasSuccessor;
                    _reuse = owned ?? destination;
                    _next = owned == null ? null : destination;
                }

                /// <summary>Gets the destination leaf if the leading boundary did not consume it.</summary>
                internal LeafNode? UnusedLeaf => _reuse;

                /// <summary>Copies a saved segment, attaching each completed leaf exactly once.</summary>
                /// <param name="source">The stable item buffer.</param>
                /// <param name="offset">The first item to copy.</param>
                /// <param name="count">The number of items to copy.</param>
                /// <param name="leaves">The final leaves produced so far.</param>
                internal void Append(ref FixedArray8<T> source, int offset, int count, ref NodeRun leaves)
                {
                    while (count > 0)
                    {
                        if (_current == null)
                        {
                            _leafSize = NodeRun.NextSize(_remaining, _hasSuccessor);
                            _current = _reuse ?? new LeafNode();
                            _reuse = _next;
                            _next = null;
                            _current._data = default;
                            _current._count = 0;
                        }

                        int take = Math.Min(count, _leafSize - _current._count);
                        source.CopyTo(offset, ref _current._data, _current._count, take);
                        _current._count += take;
                        _remaining -= take;
                        offset += take;
                        count -= take;
                        if (_current._count == _leafSize)
                        {
                            leaves.Add(_current);
                            _current = null;
                        }
                    }
                }
            }

            internal struct PackedLeaves
            {
                private LeafNode? _tail;
                private NodeRun _complete;

                /// <summary>Appends wide matching values from a nonempty, frozen subtree in list order.</summary>
                /// <param name="node">The source subtree.</param>
                /// <param name="match">The predicate to apply to each value.</param>
                /// <param name="builder">The builder to check for edits, if any.</param>
                /// <param name="version">The builder version when filtering started.</param>
                internal void AppendWideMatches(Node node, Predicate<T> match, Builder? builder, int version)
                {
                    if (node is LeafNode leaf)
                    {
                        AppendLeafMatches(leaf, match, builder, version);
                        return;
                    }

                    var page = (IndexNode)node;
                    for (int i = 0; i < page.NodeCount; i++)
                        AppendWideMatches(page.ChildAt(i), match, builder, version);
                }

                // Keep the predicate's by-value argument out of recursive index frames for wide element types.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private void AppendLeafMatches(LeafNode leaf, Predicate<T> match, Builder? builder, int version)
                {
                    for (int i = 0; i < leaf._count; i++)
                    {
                        ref readonly T value = ref leaf.GetItemReference(i);
                        bool keep = match(value);
                        if (builder != null && builder.Version != version)
                            throw new InvalidOperationException();
                        if (keep)
                            AddWide(in value);
                    }
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                internal void Add(in T value)
                {
                    LeafNode leaf = _tail ??= new LeafNode();
                    if (leaf._count == leaf._data.Length)
                    {
                        _complete.Add(leaf);
                        _tail = leaf = new LeafNode();
                    }

                    leaf._data[leaf._count++] = value;
                }

                // Older targets set a slot by value. Keep that copy out of the predicate's frame.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private void AddWide(in T value) => Add(in value);

                internal Node Build()
                {
                    if (_tail == null)
                        return Node.Empty;
                    if (_complete.Count == 0)
                        return _tail;

                    _complete.Add(_tail);
                    return IndexNode.BuildRoot(ref _complete);
                }

                internal ImmutableTreeList<T> ToImmutable()
                {
                    Node root = Build();
                    if (root == Node.Empty)
                        return ImmutableTreeList<T>.Empty;

                    root.Freeze();
                    return new ImmutableTreeList<T>(root);
                }
            }
        }
    }
}
