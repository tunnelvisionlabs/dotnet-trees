// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;

    [CollectionBuilder(typeof(ImmutableTreeList), nameof(ImmutableTreeList.Create))]
    public sealed partial class ImmutableTreeList<T> : IImmutableList<T>, IReadOnlyList<T>, IList<T>, IList
    {
        public static readonly ImmutableTreeList<T> Empty = new ImmutableTreeList<T>(Node.Empty);
        private readonly Node _root;

        private ImmutableTreeList(Node root)
        {
            Debug.Assert(root != null, $"Assertion failed: {nameof(root)} != null");
            Debug.Assert(root.IsFrozen, $"Assertion failed: {nameof(root)}.{nameof(root.IsFrozen)}");
            _root = root;
        }

        public int Count => _root.Count;

        public bool IsEmpty => Count == 0;

        bool ICollection<T>.IsReadOnly => true;

        bool IList.IsFixedSize => true;

        bool IList.IsReadOnly => true;

        bool ICollection.IsSynchronized => true;

        object ICollection.SyncRoot => this;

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
        }

        T IList<T>.this[int index]
        {
            get => this[index];
            set => throw new NotSupportedException();
        }

        object? IList.this[int index]
        {
            get => this[index];
            set => throw new NotSupportedException();
        }

        /// <summary>Gets a read-only reference to the element at the specified index.</summary>
        /// <param name="index">The zero-based index of the element.</param>
        /// <returns>A read-only reference to the element in this snapshot.</returns>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is negative or greater than or equal to <see cref="Count"/>.
        /// </exception>
        public ref readonly T ItemRef(int index) => ref _root.ItemRef(index);

        public ImmutableTreeList<T> Add(T value)
        {
            Node root = Node.Add(_root, value, freeze: true);
            return new ImmutableTreeList<T>(root);
        }

        /// <summary>
        /// Adds the elements of the specified collection to the end of the immutable list.
        /// </summary>
        /// <param name="items">The collection of elements to add.</param>
        /// <returns>
        /// An immutable list containing the elements of this list followed by those of <paramref name="items"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        /// <exception cref="OverflowException">The resulting number of elements exceeds <see cref="int.MaxValue"/>.</exception>
        /// <remarks>
        /// This list remains unchanged. If <paramref name="items"/> is an <see cref="ImmutableTreeList{T}"/>,
        /// the result can share subtrees with both lists. Adding an empty tree list returns this instance.
        /// Adding a tree list to an empty list returns the source list.
        /// </remarks>
        public ImmutableTreeList<T> AddRange(IEnumerable<T> items) => InsertRange(_root.Count, items);

        public int BinarySearch(T item) => BinarySearch(0, Count, item, comparer: null);

        public int BinarySearch(T item, IComparer<T>? comparer) => BinarySearch(0, Count, item, comparer);

        public int BinarySearch(int index, int count, T item, IComparer<T>? comparer)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (index > Count - count)
                throw new ArgumentException();

            return _root.BinarySearch(new TreeSpan(index, count), item, comparer ?? Comparer<T>.Default, builder: null);
        }

        public ImmutableTreeList<T> Clear() => Empty;

        public bool Contains(T value) => IndexOf(value) >= 0;

        /// <summary>Converts each element of this list to the specified type.</summary>
        /// <typeparam name="TOutput">The type of the converted elements.</typeparam>
        /// <param name="converter">The function to apply once to each element, starting at index zero.</param>
        /// <returns>An immutable list of the converted elements in their original order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="converter"/> is <see langword="null"/>.</exception>
        /// <remarks>If the converter throws, conversion stops and the exception propagates.</remarks>
        public ImmutableTreeList<TOutput> ConvertAll<TOutput>(Func<T, TOutput> converter)
        {
            ArgumentNullException.ThrowIfNull(converter);
            return new ImmutableTreeList<TOutput>(_root.ConvertAll(converter, builder: null));
        }

        public void CopyTo(T[] array) => CopyTo(0, array, 0, Count);

        public void CopyTo(T[] array, int arrayIndex) => CopyTo(0, array, arrayIndex, Count);

        /// <summary>
        /// Copies a range of elements from the list to a one-dimensional array, starting at
        /// the specified array index.
        /// </summary>
        /// <param name="index">The zero-based index of the first element to copy.</param>
        /// <param name="array">The destination array.</param>
        /// <param name="arrayIndex">The zero-based index in <paramref name="array"/> at which copying begins.</param>
        /// <param name="count">The number of elements to copy.</param>
        /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/>, <paramref name="arrayIndex"/>, or <paramref name="count"/> is negative,
        /// or the specified range extends beyond the end of the list or the destination array.
        /// </exception>
        /// <exception cref="ArrayTypeMismatchException">
        /// An element is incompatible with the runtime element type of <paramref name="array"/>.
        /// </exception>
        /// <remarks>
        /// If an element cannot be stored in the array, the elements already copied remain in place.
        /// </remarks>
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

            Node.CopyTypedRange(_root, index, array, arrayIndex, count, builder: null);
        }

        public bool Exists(Predicate<T> match) => FindIndex(match) >= 0;

        [return: MaybeNull]
        public T Find(Predicate<T> match)
        {
            ArgumentNullException.ThrowIfNull(match);

            LeafNode? firstLeaf = _root.FirstLeaf;
            if (firstLeaf is null)
                return default;

            int index = firstLeaf.FindIndex(firstLeaf.Span, match, builder: null);
            if (index >= 0)
                return firstLeaf.GetItemReference(index);

            int firstCount = firstLeaf.Count;
            if (firstCount == Count)
                return default;

            index = _root.FindIndex(TreeSpan.FromBounds(firstCount, Count), match, builder: null);
            return index >= 0 ? _root[index] : default;
        }

        /// <summary>Retrieves all elements of this list that satisfy a predicate.</summary>
        /// <param name="match">The predicate to apply once to each element, starting at index zero.</param>
        /// <returns>
        /// An immutable list of the matching elements in their original order, or an empty list if none match.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
        /// <remarks>If the predicate throws, the search stops and the exception propagates.</remarks>
        public ImmutableTreeList<T> FindAll(Predicate<T> match)
        {
            ArgumentNullException.ThrowIfNull(match);

            return Filter(_root, match, builder: null);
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

            return _root.FindIndex(new TreeSpan(startIndex, count), match, builder: null);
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

            return _root.FindLastIndex(TreeSpan.FromReverseSpan(startIndex, count), match, builder: null);
        }

        public void ForEach(Action<T> action)
        {
            ArgumentNullException.ThrowIfNull(action);

            foreach (T item in this)
            {
                action(item);
            }
        }

        public Enumerator GetEnumerator() => new Enumerator(this);

        public ImmutableTreeList<T> GetRange(int index, int count)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (index > Count - count)
                throw new ArgumentException();

            Node root = Node.Slice(_root, index, count);
            if (root == _root)
                return this;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
        }

        public int IndexOf(T value) => IndexOf(value, 0, Count, equalityComparer: null);

        public int IndexOf(T item, int index, int count, IEqualityComparer<T>? equalityComparer)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (index > Count - count)
                throw new ArgumentOutOfRangeException();

            var span = new TreeSpan(index, count);
            Node root = _root;
            if (index != 0)
            {
                // A bounded range inside the first child already uses that child's coordinates.
                while (root.FirstChild is Node child && span.EndExclusive <= child.Count)
                    root = child;
            }

            return root.IndexOf(item, span, equalityComparer ?? EqualityComparer<T>.Default, builder: null);
        }

        public ImmutableTreeList<T> Insert(int index, T item)
        {
            Node root = Node.Insert(_root, index, item, freeze: true);
            return new ImmutableTreeList<T>(root);
        }

        /// <summary>
        /// Inserts the elements of the specified collection into the immutable list at the specified index.
        /// </summary>
        /// <param name="index">The zero-based index at which to insert the elements.</param>
        /// <param name="items">The collection of elements to insert.</param>
        /// <returns>An immutable list with the elements of <paramref name="items"/> inserted in their original order.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is less than zero or greater than <see cref="Count"/>.
        /// </exception>
        /// <exception cref="OverflowException">The resulting number of elements exceeds <see cref="int.MaxValue"/>.</exception>
        /// <remarks>
        /// If <paramref name="index"/> equals <see cref="Count"/>, the elements are added to the end of the list.
        /// This list remains unchanged. If <paramref name="items"/> is an <see cref="ImmutableTreeList{T}"/>,
        /// the result can share subtrees with both lists. Inserting an empty tree list returns this instance.
        /// Inserting a tree list into an empty list returns the source list.
        /// </remarks>
        public ImmutableTreeList<T> InsertRange(int index, IEnumerable<T> items)
        {
            Node root = Node.InsertRange(_root, index, items);
            if (root == _root)
                return this;

            if (_root == Node.Empty && items is ImmutableTreeList<T> list)
                return list;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
        }

        public int LastIndexOf(T item, int index, int count, IEqualityComparer<T>? equalityComparer)
        {
            if (Count == 0)
            {
                // index and count are not validated for empty lists. This strange behavior matches the behavior for
                // List<T>.
                return -1;
            }

            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));

            if (count < 0 || index - count + 1 < 0)
                throw new ArgumentOutOfRangeException(nameof(count));

            return _root.LastIndexOf(item, TreeSpan.FromReverseSpan(index, count), equalityComparer ?? EqualityComparer<T>.Default, builder: null);
        }

        public ImmutableTreeList<T> Remove(T value) => Remove(value, equalityComparer: null);

        public ImmutableTreeList<T> Remove(T value, IEqualityComparer<T>? equalityComparer)
        {
            int index = IndexOf(value, 0, Count, equalityComparer);
            if (index >= 0)
                return RemoveAt(index);

            return this;
        }

        /// <summary>Removes all elements that satisfy the specified predicate.</summary>
        /// <param name="match">The predicate to apply once to each element, starting at index zero.</param>
        /// <returns>
        /// An immutable list containing the remaining elements in their original order, or the current
        /// list if no elements match.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
        public ImmutableTreeList<T> RemoveAll(Predicate<T> match)
        {
            ArgumentNullException.ThrowIfNull(match);

            var root = Node.RemoveAll(_root, match, builder: null);
            if (root == _root)
                return this;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
        }

        public ImmutableTreeList<T> RemoveAt(int index)
        {
            var root = Node.RemoveAt(_root, index, freeze: true);
            return new ImmutableTreeList<T>(root);
        }

        public ImmutableTreeList<T> RemoveRange(IEnumerable<T> items) => RemoveRange(items, equalityComparer: null);

        public ImmutableTreeList<T> RemoveRange(IEnumerable<T> items, IEqualityComparer<T>? equalityComparer)
        {
            ArgumentNullException.ThrowIfNull(items);

            IEqualityComparer<T> comparer = equalityComparer ?? EqualityComparer<T>.Default;
            Node root = _root;
            foreach (T item in items)
            {
                int index = root.IndexOf(item, root.Span, comparer, builder: null);
                if (index >= 0)
                    root = Node.RemoveAt(root, index);
            }

            if (root == _root)
                return this;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
        }

        public ImmutableTreeList<T> RemoveRange(int index, int count)
        {
            var root = Node.RemoveRange(_root, index, count);
            if (root == _root)
                return this;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
        }

        public ImmutableTreeList<T> Replace(T oldValue, T newValue) => Replace(oldValue, newValue, equalityComparer: null);

        public ImmutableTreeList<T> Replace(T oldValue, T newValue, IEqualityComparer<T>? equalityComparer)
        {
            int index = IndexOf(oldValue, 0, Count, equalityComparer);
            if (index < 0)
                throw new ArgumentException("Cannot find the old value", nameof(oldValue));

            return SetItem(index, newValue);
        }

        public ImmutableTreeList<T> Reverse() => Reverse(0, Count);

        public ImmutableTreeList<T> Reverse(int index, int count)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (index > Count - count)
                throw new ArgumentException();

            Node root = _root.Reverse(new TreeSpan(index, count));
            if (root == _root)
                return this;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
        }

        public ImmutableTreeList<T> SetItem(int index, T value)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (index >= Count)
                throw new ArgumentOutOfRangeException($"{nameof(index)} must be less than {nameof(Count)}", nameof(index));

#if NETFRAMEWORK
            Node root = _root.SetItemAndFreeze(index, value);
#else
            Node root = _root.SetItem(index, value, freeze: true);
#endif

            // Optimized handling for root nodes isn't implemented because SetItem currently creates a new root even if
            // the value didn't change.
            Debug.Assert(root != _root, "Assertion failed: ");

            return new ImmutableTreeList<T>(root);
        }

        public ImmutableTreeList<T> Sort() => Sort(0, Count, comparer: null);

        public ImmutableTreeList<T> Sort(IComparer<T>? comparer) => Sort(0, Count, comparer);

        public ImmutableTreeList<T> Sort(Comparison<T> comparison)
        {
            ArgumentNullException.ThrowIfNull(comparison);

            return Sort(0, Count, new ComparisonComparer<T>(comparison));
        }

        public ImmutableTreeList<T> Sort(int index, int count, IComparer<T>? comparer)
        {
            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (count < 0)
                throw new ArgumentOutOfRangeException(nameof(count));
            if (index > Count - count)
                throw new ArgumentException();

            Node root = _root.SortRange(new TreeSpan(index, count), comparer ?? Comparer<T>.Default);
            if (root == _root)
                return this;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
        }

        public Builder ToBuilder() => new Builder(this);

        /// <summary>Compacts the tree to reduce unused storage.</summary>
        /// <returns>
        /// An immutable list with the same elements in the same order, or this instance if
        /// the tree is already packed.
        /// </returns>
        /// <remarks>
        /// Other snapshots retain their original nodes. Keeping those snapshots alive can
        /// offset the storage savings from trimming this list.
        /// </remarks>
        public ImmutableTreeList<T> TrimExcess()
        {
            Node root = Node.TrimExcess(_root);
            if (root == _root)
                return this;

            root.Freeze();
            return new ImmutableTreeList<T>(root);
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

        IImmutableList<T> IImmutableList<T>.Clear() => Clear();

        IImmutableList<T> IImmutableList<T>.Add(T value) => Add(value);

        IImmutableList<T> IImmutableList<T>.AddRange(IEnumerable<T> items) => AddRange(items);

        IImmutableList<T> IImmutableList<T>.Insert(int index, T element) => Insert(index, element);

        IImmutableList<T> IImmutableList<T>.InsertRange(int index, IEnumerable<T> items) => InsertRange(index, items);

        IImmutableList<T> IImmutableList<T>.Remove(T value, IEqualityComparer<T> equalityComparer) => Remove(value, equalityComparer);

        IImmutableList<T> IImmutableList<T>.RemoveAll(Predicate<T> match) => RemoveAll(match);

        IImmutableList<T> IImmutableList<T>.RemoveRange(IEnumerable<T> items, IEqualityComparer<T> equalityComparer) => RemoveRange(items, equalityComparer);

        IImmutableList<T> IImmutableList<T>.RemoveRange(int index, int count) => RemoveRange(index, count);

        IImmutableList<T> IImmutableList<T>.RemoveAt(int index) => RemoveAt(index);

        IImmutableList<T> IImmutableList<T>.SetItem(int index, T value) => SetItem(index, value);

        IImmutableList<T> IImmutableList<T>.Replace(T oldValue, T newValue, IEqualityComparer<T> equalityComparer) => Replace(oldValue, newValue, equalityComparer);

        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        void IList<T>.Insert(int index, T item) => throw new NotSupportedException();

        void IList<T>.RemoveAt(int index) => throw new NotSupportedException();

        void ICollection<T>.Add(T item) => throw new NotSupportedException();

        void ICollection<T>.Clear() => throw new NotSupportedException();

        bool ICollection<T>.Remove(T item) => throw new NotSupportedException();

        int IList.Add(object? value) => throw new NotSupportedException();

        void IList.Clear() => throw new NotSupportedException();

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

        void IList.Insert(int index, object? value) => throw new NotSupportedException();

        void IList.Remove(object? value) => throw new NotSupportedException();

        void IList.RemoveAt(int index) => throw new NotSupportedException();

        /// <summary>
        /// Copies all elements of the list to a one-dimensional array, starting at the specified array index.
        /// </summary>
        /// <param name="array">The zero-based destination array.</param>
        /// <param name="index">The zero-based index in <paramref name="array"/> at which copying begins.</param>
        /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="array"/> has more than one dimension or a nonzero lower bound.
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="index"/> is negative or greater than the length of <paramref name="array"/>,
        /// or the remaining space in <paramref name="array"/> is too small to hold all elements of the list.
        /// </exception>
        /// <exception cref="InvalidCastException">
        /// An element cannot be cast to the element type of <paramref name="array"/>.
        /// </exception>
        /// <remarks>
        /// The copy uses the conversion rules of <c>Array.SetValue</c>.
        /// If a conversion fails, the elements already copied remain in the array.
        /// </remarks>
        void ICollection.CopyTo(Array array, int index)
        {
            ArgumentNullException.ThrowIfNull(array);
            if (array.Rank != 1)
                throw new ArgumentException("Only single dimensional arrays are supported for the requested action.", nameof(array));
            if (array.GetLowerBound(0) != 0)
                throw new ArgumentException();
            if (index < 0 || index > array.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (array.Length - index < Count)
                throw new ArgumentOutOfRangeException("Not enough space is available in the destination array.", nameof(index));

            Node.CopyToArray(_root, array, index, builder: null);
        }

        internal void Validate(ValidationRules validationRules)
        {
            Debug.Assert(_root != null, $"Assertion failed: {nameof(_root)} != null");
            Debug.Assert(_root.IsFrozen, $"Assertion failed: {nameof(_root)}.{nameof(_root.IsFrozen)}");
            if (_root.FirstChild != null)
            {
                Debug.Assert(((IndexNode)_root).NodeCount > 1, $"Assertion failed: ((IndexNode)_root).NodeCount > 1");
            }

            _root.Validate(validationRules, null);
        }
    }
}
