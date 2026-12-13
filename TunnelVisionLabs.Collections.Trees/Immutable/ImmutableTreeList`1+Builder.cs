// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;

    public partial class ImmutableTreeList<T>
    {
        public sealed class Builder : IList<T>, IReadOnlyList<T>, IList
        {
            // A null cache marks a shared root left by RemoveAll. It is frozen
            // for other owners, but this builder still removes incrementally.
            // Freezing or replacing it ends that state. Empty is a valid fallback
            // because ToImmutable checks the root before reusing a snapshot.
            private ImmutableTreeList<T>? _immutableList;
            private Node _root;
            private int _version;

            // Some operations invalidate enumerators without changing the items or their order.
            private int _contentVersion;

            private SortScope? _activeSort;

            internal Builder(ImmutableTreeList<T> list)
            {
                _immutableList = list;
                _root = list._root;
            }

            public int Count => _root.Count;

            bool ICollection<T>.IsReadOnly => false;

            bool IList.IsFixedSize => false;

            bool IList.IsReadOnly => false;

            bool ICollection.IsSynchronized => false;

            object ICollection.SyncRoot => this;

            internal int Version => _version;

            public T this[int index]
            {
                get
                {
                    if (index < 0)
                        throw new ArgumentOutOfRangeException(nameof(index));
                    if (index >= Count)
                        throw new ArgumentOutOfRangeException($"{nameof(index)} must be less than {nameof(Count)}", nameof(index));

                    return _root[index];
                }

                set
                {
                    if (index < 0)
                        throw new ArgumentOutOfRangeException(nameof(index));
                    if (index >= Count)
                        throw new ArgumentOutOfRangeException($"{nameof(index)} must be less than {nameof(Count)}", nameof(index));

                    SetRoot(_root.SetItem(index, value));
                    RecordContentEdit(index, index + 1);
                    _version++;
                }
            }

            object? IList.this[int index]
            {
                get
                {
                    if ((uint)index >= Count)
                        throw new ArgumentOutOfRangeException(nameof(index));

                    return this[index];
                }

                set
                {
                    if (value == null && default(T) != null)
                        throw new ArgumentNullException(nameof(value));
                    if ((uint)index >= Count)
                        throw new ArgumentOutOfRangeException(nameof(index));

                    try
                    {
                        this[index] = (T)value!;
                    }
                    catch (InvalidCastException)
                    {
                        Debug.Assert(value is object, $"Assertion failed: {nameof(value)} is object");
                        throw new ArgumentException($"The value \"{value.GetType()}\" isn't of type \"{typeof(T)}\" and can't be used in this generic collection.", nameof(value));
                    }
                }
            }

            public void Add(T item)
            {
                SetRoot(Node.Add(_root, item));
                _contentVersion++;
                _version++;
            }

            public void AddRange(IEnumerable<T> items) => InsertRangeCore(Count, items, append: true);

            /// <summary>Searches the sorted builder for an item using the default comparer.</summary>
            /// <param name="item">The item to find.</param>
            /// <returns>A matching index, or the bitwise complement of the insertion index.</returns>
            /// <remarks>If a comparison edits the builder and preserves sort order, the search includes the whole current builder.</remarks>
            /// <seealso cref="BinarySearch(int, int, T, IComparer{T})"/>
            public int BinarySearch(T item) => BinarySearch(item, comparer: null);

            /// <summary>Searches the sorted builder for an item using the specified comparer.</summary>
            /// <param name="item">The item to find.</param>
            /// <param name="comparer">The ordering of the items, or <see langword="null"/> for the default comparer.</param>
            /// <returns>A matching index, or the bitwise complement of the insertion index.</returns>
            /// <remarks>If a comparison edits the builder and preserves sort order, the search includes the whole current builder.</remarks>
            /// <seealso cref="BinarySearch(int, int, T, IComparer{T})"/>
            public int BinarySearch(T item, IComparer<T>? comparer)
                => IndexNode.BinarySearchBuilder(in _root, _root.Span, item, comparer ?? Comparer<T>.Default, this, wholeList: true);

            /// <summary>Searches a sorted range of the builder for an item.</summary>
            /// <param name="index">The zero-based start of the range.</param>
            /// <param name="count">The number of items to search.</param>
            /// <param name="item">The item to find.</param>
            /// <param name="comparer">The ordering of the range, or <see langword="null"/> for the default comparer.</param>
            /// <returns>A matching index, or the bitwise complement of the insertion index within the range.</returns>
            /// <remarks>
            /// If a comparison edits the builder and preserves the sort order, the search uses the original range
            /// up to the current end of the builder. It can repeat comparisons if an edit invalidates the search.
            /// If another edit invalidates the retry, the search throws <see cref="InvalidOperationException"/>.
            /// Comparer exceptions propagate from leaf comparisons. A comparison at a child boundary wraps
            /// the original exception in <see cref="InvalidOperationException"/>.
            /// </remarks>
            /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> or <paramref name="count"/> is negative.</exception>
            /// <exception cref="ArgumentException">The range extends beyond the builder.</exception>
            public int BinarySearch(int index, int count, T item, IComparer<T>? comparer)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > Count - count)
                    throw new ArgumentException();

                return IndexNode.BinarySearchBuilder(in _root, new TreeSpan(index, count), item, comparer ?? Comparer<T>.Default, this);
            }

            public void Clear()
            {
                if (Count != 0)
                {
                    SetRoot(Node.Empty);
                    RecordContentEdit(0, int.MaxValue);
                    _version++;
                }
            }

            public bool Contains(T item) => IndexOf(item) >= 0;

            /// <summary>Converts a snapshot of the builder's elements in list order.</summary>
            /// <typeparam name="TOutput">The type of the converted elements.</typeparam>
            /// <param name="converter">The function to apply once to each element, starting at index zero.</param>
            /// <returns>An immutable list of the converted values. Edits made by the converter affect only the builder.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="converter"/> is <see langword="null"/>.</exception>
            public ImmutableTreeList<TOutput> ConvertAll<TOutput>(Func<T, TOutput> converter)
            {
                ArgumentNullException.ThrowIfNull(converter);
                Node root = _root;
                root.Freeze();
                _immutableList ??= Empty;
                return new ImmutableTreeList<TOutput>(root.ConvertAll(converter));
            }

            public void CopyTo(T[] array) => CopyTo(0, array, 0, Count);

            public void CopyTo(T[] array, int arrayIndex) => CopyTo(0, array, arrayIndex, Count);

            public void CopyTo(int index, T[] array, int arrayIndex, int count)
            {
                ArgumentNullException.ThrowIfNull(array);
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (arrayIndex < 0)
                    throw new ArgumentOutOfRangeException(nameof(arrayIndex));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (Count - index < count)
                    throw new ArgumentOutOfRangeException();
                if (array.Length - arrayIndex < count)
                    throw new ArgumentOutOfRangeException(string.Empty, "Not enough space is available in the destination array.");

                if (count == 0)
                    return;

                if (Node.UseIndexedCopy(_root, count))
                    Node.CopyIndexedRange(this, index, array, arrayIndex, count);
                else
                    Node.CopyTypedRange(_root, index, array, arrayIndex, count, builder: this);
            }

            public bool Exists(Predicate<T> match) => FindIndex(match) >= 0;

            [return: MaybeNull]
            public T Find(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                foreach (T item in this)
                {
                    if (match(item))
                        return item;
                }

                return default;
            }

            public ImmutableTreeList<T> FindAll(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                return UseWideFilter ? ToImmutable().FilterWide(match, this) : Filter(GetEnumerator(), match);
            }

            public int FindIndex(Predicate<T> match) => FindIndex(0, Count, match);

            public int FindIndex(int startIndex, Predicate<T> match) => FindIndex(startIndex, Count - startIndex, match);

            public int FindIndex(int startIndex, int count, Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);
                if (startIndex < 0)
                    throw new ArgumentOutOfRangeException(nameof(startIndex));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (startIndex > Count - count)
                    throw new ArgumentOutOfRangeException();

                return IndexNode.SearchBuilder(_root, new TreeSpan(startIndex, count), match, backward: false);
            }

            [return: MaybeNull]
            public T FindLast(Predicate<T> match)
            {
                int index = FindLastIndex(match);
                if (index < 0)
                    return default;

                return this[index];
            }

            public int FindLastIndex(Predicate<T> match) => FindLastIndex(Count - 1, Count, match);

            public int FindLastIndex(int startIndex, Predicate<T> match) => FindLastIndex(startIndex, startIndex + 1, match);

            public int FindLastIndex(int startIndex, int count, Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                if (Count == 0)
                {
                    if (startIndex != -1)
                        throw new ArgumentOutOfRangeException(nameof(startIndex));
                }
                else
                {
                    if ((uint)startIndex >= (uint)Count)
                        throw new ArgumentOutOfRangeException(nameof(startIndex));
                }

                if (count < 0 || startIndex - count + 1 < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));

                return IndexNode.SearchBuilder(_root, TreeSpan.FromReverseSpan(startIndex, count), match, backward: true);
            }

            public void ForEach(Action<T> action)
            {
                ArgumentNullException.ThrowIfNull(action);

                foreach (T item in this)
                {
                    action(item);
                }
            }

            public Enumerator GetEnumerator() => new Enumerator(ToImmutable(), this);

            public ImmutableTreeList<T> GetRange(int index, int count) => ToImmutable().GetRange(index, count);

            public int IndexOf(T item) => IndexOf(item, 0, Count, equalityComparer: null);

            public int IndexOf(T item, int index) => IndexOf(item, index, Count - index, equalityComparer: null);

            public int IndexOf(T item, int index, int count) => IndexOf(item, index, count, equalityComparer: null);

            public int IndexOf(T item, int index, int count, IEqualityComparer<T>? equalityComparer)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > Count - count)
                    throw new ArgumentOutOfRangeException();

                return IndexNode.SearchBuilder(_root, new TreeSpan(index, count), item, equalityComparer ?? EqualityComparer<T>.Default, backward: false);
            }

            public void Insert(int index, T item)
            {
                SetRoot(Node.Insert(_root, index, item));
                RecordContentEdit(index, int.MaxValue);
                _version++;
            }

            public void InsertRange(int index, IEnumerable<T> items) => InsertRangeCore(index, items, append: false);

            public int LastIndexOf(T item) => LastIndexOf(item, Count - 1, Count, equalityComparer: null);

            public int LastIndexOf(T item, int startIndex) => LastIndexOf(item, startIndex, startIndex + 1, equalityComparer: null);

            public int LastIndexOf(T item, int startIndex, int count) => LastIndexOf(item, startIndex, count, equalityComparer: null);

            public int LastIndexOf(T item, int startIndex, int count, IEqualityComparer<T>? equalityComparer)
            {
                if (Count == 0)
                {
                    // index and count are not validated for empty lists. This strange behavior matches the behavior for
                    // List<T>.
                    return -1;
                }

                if (startIndex < 0)
                    throw new ArgumentOutOfRangeException(nameof(startIndex));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));

                if ((uint)startIndex >= (uint)Count)
                    throw new ArgumentOutOfRangeException(nameof(startIndex));

                if (count < 0 || startIndex - count + 1 < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));

                return IndexNode.SearchBuilder(_root, TreeSpan.FromReverseSpan(startIndex, count), item, equalityComparer ?? EqualityComparer<T>.Default, backward: true);
            }

            public bool Remove(T item)
            {
                int index = IndexOf(item);
                if (index >= 0)
                {
                    RemoveAt(index);
                    return true;
                }

                return false;
            }

            /// <summary>Removes the items that match the predicate.</summary>
            /// <param name="match">The predicate to apply in list order.</param>
            /// <returns>The number of items removed by this call, excluding edits made by the predicate.</returns>
            /// <remarks>
            /// <para>When the builder starts from a published snapshot, such as immediately after
            /// <see cref="ImmutableTreeList{T}.ToBuilder"/> or <see cref="ToImmutable"/>, the predicate examines
            /// the starting items. On success, the filtered result replaces the builder and overwrites edits
            /// made by the predicate.</para>
            /// <para>When removing incrementally from a writable tree or from a shared subtree left by an
            /// earlier <see cref="RemoveAll"/> call without publishing a snapshot, each removal is visible
            /// to the next callback. If a callback edits or reorders items, its decision for that index is
            /// discarded and the scan continues at the next index in the edited builder.</para>
            /// <para>If the predicate throws, the exception propagates. Edits made by the predicate and
            /// removals already applied to the builder remain.</para>
            /// </remarks>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            public int RemoveAll(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                int removed;
                if (_root.IsFrozen && _immutableList != null)
                {
                    Node original = _root;
                    int firstRemoval = 0;
                    Node result = _activeSort == null
                        ? Node.RemoveAll(original, match)
                        : RemoveAllTrackingStart(original, match, out firstRemoval);
                    removed = original.Count - result.Count;

                    SetRoot(result, continueIncrementally: removed != 0);
                    if (removed != 0)
                        RecordContentEdit(firstRemoval, int.MaxValue);
                }
                else
                {
                    removed = RemoveAllWritable(match);
                }

                _version++;
                return removed;
            }

            private static Node RemoveAllTrackingStart(Node root, Predicate<T> match, out int firstRemoval)
            {
                // A frozen removal scans the starting list in order. Only an earlier
                // removal can change the positions occupied by the active sort range.
                int first = int.MaxValue;
                int next = 0;
                Node result = Node.RemoveAll(root, MatchAndRecord);
                firstRemoval = first;
                return result;

                bool MatchAndRecord(T item)
                {
                    int index = next++;
                    bool accepted = match(item);
                    if (accepted && first == int.MaxValue)
                        first = index;

                    return accepted;
                }
            }

            private int RemoveAllWritable(Predicate<T> match)
            {
                int index = 0;
                int removed = 0;

                // A small tree can start removing by index without setting up a leaf scan.
                if (Count > 2 * LeafNode.Capacity)
                {
                    index = FindFirstRemoval(match);
                    if (index < 0)
                        return 0;

                    RemoveAt(index, continueIncrementally: true);
                    removed++;
                }

                // Publish even a collapsed root before the next callback can observe
                // the builder, freeze a snapshot, or throw.
                while (index < Count)
                {
                    // An edit during the callback can replace the item at this index.
                    // Discard that decision and continue at the next live index.
                    int contentVersion = _contentVersion;
                    bool selected = UseWideFilter ? MatchWideAt(_root, index, match) : MatchAt(_root, index, match);
                    if (selected && contentVersion == _contentVersion)
                    {
                        RemoveAt(index, continueIncrementally: true);
                        removed++;
                    }
                    else
                    {
                        index++;
                    }
                }

                return removed;
            }

            // Keep both by-value calls outside RemoveAllWritable so its first scan
            // does not carry the indexed loop's argument. Small values can inline.
            private static bool MatchAt(Node root, int index, Predicate<T> match) => match(root[index]);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool MatchWideAt(Node root, int index, Predicate<T> match)
            {
                (LeafNode leaf, int offset) = root.GetLeafNode(index);
                return match(leaf.GetItemReference(offset));
            }

            private int FindFirstRemoval(Predicate<T> match)
            {
                int index = 0;
                LeafCursor cursor = default;
                while (index < Count)
                {
                    LeafNode leaf = cursor.Next(_root, index, out int offset);
                    int version = _version;
                    int contentVersion = _contentVersion;
                    int leafStart = index - offset;
                    int end = leaf.Count;
                    while (offset < end)
                    {
                        if (match(leaf.GetItemReference(offset)) && contentVersion == _contentVersion)
                            return leafStart + offset;

                        offset++;
                        if (_version != version || _contentVersion != contentVersion)
                        {
                            // The next logical index may now belong to another leaf or root.
                            cursor = default;
                            break;
                        }
                    }

                    index = leafStart + offset;
                }

                return -1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private void SetRoot(Node root, bool continueIncrementally = false)
            {
                if (root != _root)
                {
                    _root = root;
                    _immutableList ??= Empty;
                }

                // Keep a surviving subtree shared while preserving incremental removal until publication.
                if (continueIncrementally && root != Node.Empty && root.IsFrozen)
                    _immutableList = null;
            }

            public void RemoveAt(int index) => RemoveAt(index, continueIncrementally: false);

            private void RemoveAt(int index, bool continueIncrementally)
            {
                SetRoot(Node.RemoveAt(_root, index), continueIncrementally);
                RecordContentEdit(index, int.MaxValue);
                _version++;
            }

            internal void RemoveRange(int index, int count)
            {
                SetRoot(Node.RemoveRange(_root, index, count));
                if (count != 0)
                    RecordContentEdit(index, int.MaxValue);

                _version++;
            }

            public void Reverse() => Reverse(0, Count);

            public void Reverse(int index, int count)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > Count - count)
                    throw new ArgumentException();

                if (count != 0)
                {
                    SetRoot(_root.Reverse(new TreeSpan(index, count)));
                    if (count > 1)
                        RecordContentEdit(index, index + count);

                    _version++;
                }
            }

            public void Sort() => Sort(0, Count, comparer: null);

            public void Sort(IComparer<T>? comparer) => Sort(0, Count, comparer);

            public void Sort(Comparison<T> comparison)
            {
                ArgumentNullException.ThrowIfNull(comparison);

                Sort(0, Count, new ComparisonComparer<T>(comparison));
            }

            public void Sort(int index, int count, IComparer<T>? comparer)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > Count - count)
                    throw new ArgumentException();

                // A comparer can throw after the writable tree has already been reordered.
                if (count > 1)
                    RecordContentEdit(index, index + count);

                var span = new TreeSpan(index, count);
                comparer ??= Comparer<T>.Default;
                if (count > 1 && !_root.IsFrozen && !Node.IsPrimitiveDefaultOrdering(comparer))
                    SortWritableWithComparer(span, comparer);
                else
                    SetRoot(_root.SortRange(span, comparer, forBuilder: true));

                _version++;
            }

            private void SortWritableWithComparer(TreeSpan span, IComparer<T> comparer)
            {
                // Comparisons can publish the builder. Keep the sort's writes out of its live tree.
                Node workingRoot = _root.CopyWritableSortRange(span);
                int version = _version;
                int contentVersion = _contentVersion;
                var scope = new SortScope(span, _activeSort);
                _activeSort = scope;
                Node sortedRoot;
                try
                {
                    sortedRoot = workingRoot.Sort(span, comparer);
                }
                catch
                {
                    // Preserve completed sort edits unless the comparer made its own edits.
                    if (contentVersion == _contentVersion)
                    {
                        if (version == _version)
                            SetRoot(workingRoot);
                        else
                            ApplySortedRange(workingRoot, span);
                    }

                    throw;
                }
                finally
                {
                    _activeSort = scope.Parent;
                }

                // Repacking can move shared children without changing the contents.
                // A nested sort can change the contents before throwing, without
                // invalidating enumerators. Both versions must agree to reuse the root.
                if (version == _version && contentVersion == _contentVersion)
                    SetRoot(sortedRoot);
                else if (!scope.IsInvalidated && span.IsSubspanOf(_root.Span))
                    ApplySortedRange(sortedRoot, span);
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private void RecordContentEdit(int start, int endExclusive)
            {
                _contentVersion++;
                if (_activeSort is SortScope scope)
                    InvalidateSortRanges(scope, start, endExclusive);
            }

            private static void InvalidateSortRanges(SortScope scope, int start, int endExclusive)
            {
                for (SortScope? active = scope; active != null; active = active.Parent)
                {
                    if (start < active.Span.EndExclusive && endExclusive > active.Span.Start)
                        active.IsInvalidated = true;
                }
            }

            // Keep the indexed assignment's by-value temporary out of the sort's stack frame.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private void ApplySortedRange(Node sortedRoot, TreeSpan span)
            {
                // The comparer may have edited items outside the range or changed the tree shape.
                Node root = _root;
                for (int i = span.Start; i < span.EndExclusive; i++)
                    root = root.SetItem(i, sortedRoot[i]);

                SetRoot(root);
            }

            public ImmutableTreeList<T> ToImmutable()
            {
                Node root = _root;
                root.Freeze();
                if (_immutableList != null && root == _immutableList._root)
                    return _immutableList;

                _immutableList = new ImmutableTreeList<T>(root);
                return _immutableList;
            }

            public bool TrueForAll(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                foreach (T item in this)
                {
                    if (!match(item))
                        return false;
                }

                return true;
            }

            private void InsertRangeCore(int index, IEnumerable<T> items, bool append)
            {
                Node.ValidateInsertRange(_root, index, items);
                int addedCount;
                if (items is ImmutableTreeList<T> list)
                {
                    addedCount = list.Count;
                    SetRoot(Node.InsertTree(_root, index, list._root));
                }
                else if (items is Builder builder)
                {
                    addedCount = builder.Count;
                    SetRoot(Node.InsertTree(_root, index, builder));
                }
                else if (items is T[] array)
                {
                    // Reading an array cannot invoke callbacks that change the insertion point.
                    addedCount = array.Length;
                    SetRoot(Node.ReadAndInsertSequence(_root, index, array));
                }
                else
                {
                    addedCount = UseStackRangeBuffers
                        ? InsertEnumerable<InlineRangeBuffer>(index, items, append)
                        : InsertEnumerable<HeapRangeBuffer>(index, items, append);
                }

                if (addedCount != 0)
                {
                    if (append)
                        _contentVersion++;
                    else
                        RecordContentEdit(index, int.MaxValue);
                }

                if (!append || addedCount != 0)
                    _version++;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private int InsertEnumerable<TBuffer>(int index, IEnumerable<T> items, bool append)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                (LeafNode? leaf, int offset) = Node.GetSequenceInsertionPoint(_root, index);
                int prefixLength = leaf == null ? 0 : LeafNode.Capacity - offset;
                LeafNode.ReadRange(items, int.MaxValue - Count, prefixLength, out PreparedRange<TBuffer> range, deferLimitForCallbacks: true);

                // A callback can move the insertion leaf or append position before disposal returns.
                SetRoot(Node.InsertSequence(_root, append ? Count : index, ref range, null, offset));
                return range.Count;
            }

            IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            int IList.Add(object? value)
            {
                if (value == null && default(T) != null)
                    throw new ArgumentNullException(nameof(value));

                try
                {
                    Add((T)value!);
                }
                catch (InvalidCastException)
                {
                    Debug.Assert(value is object, $"Assertion failed: {nameof(value)} is object");
                    throw new ArgumentException($"The value \"{value.GetType()}\" isn't of type \"{typeof(T)}\" and can't be used in this generic collection.", nameof(value));
                }

                return Count - 1;
            }

            bool IList.Contains(object? value)
            {
                if (value == null)
                {
                    if (default(T) == null)
                        return Contains(default!);
                }
                else if (value is T)
                {
                    return Contains((T)value);
                }

                return false;
            }

            int IList.IndexOf(object? value)
            {
                if (value == null)
                {
                    if (default(T) == null)
                        return IndexOf(default!);
                }
                else if (value is T)
                {
                    return IndexOf((T)value);
                }

                return -1;
            }

            void IList.Insert(int index, object? value)
            {
                if (value == null && default(T) != null)
                    throw new ArgumentNullException(nameof(value));
                if ((uint)index >= Count)
                    throw new ArgumentOutOfRangeException(nameof(index));

                try
                {
                    Insert(index, (T)value!);
                }
                catch (InvalidCastException)
                {
                    Debug.Assert(value is object, $"Assertion failed: {nameof(value)} is object");
                    throw new ArgumentException(string.Format("The value \"{0}\" isn't of type \"{1}\" and can't be used in this generic collection.", value.GetType(), typeof(T)), nameof(value));
                }
            }

            void IList.Remove(object? value)
            {
                int index = ((IList)this).IndexOf(value);
                if (index >= 0)
                    RemoveAt(index);
            }

            void ICollection.CopyTo(Array array, int index)
            {
                ArgumentNullException.ThrowIfNull(array);
#if NETFRAMEWORK || NETSTANDARD
                // A successful vector match also establishes rank one and lower bound zero.
                if (Node.IsShortValueType && index >= 0 && _root is LeafNode valueLeaf && valueLeaf.TryCopyShortValues(array, index))
                    return;
#endif

                if (array.Rank != 1)
                    throw new ArgumentException("Only single dimensional arrays are supported for the requested action.", nameof(array));
                if (array.GetLowerBound(0) != 0)
                    throw new ArgumentException();
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (array.Length - index < Count)
                    throw new ArgumentOutOfRangeException("Not enough space is available in the destination array.", nameof(index));

#if NETFRAMEWORK || NETSTANDARD
                if (Node.IsSealedManagedReference && _root is LeafNode referenceLeaf)
                {
                    referenceLeaf.CopyShortReferences(array, index);
                    return;
                }
#endif

                Node.CopyToArray(in _root, array, index);
            }

            internal void CopyToCheckedArray(int index, T[] array, int arrayIndex, int count)
            {
                Node root = _root;
                int copied = 0;
                if (root.IsFrozen)
                {
                    // A cast callback can edit the builder. While it retains this frozen root,
                    // the located leaf still supplies the next item.
                    while (copied < count && ReferenceEquals(root, _root))
                    {
                        (LeafNode leaf, int offset) = root.GetLeafNode(index + copied);
                        int end = offset + Math.Min(count - copied, leaf.Count - offset);
                        do
                        {
                            array[arrayIndex + copied] = leaf.GetItemReference(offset++);
                            copied++;
                        }
                        while (offset < end && ReferenceEquals(root, _root));
                    }
                }

                for (; copied < count; copied++)
                    array[arrayIndex + copied] = this[index + copied];
            }

            internal void TrimExcess()
            {
                SetRoot(Node.TrimExcess(_root));
                _version++;
            }

            internal void Validate(ValidationRules validationRules)
            {
                Debug.Assert(_root != null, $"Assertion failed: {nameof(_root)} != null");
                if (_root.FirstChild != null)
                {
                    Debug.Assert(((IndexNode)_root).NodeCount > 1, $"Assertion failed: ((IndexNode)_root).NodeCount > 1");
                }

                _root.Validate(validationRules, null);
            }

            private sealed class SortScope
            {
                internal SortScope(TreeSpan span, SortScope? parent)
                {
                    Span = span;
                    Parent = parent;
                }

                internal TreeSpan Span { get; }

                internal SortScope? Parent { get; }

                internal bool IsInvalidated { get; set; }
            }
        }
    }
}
