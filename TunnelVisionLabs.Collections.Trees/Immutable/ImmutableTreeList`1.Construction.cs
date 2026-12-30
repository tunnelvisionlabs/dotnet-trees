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
        /// <summary>Provides writable storage for the elements at one end of a range.</summary>
        /// <typeparam name="TBuffer">The type of buffer that implements this interface.</typeparam>
        private interface IRangeBuffer<TBuffer>
        {
            /// <summary>Gets a writable reference to the buffer's elements.</summary>
            /// <param name="slot">The buffer whose storage to use. The first call may initialize the storage.</param>
            /// <returns>A reference to the storage owned by <paramref name="slot"/>.</returns>
            /// <remarks>
            /// Passing the buffer by reference lets a value type return a reference to its inline storage.
            /// </remarks>
            ref FixedArray8<T> GetItems(ref TBuffer slot);
        }

        /// <summary>Gets a value indicating whether to store range buffers on the stack.</summary>
        /// <value>
        /// <see langword="true"/> if the elements of all three buffers fit in 16 KiB, or
        /// <see langword="false"/> to allocate their storage on the heap as needed.
        /// </value>
        /// <remarks>
        /// A splice can use two source buffers and a saved copy of the destination leaf at once.
        /// The managed size of <typeparamref name="T"/> includes references and padding.
        /// </remarks>
        private static bool UseStackRangeBuffers => Unsafe.SizeOf<T>() <= (16 * 1024) / (3 * 8);

        /// <summary>Gets a writable reference to the elements of the specified range buffer.</summary>
        /// <typeparam name="TBuffer">The type of buffer that owns the storage.</typeparam>
        /// <param name="slot">The buffer whose storage to use. The first call may initialize the storage.</param>
        /// <returns>A reference to the same storage on each call for <paramref name="slot"/>.</returns>
        private static ref FixedArray8<T> GetItems<TBuffer>(ref TBuffer slot)
            where TBuffer : struct, IRangeBuffer<TBuffer>
            => ref slot.GetItems(ref slot);

        /// <summary>Copies a span into an immutable list in input order.</summary>
        /// <param name="items">The elements to copy.</param>
        /// <returns>A frozen list that owns its element storage.</returns>
        internal static ImmutableTreeList<T> CreateFromSpan(ReadOnlySpan<T> items)
        {
            Node root = CreateRootFromSpan(items);
            return root == Node.Empty ? Empty : new ImmutableTreeList<T>(root);
        }

        /// <summary>Copies a span directly into packed leaves in input order.</summary>
        /// <param name="items">The elements to copy.</param>
        /// <returns>A frozen root that owns its element storage.</returns>
        private static Node CreateRootFromSpan(ReadOnlySpan<T> items)
        {
            LeafNode.PackedLeaves leaves = default;
            for (int i = 0; i < items.Length; i++)
                leaves.Add(in items[i]);

            return leaves.BuildFrozen();
        }

        /// <summary>Packs a sequence into leaves in a single pass.</summary>
        /// <param name="items">The elements to copy in enumeration order.</param>
        /// <returns>A frozen root that owns its element storage.</returns>
        /// <exception cref="OverflowException">The sequence contains more than <see cref="int.MaxValue"/> elements.</exception>
        private static Node CreateRootFromEnumerable(IEnumerable<T> items)
        {
            LeafNode.PackedLeaves leaves = default;
            int count = 0;
            foreach (T item in items)
            {
                count = checked(count + 1);
                leaves.Add(in item);
            }

            return count == 0 ? Node.Empty : leaves.BuildFrozen();
        }

        /// <summary>Collects matching elements in list order by reading directly from the leaves.</summary>
        /// <param name="root">The root of the tree to search.</param>
        /// <param name="match">The predicate to apply to each element.</param>
        /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
        /// <returns>An immutable list of the matching elements, or an empty list if none match.</returns>
        /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
        private static ImmutableTreeList<T> Filter(Node root, Predicate<T> match, Builder? builder)
        {
            if (root == Node.Empty)
                return Empty;

            LeafNode.PackedLeaves leaves = default;
            leaves.AppendMatches(root, match, builder);
            Node result = leaves.BuildFrozen();
            return result == Node.Empty ? Empty : new ImmutableTreeList<T>(result);
        }

        /// <summary>Stores up to one leaf of elements directly in the buffer.</summary>
        private struct InlineRangeBuffer : IRangeBuffer<InlineRangeBuffer>
        {
            private FixedArray8<T> _items;

            /// <summary>Gets a writable reference to the buffer's inline storage.</summary>
            /// <param name="slot">The buffer that contains the elements.</param>
            /// <returns>A reference to the element storage in <paramref name="slot"/>.</returns>
            public ref FixedArray8<T> GetItems(ref InlineRangeBuffer slot) => ref slot._items;
        }

        /// <summary>Stores up to one leaf of elements in an object allocated on first use.</summary>
        private struct HeapRangeBuffer : IRangeBuffer<HeapRangeBuffer>
        {
            private Storage? _storage;

            /// <summary>Gets a writable reference to the buffer's storage, allocating it if necessary.</summary>
            /// <param name="slot">The buffer that retains the allocated storage.</param>
            /// <returns>A reference to the element storage owned by <paramref name="slot"/>.</returns>
            public ref FixedArray8<T> GetItems(ref HeapRangeBuffer slot) => ref (slot._storage ??= new Storage()).Items;

            /// <summary>Holds the elements of a heap-allocated range buffer.</summary>
            /// <remarks>
            /// A full leaf can exceed the runtime's size limit for a single array element.
            /// An object field can hold the entire leaf.
            /// </remarks>
            private sealed class Storage
            {
                private FixedArray8<T> _items;

                /// <summary>Gets a writable reference to the stored elements.</summary>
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
        /// For a nonempty destination, the prefix holds as many elements as will fit between the
        /// insertion offset and the end of the leaf. When <see cref="BeforeTail"/> is present, the
        /// prefix fills the first replacement leaf exactly. The reserved full leaf and tail buffer
        /// accommodate the suffix of the insertion leaf.
        /// </para>
        /// <para>
        /// The range owns its nodes until insertion. Each completed leaf becomes a leaf of the result. Index pages
        /// are built once the destination path and final leaf boundaries are known.
        /// </para>
        /// </remarks>
        private struct PreparedRange<TBuffer>
        {
            /// <summary>The first source items reserved for the insertion leaf.</summary>
            internal TBuffer Prefix;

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

            /// <summary>Gets the node at the specified index in the run.</summary>
            /// <param name="index">The zero-based index of the node, which must be less than <see cref="Count"/>.</param>
            /// <value>The node at <paramref name="index"/>.</value>
            internal Node this[int index]
            {
                get
                {
                    int slot = _start + index;
                    return slot < _first.Length ? _first[slot] : _rest![slot - _first.Length];
                }
            }

            /// <summary>Determines how many elements or children to place in the next node.</summary>
            /// <param name="remaining">The number of elements or children left to distribute.</param>
            /// <param name="hasSuccessor">
            /// <see langword="true"/> if another node follows the run at the same height, or
            /// <see langword="false"/> if the run ends at the right edge of the tree.
            /// </param>
            /// <returns>
            /// The number that fit in the next node, reduced if necessary to leave the last node of
            /// an interior run at least half full.
            /// </returns>
            internal static int NextSize(int remaining, bool hasSuccessor)
            {
                int capacity = LeafNode.Capacity;
                return remaining > capacity && hasSuccessor
                    ? Math.Min(capacity, remaining - (capacity / 2))
                    : Math.Min(capacity, remaining);
            }

            /// <summary>Reserves space for nodes that will not fit in the inline buffer.</summary>
            /// <param name="count">The expected total node count.</param>
            /// <remarks>Call this before adding nodes. Reserving space does not change <see cref="Count"/>.</remarks>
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

            /// <summary>Inserts a node in the slot reserved at the beginning of the run.</summary>
            /// <param name="node">The node that precedes the other nodes in the run.</param>
            internal void Prepend(Node node)
            {
                Debug.Assert(_start > 0, "Prepending a node requires a reserved slot.");
                _first[--_start] = node;
                Count++;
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
            /// <summary>Gets the maximum number of elements a leaf can hold.</summary>
            internal static int Capacity => default(FixedArray8<int>).Length;

            /// <summary>Reads a sequence once and prepares its elements for insertion.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="source">The sequence to read. Any enumerator is disposed before returning.</param>
            /// <param name="limit">The number of elements the destination can accept without overflowing.</param>
            /// <param name="prefixLength">
            /// The number of elements to reserve for the insertion leaf, from zero through
            /// <see cref="Capacity"/>.
            /// </param>
            /// <param name="range">
            /// When this method returns, contains the source elements in order. A range that fits in
            /// the prefix and tail buffers requires no leaf allocations.
            /// </param>
            /// <exception cref="OverflowException">The source contains more than <paramref name="limit"/> elements.</exception>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal static void ReadRange<TBuffer>(IEnumerable<T> source, int limit, int prefixLength, out PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                range = default;

                // The insertion leaf and source prefix form one leaf before the packed middle.
                range.Leaves = new NodeRun(prefixSlots: 1);
                if (source is T[] array)
                {
                    ReadArray(array, limit, prefixLength, ref range);
                    return;
                }

                ReadEnumerable(source, limit, prefixLength, ref range);
            }

            /// <summary>Fills a prepared range by enumerating the source once.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="source">The sequence to enumerate.</param>
            /// <param name="limit">The number of elements the destination can accept before enumeration.</param>
            /// <param name="prefixLength">
            /// The number of elements to reserve for the insertion leaf, from zero through
            /// <see cref="Capacity"/>.
            /// </param>
            /// <param name="range">An initially empty range that receives the elements in enumeration order.</param>
            /// <exception cref="OverflowException">The source contains more than <paramref name="limit"/> elements.</exception>
            /// <remarks>
            /// If the source's exact type is <see cref="List{T}"/>, its count is checked against
            /// <paramref name="limit"/> before enumeration. For other sequences, the check occurs after
            /// advancing the enumerator and before reading the first excess element. The enumerator is
            /// disposed even if reading the sequence fails.
            /// <para>
            /// Keeping enumeration separate from array copies avoids reserving space for the value
            /// returned by <see cref="IEnumerator{T}.Current"/> when copying an array of large elements.
            /// </para>
            /// </remarks>
            private static void ReadEnumerable<TBuffer>(IEnumerable<T> source, int limit, int prefixLength, ref PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                if (source is List<T> list && list.GetType() == typeof(List<T>) && list.Count > limit)
                    throw new OverflowException();

                using IEnumerator<T> enumerator = source.GetEnumerator();
                while (enumerator.MoveNext())
                {
                    if (range.Count == limit)
                        throw new OverflowException();

                    T item = enumerator.Current;
                    if (range.Count < prefixLength)
                    {
                        GetItems(ref range.Prefix)[range.Count] = item;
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

            /// <summary>Fills a prepared range with the elements of an array.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="array">The array to copy.</param>
            /// <param name="limit">The maximum accepted array length.</param>
            /// <param name="prefixLength">
            /// The number of elements to reserve for the insertion leaf, from zero through
            /// <see cref="Capacity"/>.
            /// </param>
            /// <param name="range">An initially empty range that receives the elements in array order.</param>
            /// <exception cref="OverflowException">The array exceeds <paramref name="limit"/>.</exception>
            private static void ReadArray<TBuffer>(T[] array, int limit, int prefixLength, ref PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                if (array.Length > limit)
                    throw new OverflowException();

                range.Count = array.Length;
                int prefixCount = Math.Min(prefixLength, array.Length);
                if (prefixCount != 0)
                    CopyArray(array, 0, prefixCount, ref GetItems(ref range.Prefix));

                int index = prefixCount;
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
            /// <param name="destinationIndex">The zero-based starting index in the buffer. The default is zero.</param>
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

            /// <summary>Inserts a prepared range that fits in this leaf.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="offset">The zero-based insertion index in this leaf, from zero through <see cref="Count"/>.</param>
            /// <param name="range">
            /// The elements to insert. The range must fit in the unused space in this leaf, so all
            /// elements are in the prefix. The range is left unchanged.
            /// </param>
            /// <returns>
            /// The leaf containing the inserted elements. A writable leaf is updated in place.
            /// A frozen leaf is copied before insertion.
            /// </returns>
            /// <remarks>The caller checks growth first and then updates the ancestor counts and offsets.</remarks>
            internal LeafNode InsertIntoLeaf<TBuffer>(int offset, ref PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                Debug.Assert(range.Count <= Capacity - Count, "The entire range must fit in the insertion leaf.");
                LeafNode result = AsMutable();
                if (offset < _count)
                    result._data.CopyTo(offset, ref result._data, offset + range.Count, _count - offset);

                GetItems(ref range.Prefix).CopyTo(0, ref result._data, offset, range.Count);
                result._count += range.Count;
                return result;
            }

            /// <summary>Builds a packed tree from a range prepared for an empty destination.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="range">
            /// A nonempty range with an empty prefix. This method consumes the range and may reuse
            /// its list of leaves to build the index nodes.
            /// </param>
            /// <returns>The root of a packed tree that retains every leaf built while reading the source.</returns>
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

            /// <summary>Combines a prepared range with the elements of the insertion leaf.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="destination">The leaf at the insertion point.</param>
            /// <param name="offset">
            /// The zero-based insertion index in <paramref name="destination"/>.
            /// An index equal to the leaf's count appends the elements.
            /// </param>
            /// <param name="range">
            /// The source range, which must exceed the available space in <paramref name="destination"/>.
            /// This method consumes its leaves and buffers.
            /// </param>
            /// <param name="hasSuccessor">
            /// <see langword="true"/> if another destination leaf follows the replacement leaves, or
            /// <see langword="false"/> if they end at the right edge of the tree.
            /// </param>
            /// <param name="leaves">
            /// When this method returns, contains the replacement leaves in order. Each is at least half
            /// full, except that the last may be smaller if <paramref name="hasSuccessor"/> is
            /// <see langword="false"/>.
            /// </param>
            /// <remarks>
            /// A writable destination leaf may be reused. For an append, the prefix fills the last
            /// destination leaf and the remaining source leaves are already in order. For an interior
            /// insertion, the suffix of the destination leaf follows the source elements.
            /// </remarks>
            internal static void PrepareSplice<TBuffer>(LeafNode destination, int offset, ref PreparedRange<TBuffer> range, bool hasSuccessor, out NodeRun leaves)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                if (offset == destination.Count)
                {
                    Debug.Assert(!hasSuccessor, "Only the last leaf accepts an insertion at its end.");
                    range.Leaves.Prepend(destination.FillFromPrefix(offset, ref range));
                    leaves = range.Leaves;
                    if (range.BeforeTail != null)
                        leaves.Add(range.BeforeTail);

                    var last = new LeafNode { _count = range.TailCount };
                    GetItems(ref range.Tail).CopyTo(0, ref last._data, 0, range.TailCount);
                    leaves.Add(last);
                    return;
                }

                int suffixCount = destination.Count - offset;
                scoped ref FixedArray8<T> original = ref destination._data;
                TBuffer savedDestination = default;
                LeafNode? writable = destination.IsFrozen ? null : destination;
                if (writable != null)
                {
                    // A frozen leaf remains readable. Save a writable leaf before overwriting its items.
                    ref FixedArray8<T> snapshot = ref GetItems(ref savedDestination);
                    snapshot = original;
                    original = ref snapshot;
                }

                if (range.BeforeTail is not LeafNode full)
                {
                    leaves = default;
                    int prefixCount = Math.Min(Capacity - offset, range.Count);
                    var local = new BoundaryLeaves(destination.Count + range.Count, hasSuccessor, writable);
                    local.Append(ref original, 0, offset, ref leaves);
                    local.Append(ref GetItems(ref range.Prefix), 0, prefixCount, ref leaves);
                    if (range.TailCount != 0)
                        local.Append(ref GetItems(ref range.Tail), 0, range.TailCount, ref leaves);
                    local.Append(ref original, offset, suffixCount, ref leaves);
                    return;
                }

                // The full leaf before the tail can supply any elements needed to balance the last
                // two leaves, so the first replacement leaf can stay full even with no middle leaves.
                range.Leaves.Prepend(destination.FillFromPrefix(offset, ref range));
                leaves = range.Leaves;

                // The prefix has been copied. Reuse its buffer to save the full leaf before repacking it.
                ref FixedArray8<T> savedFull = ref GetItems(ref range.Prefix);
                savedFull = full._data;
                var tail = new BoundaryLeaves(Capacity + range.TailCount + suffixCount, hasSuccessor, full);
                tail.Append(ref savedFull, 0, Capacity, ref leaves);
                tail.Append(ref GetItems(ref range.Tail), 0, range.TailCount, ref leaves);
                tail.Append(ref original, offset, suffixCount, ref leaves);
            }

            /// <summary>Fills the first replacement leaf with the reserved source prefix.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="offset">The zero-based index at which the prefix starts in this leaf.</param>
            /// <param name="range">The prepared range whose prefix fills the leaf from <paramref name="offset"/> to capacity.</param>
            /// <returns>This leaf if it is writable or the prefix is empty, or a writable copy otherwise.</returns>
            private LeafNode FillFromPrefix<TBuffer>(int offset, ref PreparedRange<TBuffer> range)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                Debug.Assert(range.Count >= Capacity - offset, "The source prefix must fill the first leaf.");
                if (offset == Capacity)
                    return this;

                LeafNode first = AsMutable();
                GetItems(ref range.Prefix).CopyTo(0, ref first._data, offset, Capacity - offset);
                first._count = Capacity;
                return first;
            }

            /// <summary>Packs a boundary run whose length and final occupancy are already known.</summary>
            private struct BoundaryLeaves
            {
                private readonly bool _hasSuccessor;
                private int _remaining;
                private int _leafSize;
                private LeafNode? _current;
                private LeafNode? _reuse;

                /// <summary>Initializes a new instance of the <see cref="BoundaryLeaves"/> struct.</summary>
                /// <param name="count">The number of items to distribute.</param>
                /// <param name="hasSuccessor">
                /// <see langword="true"/> if another leaf follows this run, or <see langword="false"/>
                /// if the last leaf may be less than half full.
                /// </param>
                /// <param name="reuse">A writable leaf whose elements have been saved, or <see langword="null"/>.</param>
                internal BoundaryLeaves(int count, bool hasSuccessor, LeafNode? reuse)
                {
                    _remaining = count;
                    _hasSuccessor = hasSuccessor;
                    _reuse = reuse;
                }

                /// <summary>Appends a range of buffered elements to the leaves being assembled.</summary>
                /// <param name="source">The saved elements to read. The buffer remains unchanged.</param>
                /// <param name="offset">The zero-based index of the first element to copy.</param>
                /// <param name="count">The number of elements to copy from the buffer.</param>
                /// <param name="leaves">The run to which each completed leaf is appended.</param>
                /// <remarks>
                /// Successive calls must supply the total number of elements specified at construction.
                /// A partially filled leaf is retained until it reaches its planned size.
                /// </remarks>
                internal void Append(ref FixedArray8<T> source, int offset, int count, ref NodeRun leaves)
                {
                    while (count > 0)
                    {
                        if (_current == null)
                        {
                            _leafSize = NodeRun.NextSize(_remaining, _hasSuccessor);
                            _current = _reuse ?? new LeafNode();
                            _reuse = null;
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

            /// <summary>Packs elements into leaves in the order they are added.</summary>
            /// <remarks>
            /// The default value represents an empty sequence. A new leaf is allocated only when
            /// an element needs space, so all leaves except possibly the last are full.
            /// </remarks>
            internal struct PackedLeaves
            {
                /// <summary>The last leaf, or <see langword="null"/> if no elements have been added.</summary>
                private LeafNode? _tail;

                /// <summary>The full leaves that precede <see cref="_tail"/>, in list order.</summary>
                private NodeRun _complete;

                /// <summary>Appends the matching elements of a subtree in list order.</summary>
                /// <param name="node">The root of a nonempty subtree.</param>
                /// <param name="match">The predicate to apply to each element.</param>
                /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
                /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
                internal void AppendMatches(Node node, Predicate<T> match, Builder? builder)
                {
                    if (node is LeafNode leaf)
                    {
                        AppendLeafMatches(leaf, match, builder);
                        return;
                    }

                    var page = (IndexNode)node;
                    for (int i = 0; i < page.NodeCount; i++)
                        AppendMatches(page.ChildAt(i), match, builder);
                }

                /// <summary>Appends the matching elements of a leaf in list order.</summary>
                /// <param name="leaf">The leaf to search.</param>
                /// <param name="match">The predicate to apply to each element.</param>
                /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
                /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
                /// <remarks>
                /// The predicate takes its argument by value. Keeping this method out of line prevents
                /// each recursive call to <see cref="AppendMatches"/> from reserving stack space for that argument.
                /// </remarks>
                [MethodImpl(MethodImplOptions.NoInlining)]
                private void AppendLeafMatches(LeafNode leaf, Predicate<T> match, Builder? builder)
                {
                    int version = builder?.Version ?? 0;
                    for (int i = 0; i < leaf._count; i++)
                    {
                        ref readonly T value = ref leaf.GetItemReference(i);
                        bool keep = match(value);
                        builder?.ThrowIfModifiedDuringCallback(version);
                        if (keep)
                            Add(in value);
                    }
                }

                /// <summary>Appends an element, starting a new leaf if necessary.</summary>
                /// <param name="value">A read-only reference to the element to append.</param>
                /// <remarks>
                /// On targets where the leaf's indexer takes the element by value, keeping this store
                /// in a separate method leaves more stack space available to the predicate.
                /// </remarks>
                [MethodImpl(MethodImplOptions.NoInlining)]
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

                /// <summary>Builds a tree from the accumulated leaves without freezing the result.</summary>
                /// <returns>The root of the tree, or <see cref="Node.Empty"/> if no elements were added.</returns>
                /// <remarks>
                /// Building the tree consumes the accumulated leaves and can overwrite entries in
                /// <see cref="_complete"/>. Reset the accumulator before adding more elements.
                /// </remarks>
                internal Node Build()
                {
                    if (_tail == null)
                        return Node.Empty;
                    if (_complete.Count == 0)
                        return _tail;

                    _complete.Add(_tail);
                    return IndexNode.BuildRoot(ref _complete);
                }

                /// <summary>Builds and freezes a tree from the accumulated leaves.</summary>
                /// <returns>The frozen root, or <see cref="Node.Empty"/> if no elements were added.</returns>
                /// <remarks>
                /// This operation consumes the accumulated leaves. Building the tree can overwrite entries
                /// in <see cref="_complete"/>, and the resulting tree owns the frozen leaves.
                /// </remarks>
                internal Node BuildFrozen()
                {
                    Node root = Build();
                    root.Freeze();
                    return root;
                }
            }
        }
    }
}
