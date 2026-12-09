// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Diagnostics.CodeAnalysis;
    using System.Linq;

    public partial class ImmutableTreeList<T>
    {
        public sealed class Builder : IList<T>, IReadOnlyList<T>, IList
        {
            private ImmutableTreeList<T> _immutableList;
            private Node _root;
            private int _version;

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

                    _root = _root.SetItem(index, value);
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
                _root = Node.Add(_root, item);
                _version++;
            }

            /// <summary>
            /// Adds the elements of the specified collection to the end of the builder.
            /// </summary>
            /// <param name="items">The collection of elements to add.</param>
            /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">
            /// The builder was modified while enumerating <paramref name="items"/>.
            /// </exception>
            /// <exception cref="OverflowException">
            /// The number of elements in <paramref name="items"/> plus the builder's initial
            /// <see cref="Count"/> exceeds <see cref="int.MaxValue"/>.
            /// </exception>
            /// <remarks>
            /// This method uses the builder's initial count to determine how many elements it can accept.
            /// If <paramref name="items"/> exceeds this limit, enumeration stops and the method throws
            /// <see cref="OverflowException"/>, even if a callback removed elements from the builder.
            /// <para>
            /// This method checks for changes to the builder only after enumeration and disposal both
            /// succeed. If a callback modified the builder, the method throws <see cref="InvalidOperationException"/>
            /// without appending the source elements. If enumeration or disposal throws, the original
            /// exception propagates. The builder retains any changes made by callbacks in all cases.
            /// </para>
            /// <para>
            /// Adding the builder to itself appends a snapshot of its contents. A successful call
            /// invalidates existing enumerators even when <paramref name="items"/> is empty.
            /// </para>
            /// </remarks>
            public void AddRange(IEnumerable<T> items) => InsertRange(Count, items);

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

                return _root.BinarySearch(new TreeSpan(index, count), item, comparer ?? Comparer<T>.Default);
            }

            public void Clear()
            {
                if (Count != 0)
                {
                    _root = Node.Empty;
                    _version++;
                }
            }

            public bool Contains(T item) => IndexOf(item) >= 0;

            public ImmutableTreeList<TOutput> ConvertAll<TOutput>(Func<T, TOutput> converter)
            {
                ImmutableTreeList<TOutput>.Node newRoot = _root.ConvertAll(converter);
                newRoot.Freeze();
                return new ImmutableTreeList<TOutput>(newRoot);
            }

            /// <summary>Copies all elements of the builder to the beginning of a one-dimensional array.</summary>
            /// <param name="array">The destination array.</param>
            /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The length of <paramref name="array"/> is less than <see cref="Count"/>.
            /// </exception>
            /// <exception cref="ArrayTypeMismatchException">
            /// An element is incompatible with the runtime element type of <paramref name="array"/>.
            /// </exception>
            /// <exception cref="InvalidOperationException">
            /// A cast callback modified the builder during the copy.
            /// </exception>
            /// <remarks>
            /// An array store can invoke a cast callback. If the callback modifies the builder,
            /// the copy throws <see cref="InvalidOperationException"/> immediately after the store
            /// succeeds, even for the last element. If the callback or store throws, its exception
            /// propagates instead. The builder retains changes made by the callback, and the array
            /// retains the elements already copied.
            /// </remarks>
            public void CopyTo(T[] array) => CopyTo(0, array, 0, Count);

            /// <summary>
            /// Copies all elements of the builder to a one-dimensional array, starting at the specified array index.
            /// </summary>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index in <paramref name="array"/> at which copying begins.</param>
            /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="arrayIndex"/> is negative or greater than the length of <paramref name="array"/>,
            /// or the remaining space in <paramref name="array"/> is too small to hold all elements of the builder.
            /// </exception>
            /// <exception cref="ArrayTypeMismatchException">
            /// An element is incompatible with the runtime element type of <paramref name="array"/>.
            /// </exception>
            /// <exception cref="InvalidOperationException">
            /// A cast callback modified the builder during the copy.
            /// </exception>
            /// <remarks>
            /// An array store can invoke a cast callback. If the callback modifies the builder,
            /// the copy throws <see cref="InvalidOperationException"/> immediately after the store
            /// succeeds, even for the last element. If the callback or store throws, its exception
            /// propagates instead. The builder retains changes made by the callback, and the array
            /// retains the elements already copied.
            /// </remarks>
            public void CopyTo(T[] array, int arrayIndex) => CopyTo(0, array, arrayIndex, Count);

            /// <summary>
            /// Copies a range of elements from the builder to a one-dimensional array, starting at
            /// the specified array index.
            /// </summary>
            /// <param name="index">The zero-based index of the first element to copy.</param>
            /// <param name="array">The destination array.</param>
            /// <param name="arrayIndex">The zero-based index in <paramref name="array"/> at which copying begins.</param>
            /// <param name="count">The number of elements to copy.</param>
            /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/>, <paramref name="arrayIndex"/>, or <paramref name="count"/> is negative,
            /// or the specified range extends beyond the end of the builder or the destination array.
            /// </exception>
            /// <exception cref="ArrayTypeMismatchException">
            /// An element is incompatible with the runtime element type of <paramref name="array"/>.
            /// </exception>
            /// <exception cref="InvalidOperationException">
            /// A cast callback modified the builder during the copy.
            /// </exception>
            /// <remarks>
            /// An array store can invoke a cast callback. If the callback modifies the builder,
            /// the copy throws <see cref="InvalidOperationException"/> immediately after the store
            /// succeeds, even for the last element. If the callback or store throws, its exception
            /// propagates instead. The builder retains changes made by the callback, and the array
            /// retains the elements already copied.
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

                return ImmutableTreeList.CreateRange(this.Where(i => match(i)));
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
                _root = Node.Insert(_root, index, item);
                _version++;
            }

            /// <summary>
            /// Inserts the elements of the specified collection into the builder at the specified index.
            /// </summary>
            /// <param name="index">The zero-based index at which to insert the elements.</param>
            /// <param name="items">The collection of elements to insert.</param>
            /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is less than zero or greater than <see cref="Count"/>.
            /// </exception>
            /// <exception cref="InvalidOperationException">
            /// The builder was modified while enumerating <paramref name="items"/>.
            /// </exception>
            /// <exception cref="OverflowException">
            /// The number of elements in <paramref name="items"/> plus the builder's initial
            /// <see cref="Count"/> exceeds <see cref="int.MaxValue"/>.
            /// </exception>
            /// <remarks>
            /// This method uses the builder's initial count to determine how many elements it can accept.
            /// If <paramref name="items"/> exceeds this limit, enumeration stops and the method throws
            /// <see cref="OverflowException"/>, even if a callback removed elements from the builder.
            /// <para>
            /// This method checks for changes to the builder only after enumeration and disposal both
            /// succeed. If a callback modified the builder, the method throws <see cref="InvalidOperationException"/>
            /// without inserting the source elements. If enumeration or disposal throws, the original
            /// exception propagates. The builder retains any changes made by callbacks in all cases.
            /// </para>
            /// <para>
            /// If <paramref name="index"/> equals <see cref="Count"/>, the elements are added
            /// to the end of the builder. A successful call invalidates existing enumerators even when
            /// <paramref name="items"/> is empty.
            /// </para>
            /// </remarks>
            public void InsertRange(int index, IEnumerable<T> items)
            {
                _root = Node.InsertRange(_root, index, items, this);
                _version++;
            }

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

            public int RemoveAll(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                int previousCount = Count;
                _root = Node.RemoveAll(_root, match);
                _version++;
                return previousCount - Count;
            }

            public void RemoveAt(int index)
            {
                _root = Node.RemoveAt(_root, index);
                _version++;
            }

            internal void RemoveRange(int index, int count)
            {
                _root = Node.RemoveRange(_root, index, count);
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
                    _root = _root.Reverse(new TreeSpan(index, count));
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

                _root = _root.Sort(new TreeSpan(index, count), comparer ?? Comparer<T>.Default);
                _version++;
            }

            public ImmutableTreeList<T> ToImmutable()
            {
                Node root = _root;
                root.Freeze();
                if (root == _immutableList._root)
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

            /// <summary>
            /// Copies all elements of the builder to a one-dimensional array, starting at the specified array index.
            /// </summary>
            /// <param name="array">The zero-based destination array.</param>
            /// <param name="index">The zero-based index in <paramref name="array"/> at which copying begins.</param>
            /// <exception cref="ArgumentNullException"><paramref name="array"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentException">
            /// <paramref name="array"/> has more than one dimension or a nonzero lower bound.
            /// </exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is negative or greater than the length of <paramref name="array"/>,
            /// or the remaining space in <paramref name="array"/> is too small to hold all elements of the builder.
            /// </exception>
            /// <exception cref="InvalidCastException">
            /// An element cannot be cast to the element type of <paramref name="array"/>.
            /// </exception>
            /// <exception cref="InvalidOperationException">
            /// A cast callback modified the builder during the copy.
            /// </exception>
            /// <remarks>
            /// The copy uses the conversion rules of <c>Array.SetValue</c>.
            /// An array store can invoke a cast callback. If the callback modifies the builder,
            /// the copy throws <see cref="InvalidOperationException"/> immediately after the store
            /// succeeds, even for the last element. If the callback or store throws, its exception
            /// propagates instead. The builder retains changes made by the callback, and the array
            /// retains the elements already copied.
            /// </remarks>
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

                Node.CopyToArray(_root, array, index, builder: this);
            }

            /// <summary>Checks whether an array store modified the builder.</summary>
            /// <param name="version">The builder's version before the store.</param>
            /// <exception cref="InvalidOperationException">The builder's version has changed.</exception>
            internal void ThrowIfModifiedDuringCopy(int version)
            {
                if (_version != version)
                    throw new InvalidOperationException("The builder was modified while copying to an array.");
            }

            internal void TrimExcess()
            {
                _root = Node.TrimExcess(_root);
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
        }
    }
}
