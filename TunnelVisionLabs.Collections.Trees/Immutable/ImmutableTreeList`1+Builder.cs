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
            /// <summary>
            /// The cached snapshot, or <see langword="null"/> when <see cref="RemoveAll"/> left a shared
            /// subtree that the builder should continue to process incrementally.
            /// </summary>
            /// <remarks>
            /// A shared subtree is frozen for its other owners. Until the builder publishes a snapshot
            /// or replaces the root, it still applies each removal as the predicate returns.
            /// <see cref="ToImmutable"/> checks the root before reusing a cached snapshot, so
            /// <see cref="Empty"/> can stand in for a discarded snapshot.
            /// </remarks>
            private ImmutableTreeList<T>? _immutableList;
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

                    SetRoot(_root.SetItem(index, value));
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

            /// <summary>Gets a read-only reference to the element at the specified index.</summary>
            /// <param name="index">The zero-based index of the element.</param>
            /// <returns>A read-only reference to the element in the builder.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is negative or greater than or equal to <see cref="Count"/>.
            /// </exception>
            /// <remarks>
            /// Acquire a new reference after modifying the builder. An edit can overwrite the
            /// referenced slot or move the element to a different slot.
            /// </remarks>
            public ref readonly T ItemRef(int index) => ref _root.ItemRef(index);

            public void Add(T item)
            {
                SetRoot(Node.Add(_root, item));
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

            /// <summary>Searches the entire sorted builder for a value using the default comparer.</summary>
            /// <param name="item">The value to locate.</param>
            /// <returns>
            /// The zero-based index of a matching element, or the bitwise complement of the index
            /// at which <paramref name="item"/> could be inserted to preserve the sort order.
            /// </returns>
            /// <exception cref="InvalidOperationException">
            /// A comparison modified the builder, or a comparison at a child boundary threw an exception.
            /// </exception>
            /// <remarks>
            /// If a comparison modifies the builder, the search throws <see cref="InvalidOperationException"/>
            /// as soon as the comparison returns, even if it found a match. The builder retains
            /// any changes made by the comparison.
            /// <para>
            /// Exceptions from comparisons within a leaf propagate directly. If a comparison throws
            /// while selecting a child node, the search wraps the original exception in an
            /// <see cref="InvalidOperationException"/>.
            /// </para>
            /// </remarks>
            /// <seealso cref="BinarySearch(int, int, T, IComparer{T})"/>
            public int BinarySearch(T item) => BinarySearch(0, Count, item, comparer: null);

            /// <summary>Searches the entire sorted builder for a value using the specified comparer.</summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="comparer">
            /// The comparer that defines the sort order, or <see langword="null"/> to use <see cref="Comparer{T}.Default"/>.
            /// </param>
            /// <returns>
            /// The zero-based index of a matching element, or the bitwise complement of the index
            /// at which <paramref name="item"/> could be inserted to preserve the sort order.
            /// </returns>
            /// <exception cref="InvalidOperationException">
            /// A comparison modified the builder, or a comparison at a child boundary threw an exception.
            /// </exception>
            /// <remarks>
            /// If a comparison modifies the builder, the search throws <see cref="InvalidOperationException"/>
            /// as soon as the comparison returns, even if it found a match. The builder retains
            /// any changes made by the comparison.
            /// <para>
            /// Exceptions from comparisons within a leaf propagate directly. If a comparison throws
            /// while selecting a child node, the search wraps the original exception in an
            /// <see cref="InvalidOperationException"/>.
            /// </para>
            /// </remarks>
            /// <seealso cref="BinarySearch(int, int, T, IComparer{T})"/>
            public int BinarySearch(T item, IComparer<T>? comparer) => BinarySearch(0, Count, item, comparer);

            /// <summary>Searches a sorted range of the builder for a value using the specified comparer.</summary>
            /// <param name="index">The zero-based starting index of the range to search.</param>
            /// <param name="count">The number of elements in the range.</param>
            /// <param name="item">The value to locate.</param>
            /// <param name="comparer">
            /// The comparer that defines the sort order of the range, or <see langword="null"/>
            /// to use <see cref="Comparer{T}.Default"/>.
            /// </param>
            /// <returns>
            /// The zero-based index in the builder of a matching element in the range, or the
            /// bitwise complement of the index at which <paramref name="item"/> could be inserted
            /// to preserve the sort order of the range. For an empty range, the insertion index
            /// is <paramref name="index"/>.
            /// </returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> or <paramref name="count"/> is negative.
            /// </exception>
            /// <exception cref="ArgumentException">The range extends beyond the builder.</exception>
            /// <exception cref="InvalidOperationException">
            /// A comparison modified the builder, or a comparison at a child boundary threw an exception.
            /// </exception>
            /// <remarks>
            /// If a comparison modifies the builder, the search throws <see cref="InvalidOperationException"/>
            /// as soon as the comparison returns, even if it found a match. The builder retains
            /// any changes made by the comparison.
            /// <para>
            /// Exceptions from comparisons within a leaf propagate directly. If a comparison throws
            /// while selecting a child node, the search wraps the original exception in an
            /// <see cref="InvalidOperationException"/>.
            /// </para>
            /// </remarks>
            public int BinarySearch(int index, int count, T item, IComparer<T>? comparer)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > Count - count)
                    throw new ArgumentException();

                return _root.BinarySearch(new TreeSpan(index, count), item, comparer ?? Comparer<T>.Default, builder: this);
            }

            public void Clear()
            {
                if (Count != 0)
                {
                    SetRoot(Node.Empty);
                    _version++;
                }
            }

            /// <summary>Determines whether the builder contains the specified value.</summary>
            /// <param name="item">The value to locate.</param>
            /// <returns>
            /// <see langword="true"/> if the default equality comparer finds a match for <paramref name="item"/>,
            /// or <see langword="false"/> otherwise.
            /// </returns>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            public bool Contains(T item) => IndexOf(item) >= 0;

            /// <summary>Converts each element of the builder to the specified type.</summary>
            /// <typeparam name="TOutput">The type of the converted elements.</typeparam>
            /// <param name="converter">The function to apply once to each element, starting at index zero.</param>
            /// <returns>An immutable list of the converted elements in their original order.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="converter"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The converter modified the builder.</exception>
            /// <remarks>
            /// The conversion checks for changes to the builder immediately after each call to
            /// the converter, including the last. If the converter throws, its exception propagates.
            /// The builder retains any changes made by the converter.
            /// </remarks>
            public ImmutableTreeList<TOutput> ConvertAll<TOutput>(Func<T, TOutput> converter)
            {
                ArgumentNullException.ThrowIfNull(converter);

                return new ImmutableTreeList<TOutput>(_root.ConvertAll(converter, builder: this));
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

            /// <summary>Determines whether any element of the builder satisfies a predicate.</summary>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>
            /// <see langword="true"/> if at least one element satisfies <paramref name="match"/>, or
            /// <see langword="false"/> otherwise.
            /// </returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            public bool Exists(Predicate<T> match) => FindIndex(match) >= 0;

            /// <summary>Finds the first element of the builder that satisfies a predicate.</summary>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>
            /// The first matching element, or the default value of <typeparamref name="T"/> if no element matches.
            /// </returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            /// <remarks>
            /// The search checks for changes immediately after each predicate call, even when it
            /// finds a match. If the predicate throws, that exception propagates. The builder
            /// retains any changes made by the predicate.
            /// </remarks>
            [return: MaybeNull]
            public T Find(Predicate<T> match)
            {
                int index = FindIndex(match);
                return index < 0 ? default : this[index];
            }

            /// <summary>Retrieves all elements of the builder that satisfy a predicate.</summary>
            /// <param name="match">The predicate to apply once to each element, starting at index zero.</param>
            /// <returns>
            /// An immutable list of the matching elements in their original order, or an empty list if none match.
            /// </returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            /// <remarks>
            /// The search checks for changes to the builder immediately after each call to
            /// the predicate, including the last. If the predicate throws, its exception propagates.
            /// The builder retains any changes made by the predicate.
            /// </remarks>
            public ImmutableTreeList<T> FindAll(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                return Filter(_root, match, builder: this);
            }

            /// <summary>Searches the builder for the first element that satisfies a predicate.</summary>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>The zero-based index of the first match, or -1 if no element matches.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            public int FindIndex(Predicate<T> match) => FindIndex(0, Count, match);

            /// <summary>
            /// Searches forward from the specified index to the end of the builder for the first
            /// element that satisfies a predicate.
            /// </summary>
            /// <param name="startIndex">The zero-based starting index of the search. It can equal <see cref="Count"/>.</param>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>The zero-based index of the first match in the range, or -1 if no element matches.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="startIndex"/> is negative or greater than <see cref="Count"/>.
            /// </exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            public int FindIndex(int startIndex, Predicate<T> match) => FindIndex(startIndex, Count - startIndex, match);

            /// <summary>
            /// Searches forward through the specified range for the first element
            /// that satisfies a predicate.
            /// </summary>
            /// <param name="startIndex">
            /// The zero-based starting index of the search. Use <see cref="Count"/> only for an empty range.
            /// </param>
            /// <param name="count">The number of elements in the range.</param>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>The zero-based index of the first match in the range, or -1 if no element matches.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="startIndex"/> or <paramref name="count"/> is negative, or the range extends past the
            /// end of the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            /// <remarks>
            /// The search checks for changes immediately after each predicate call, even when it
            /// finds a match. If the predicate throws, that exception propagates. The builder
            /// retains any changes made by the predicate.
            /// </remarks>
            public int FindIndex(int startIndex, int count, Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);
                if (startIndex < 0)
                    throw new ArgumentOutOfRangeException(nameof(startIndex));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (startIndex > Count - count)
                    throw new ArgumentOutOfRangeException();

                return _root.FindIndex(new TreeSpan(startIndex, count), match, builder: this);
            }

            /// <summary>Finds the last element of the builder that satisfies a predicate.</summary>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>
            /// The last matching element, or the default value of <typeparamref name="T"/> if no element matches.
            /// </returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            /// <remarks>
            /// The search checks for changes immediately after each predicate call, even when it
            /// finds a match. If the predicate throws, that exception propagates. The builder
            /// retains any changes made by the predicate.
            /// </remarks>
            [return: MaybeNull]
            public T FindLast(Predicate<T> match)
            {
                int index = FindLastIndex(match);
                return index < 0 ? default : this[index];
            }

            /// <summary>Searches the builder for the last element that satisfies a predicate.</summary>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>The zero-based index of the last match, or -1 if no element matches.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            public int FindLastIndex(Predicate<T> match) => FindLastIndex(Count - 1, Count, match);

            /// <summary>
            /// Searches backward from the specified index to the beginning of the builder for the last
            /// element that satisfies a predicate.
            /// </summary>
            /// <param name="startIndex">The zero-based starting index of the search. Use -1 for an empty builder.</param>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>The zero-based index of the last match in the range, or -1 if no element matches.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The builder is empty and <paramref name="startIndex"/> is not -1, or the builder is nonempty and
            /// <paramref name="startIndex"/> is outside the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            public int FindLastIndex(int startIndex, Predicate<T> match) => FindLastIndex(startIndex, startIndex + 1, match);

            /// <summary>
            /// Searches backward through the specified range for the last element
            /// that satisfies a predicate.
            /// </summary>
            /// <param name="startIndex">The zero-based starting index of the search. Use -1 for an empty builder.</param>
            /// <param name="count">The number of elements in the range.</param>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>The zero-based index of the last match in the range, or -1 if no element matches.</returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The builder is empty and <paramref name="startIndex"/> is not -1, or the builder is nonempty and
            /// <paramref name="startIndex"/> is outside the builder.
            /// The exception also occurs if <paramref name="count"/> is negative or the range extends past
            /// the beginning of the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            /// <remarks>
            /// The search checks for changes immediately after each predicate call, even when it
            /// finds a match. If the predicate throws, that exception propagates. The builder
            /// retains any changes made by the predicate.
            /// </remarks>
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

                return _root.FindLastIndex(TreeSpan.FromReverseSpan(startIndex, count), match, builder: this);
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

            /// <summary>Searches the builder for the first occurrence of the specified value.</summary>
            /// <param name="item">The value to locate.</param>
            /// <returns>The zero-based index of the first occurrence, or -1 if the value is not found.</returns>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            public int IndexOf(T item) => IndexOf(item, 0, Count, equalityComparer: null);

            /// <summary>
            /// Searches forward from the specified index to the end of the builder for the first
            /// occurrence of the specified value.
            /// </summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="index">The zero-based starting index of the search. It can equal <see cref="Count"/>.</param>
            /// <returns>The zero-based index of the first occurrence in the range, or -1 if the value is not found.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is negative or greater than <see cref="Count"/>.
            /// </exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            public int IndexOf(T item, int index) => IndexOf(item, index, Count - index, equalityComparer: null);

            /// <summary>
            /// Searches forward through the specified range for the first occurrence
            /// of the specified value.
            /// </summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="index">
            /// The zero-based starting index of the search. Use <see cref="Count"/> only for an empty range.
            /// </param>
            /// <param name="count">The number of elements in the range.</param>
            /// <returns>The zero-based index of the first occurrence in the range, or -1 if the value is not found.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> or <paramref name="count"/> is negative, or the range extends past the
            /// end of the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            public int IndexOf(T item, int index, int count) => IndexOf(item, index, count, equalityComparer: null);

            /// <summary>
            /// Searches forward through the specified range for the first occurrence
            /// of the specified value.
            /// </summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="index">
            /// The zero-based starting index of the search. Use <see cref="Count"/> only for an empty range.
            /// </param>
            /// <param name="count">The number of elements in the range.</param>
            /// <param name="equalityComparer">
            /// The comparer to use, or <see langword="null"/> to use <see cref="EqualityComparer{T}.Default"/>.
            /// The comparer receives <paramref name="item"/> first and the current element second.
            /// </param>
            /// <returns>The zero-based index of the first occurrence in the range, or -1 if the value is not found.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> or <paramref name="count"/> is negative, or the range extends past the
            /// end of the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            /// <remarks>
            /// The search checks for changes immediately after each comparison, even when it
            /// finds a match. If the comparison throws, that exception propagates. The builder
            /// retains any changes made by the comparison.
            /// </remarks>
            public int IndexOf(T item, int index, int count, IEqualityComparer<T>? equalityComparer)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > Count - count)
                    throw new ArgumentOutOfRangeException();

                return _root.IndexOf(item, new TreeSpan(index, count), equalityComparer ?? EqualityComparer<T>.Default, builder: this);
            }

            public void Insert(int index, T item)
            {
                SetRoot(Node.Insert(_root, index, item));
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
                SetRoot(Node.InsertRange(_root, index, items, this));
                _version++;
            }

            /// <summary>Searches the builder for the last occurrence of the specified value.</summary>
            /// <param name="item">The value to locate.</param>
            /// <returns>The zero-based index of the last occurrence, or -1 if the value is not found.</returns>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            public int LastIndexOf(T item) => LastIndexOf(item, Count - 1, Count, equalityComparer: null);

            /// <summary>
            /// Searches backward from the specified index to the beginning of the builder for the last
            /// occurrence of the specified value.
            /// </summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="startIndex">The zero-based starting index of the search. Ignored if the builder is empty.</param>
            /// <returns>The zero-based index of the last occurrence in the range, or -1 if the value is not found.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// The builder is nonempty and <paramref name="startIndex"/> is outside the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            public int LastIndexOf(T item, int startIndex) => LastIndexOf(item, startIndex, startIndex + 1, equalityComparer: null);

            /// <summary>
            /// Searches backward through the specified range for the last occurrence
            /// of the specified value.
            /// </summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="startIndex">The zero-based starting index of the search. Ignored if the builder is empty.</param>
            /// <param name="count">The number of elements in the range. Ignored if the builder is empty.</param>
            /// <returns>The zero-based index of the last occurrence in the range, or -1 if the value is not found.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// For a nonempty builder, <paramref name="startIndex"/> is outside the builder,
            /// <paramref name="count"/> is negative, or the range extends past the beginning of the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            public int LastIndexOf(T item, int startIndex, int count) => LastIndexOf(item, startIndex, count, equalityComparer: null);

            /// <summary>
            /// Searches backward through the specified range for the last occurrence
            /// of the specified value.
            /// </summary>
            /// <param name="item">The value to locate.</param>
            /// <param name="startIndex">The zero-based starting index of the search. Ignored if the builder is empty.</param>
            /// <param name="count">The number of elements in the range. Ignored if the builder is empty.</param>
            /// <param name="equalityComparer">
            /// The comparer to use, or <see langword="null"/> to use <see cref="EqualityComparer{T}.Default"/>.
            /// The comparer receives <paramref name="item"/> first and the current element second.
            /// </param>
            /// <returns>The zero-based index of the last occurrence in the range, or -1 if the value is not found.</returns>
            /// <exception cref="ArgumentOutOfRangeException">
            /// For a nonempty builder, <paramref name="startIndex"/> is outside the builder,
            /// <paramref name="count"/> is negative, or the range extends past the beginning of the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            /// <remarks>
            /// The search checks for changes immediately after each comparison, even when it
            /// finds a match. If the comparison throws, that exception propagates. The builder
            /// retains any changes made by the comparison.
            /// </remarks>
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

                return _root.LastIndexOf(item, TreeSpan.FromReverseSpan(startIndex, count), equalityComparer ?? EqualityComparer<T>.Default, builder: this);
            }

            /// <summary>Removes the first occurrence of the specified value from the builder.</summary>
            /// <param name="item">The value to remove, using the default equality comparer.</param>
            /// <returns>
            /// <see langword="true"/> if an element was removed, or <see langword="false"/> if the value was not found.
            /// </returns>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            /// <remarks>
            /// If a comparison modifies the builder, the search stops before removing the matching element.
            /// The builder retains any changes made by the comparison.
            /// </remarks>
            public bool Remove(T item) => Remove(item, equalityComparer: null);

            /// <summary>Removes the first occurrence of the specified value.</summary>
            /// <param name="item">The value to remove.</param>
            /// <param name="equalityComparer">
            /// The comparer to use, or <see langword="null"/> to use <see cref="EqualityComparer{T}.Default"/>.
            /// The comparer receives <paramref name="item"/> first and the current element second.
            /// </param>
            /// <returns>
            /// <see langword="true"/> if an element was removed, or <see langword="false"/> if the value was not found.
            /// </returns>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            /// <remarks>
            /// A successful removal invalidates existing enumerators. If a comparison modifies the builder,
            /// the builder retains the change and stops the search before removing the matching element.
            /// </remarks>
            public bool Remove(T item, IEqualityComparer<T>? equalityComparer)
            {
                int index = IndexOf(item, 0, Count, equalityComparer);
                if (index >= 0)
                {
                    RemoveAt(index);
                    return true;
                }

                return false;
            }

            /// <summary>Removes all elements that satisfy the specified predicate.</summary>
            /// <param name="match">The predicate to apply once to each element, starting at index zero.</param>
            /// <returns>The number of elements removed.</returns>
            /// <remarks>
            /// <para>
            /// The builder checks for changes immediately after each call to the predicate, including the
            /// last. If the predicate throws, its exception propagates. The builder retains changes made by
            /// the predicate and any removals already applied.
            /// </para>
            /// <para>
            /// When the builder starts from a published snapshot, as it does immediately after
            /// <see cref="ImmutableTreeList{T}.ToBuilder"/> or <see cref="ToImmutable"/>, it applies
            /// the removals only after all calls to the predicate succeed.
            /// </para>
            /// <para>
            /// On a writable tree, each removal is visible to the next call to the predicate. This also
            /// applies when a previous call to <see cref="RemoveAll"/> left a shared subtree that the
            /// builder has yet to publish as a snapshot.
            /// </para>
            /// <para>A successful call invalidates existing enumerators even if no elements match.</para>
            /// </remarks>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            public int RemoveAll(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                int previousCount = Count;
                if (_root.IsFrozen && _immutableList != null)
                {
                    Node result = Node.RemoveAll(_root, match, builder: this);
                    SetRoot(result, continueIncrementally: result.Count != previousCount);
                }
                else
                {
                    RemoveAllWritable(match);
                }

                _version++;
                return previousCount - Count;
            }

            /// <summary>Removes matching elements one at a time so the predicate can observe earlier removals.</summary>
            /// <param name="match">The predicate to apply once to each element in list order.</param>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            private void RemoveAllWritable(Predicate<T> match)
            {
                int index = 0;
                if (Count > 2 * LeafNode.Capacity)
                {
                    // Scan whole leaves until the first removal changes the tree.
                    index = FindIndex(match);
                    if (index < 0)
                        return;

                    RemoveAt(index, continueIncrementally: true);
                }

                // Nearby matches are cheaper to test by index than by restarting a range search.
                // Each removal shifts the next untested element into the current position.
                while (index < Count)
                {
                    int version = _version;
                    bool selected = UseWideFilter ? MatchWideAt(_root, index, match) : MatchAt(_root, index, match);
                    ThrowIfModifiedDuringCallback(version);
                    if (selected)
                        RemoveAt(index, continueIncrementally: true);
                    else
                        index++;
                }
            }

            /// <summary>Tests the element at the specified index for removal.</summary>
            /// <param name="root">The root of the tree to search.</param>
            /// <param name="index">The zero-based index of the element in the tree.</param>
            /// <param name="match">The predicate to apply to the element.</param>
            /// <returns><see langword="true"/> if the element matches, or <see langword="false"/> otherwise.</returns>
            /// <remarks>
            /// Keeping this call and <see cref="MatchWideAt"/> separate from <see cref="RemoveAllWritable"/>
            /// allows the initial scan to run without reserving stack space for another copy of a large element.
            /// </remarks>
            private static bool MatchAt(Node root, int index, Predicate<T> match) => match(root[index]);

            /// <summary>Tests a large element for removal by passing it directly from its leaf to the predicate.</summary>
            /// <param name="root">The root of the tree to search.</param>
            /// <param name="index">The zero-based index of the element in the tree.</param>
            /// <param name="match">The predicate to apply to the element.</param>
            /// <returns><see langword="true"/> if the element matches, or <see langword="false"/> otherwise.</returns>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool MatchWideAt(Node root, int index, Predicate<T> match)
            {
                (LeafNode leaf, int offset) = root.GetLeafNode(index);
                return match(leaf.GetItemReference(offset));
            }

            /// <summary>Updates the root and records how the next call to <see cref="RemoveAll"/> should process it.</summary>
            /// <param name="root">The root of the updated tree.</param>
            /// <param name="continueIncrementally">
            /// <see langword="true"/> to continue removing elements incrementally if a nonempty frozen
            /// subtree becomes the root, or <see langword="false"/> to use the normal behavior for a
            /// replacement root.
            /// </param>
            /// <remarks>
            /// Passing the current root with <paramref name="continueIncrementally"/> set to
            /// <see langword="false"/> leaves the snapshot cache unchanged.
            /// </remarks>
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

            /// <summary>Removes the element at the specified index.</summary>
            /// <param name="index">The zero-based index of the element to remove.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is less than zero or greater than or equal to <see cref="Count"/>.
            /// </exception>
            public void RemoveAt(int index) => RemoveAt(index, continueIncrementally: false);

            /// <summary>Removes the element at the specified index and updates the builder's version.</summary>
            /// <param name="index">The zero-based index of the element to remove.</param>
            /// <param name="continueIncrementally">
            /// <see langword="true"/> to preserve incremental removal if the root collapses to a shared subtree,
            /// or <see langword="false"/> for an independent removal.
            /// </param>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is less than zero or greater than or equal to <see cref="Count"/>.
            /// </exception>
            private void RemoveAt(int index, bool continueIncrementally)
            {
                SetRoot(Node.RemoveAt(_root, index), continueIncrementally);
                _version++;
            }

            /// <summary>Removes a contiguous range of elements from the builder.</summary>
            /// <param name="index">The zero-based index at which the range starts.</param>
            /// <param name="count">The number of elements to remove.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> is negative or greater than <see cref="Count"/>, or
            /// <paramref name="count"/> is negative or exceeds the number of elements from
            /// <paramref name="index"/> to the end of the builder.
            /// </exception>
            /// <remarks>An empty range leaves existing enumerators valid.</remarks>
            public void RemoveRange(int index, int count)
            {
                if (index < 0 || index > Count)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0 || count > Count - index)
                    throw new ArgumentOutOfRangeException(nameof(count));

                if (count != 0)
                    RemoveRangeCore(index, count);
            }

            /// <summary>Removes the first remaining occurrence of each value using the default equality comparer.</summary>
            /// <param name="items">The values to remove, in enumeration order.</param>
            /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">
            /// A comparison modified the builder, or a removal invalidated the enumerator of
            /// <paramref name="items"/>, as when passing the builder itself.
            /// </exception>
            /// <remarks>
            /// Missing values are ignored. Each removal takes effect immediately and invalidates existing
            /// enumerators. If enumeration or comparison throws, earlier removals remain in effect.
            /// </remarks>
            public void RemoveRange(IEnumerable<T> items) => RemoveRange(items, equalityComparer: null);

            /// <summary>Removes the first remaining occurrence of each value using the specified comparer.</summary>
            /// <param name="items">The values to remove, in enumeration order.</param>
            /// <param name="equalityComparer">
            /// The comparer to use, or <see langword="null"/> to use <see cref="EqualityComparer{T}.Default"/>.
            /// The comparer receives the requested value first and the current element second.
            /// </param>
            /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">
            /// A comparison modified the builder, or a removal invalidated the enumerator of
            /// <paramref name="items"/>, as when passing the builder itself.
            /// </exception>
            /// <remarks>
            /// Missing values are ignored. Each removal takes effect immediately and invalidates existing
            /// enumerators. If enumeration or comparison throws, earlier removals and any changes made
            /// by callbacks remain in effect.
            /// </remarks>
            public void RemoveRange(IEnumerable<T> items, IEqualityComparer<T>? equalityComparer)
            {
                ArgumentNullException.ThrowIfNull(items);
                foreach (T item in items)
                    Remove(item, equalityComparer);
            }

            /// <summary>Removes a range and invalidates existing enumerators, even for an empty range.</summary>
            /// <param name="index">The zero-based starting index.</param>
            /// <param name="count">The number of elements to remove.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> or <paramref name="count"/> is negative.
            /// </exception>
            /// <exception cref="ArgumentException">The range extends past the end of the builder.</exception>
            /// <remarks>The sorted list builder uses these validation and versioning rules directly.</remarks>
            internal void RemoveRangeCore(int index, int count)
            {
                SetRoot(Node.RemoveRange(_root, index, count));
                _version++;
            }

            /// <summary>Replaces the first occurrence of a value using the default equality comparer.</summary>
            /// <param name="oldValue">The value to locate.</param>
            /// <param name="newValue">The value to store at the matching index.</param>
            /// <exception cref="ArgumentException"><paramref name="oldValue"/> was not found.</exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            /// <remarks>
            /// A successful replacement invalidates existing enumerators even when the values are equal.
            /// If a comparison modifies the builder, the builder retains the change and skips the replacement.
            /// </remarks>
            public void Replace(T oldValue, T newValue) => Replace(oldValue, newValue, equalityComparer: null);

            /// <summary>Replaces the first occurrence of a value using the specified comparer.</summary>
            /// <param name="oldValue">The value to locate.</param>
            /// <param name="newValue">The value to store at the matching index.</param>
            /// <param name="equalityComparer">
            /// The comparer to use, or <see langword="null"/> to use <see cref="EqualityComparer{T}.Default"/>.
            /// The comparer receives <paramref name="oldValue"/> first and the current element second.
            /// </param>
            /// <exception cref="ArgumentException"><paramref name="oldValue"/> was not found.</exception>
            /// <exception cref="InvalidOperationException">The equality comparison modified the builder.</exception>
            /// <remarks>
            /// A successful replacement invalidates existing enumerators even when the values are equal.
            /// If a comparison modifies the builder, the builder retains the change and skips the replacement.
            /// </remarks>
            public void Replace(T oldValue, T newValue, IEqualityComparer<T>? equalityComparer)
            {
                int index = IndexOf(oldValue, 0, Count, equalityComparer);
                if (index < 0)
                    throw new ArgumentException("Cannot find the old value", nameof(oldValue));

                this[index] = newValue;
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
                    _version++;
                }
            }

            /// <summary>Sorts the elements of the builder using the default comparer.</summary>
            /// <exception cref="InvalidOperationException">A comparison modified the builder.</exception>
            /// <remarks>
            /// The builder checks for changes after each comparison returns. If a comparison modifies the builder,
            /// the sort stops and the builder retains the changes made by the comparison. If the comparison
            /// throws, its exception propagates. A failed comparison can leave a writable tree partially sorted
            /// and invalidate existing enumerators.
            /// </remarks>
            public void Sort() => Sort(0, Count, comparer: null);

            /// <summary>Sorts the elements of the builder using the specified comparer.</summary>
            /// <param name="comparer">The comparer to use, or <see langword="null"/> to use the default comparer.</param>
            /// <exception cref="InvalidOperationException">A comparison modified the builder.</exception>
            /// <remarks>
            /// The builder checks for changes after each comparison returns. If a comparison modifies the builder,
            /// the sort stops and the builder retains the changes made by the comparison. If the comparison
            /// throws, its exception propagates. A failed comparison can leave a writable tree partially sorted
            /// and invalidate existing enumerators.
            /// </remarks>
            public void Sort(IComparer<T>? comparer) => Sort(0, Count, comparer);

            /// <summary>Sorts the elements of the builder using the specified comparison.</summary>
            /// <param name="comparison">The delegate that compares two elements.</param>
            /// <exception cref="ArgumentNullException"><paramref name="comparison"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">A comparison modified the builder.</exception>
            /// <remarks>
            /// The builder checks for changes after each comparison returns. If a comparison modifies the builder,
            /// the sort stops and the builder retains the changes made by the comparison. If the comparison
            /// throws, its exception propagates. A failed comparison can leave a writable tree partially sorted
            /// and invalidate existing enumerators.
            /// </remarks>
            public void Sort(Comparison<T> comparison)
            {
                ArgumentNullException.ThrowIfNull(comparison);

                Sort(0, Count, new ComparisonComparer<T>(comparison));
            }

            /// <summary>Sorts a range of elements in the builder using the specified comparer.</summary>
            /// <param name="index">The zero-based starting index of the range to sort.</param>
            /// <param name="count">The number of elements to sort.</param>
            /// <param name="comparer">The comparer to use, or <see langword="null"/> to use the default comparer.</param>
            /// <exception cref="ArgumentOutOfRangeException">
            /// <paramref name="index"/> or <paramref name="count"/> is less than zero.
            /// </exception>
            /// <exception cref="ArgumentException">
            /// <paramref name="index"/> and <paramref name="count"/> do not specify a valid range in the builder.
            /// </exception>
            /// <exception cref="InvalidOperationException">A comparison modified the builder.</exception>
            /// <remarks>
            /// The builder checks for changes after each comparison returns, including changes outside
            /// the range being sorted. If a comparison modifies the builder, the sort stops and the
            /// builder retains the changes made by the comparison. The sort discards its own changes.
            /// <para>
            /// If a comparison throws, its exception propagates. If the builder was unchanged during
            /// comparisons, a failed sort can leave a writable tree partially sorted.
            /// </para>
            /// <para>
            /// A successful sort invalidates existing enumerators. Sorting two or more elements of a
            /// writable tree also invalidates enumerators on failure.
            /// </para>
            /// </remarks>
            public void Sort(int index, int count, IComparer<T>? comparer)
            {
                if (index < 0)
                    throw new ArgumentOutOfRangeException(nameof(index));
                if (count < 0)
                    throw new ArgumentOutOfRangeException(nameof(count));
                if (index > Count - count)
                    throw new ArgumentException();

                bool invalidate = count > 1 && !_root.IsFrozen;
                try
                {
                    var span = new TreeSpan(index, count);
                    comparer ??= Comparer<T>.Default;
                    bool checkVersion = count > 1 && !Node.IsPrimitiveDefaultOrdering(comparer);
                    if (checkVersion)
                        comparer = new Node.SortComparer(comparer, this);

                    if (invalidate && checkVersion)
                        SortWritableWithComparer(span, comparer);
                    else
                        SetRoot(_root.SortRange(span, comparer, forBuilder: true));

                    invalidate = true;
                }
                finally
                {
                    if (invalidate)
                        _version++;
                }
            }

            /// <summary>Sorts a range of a writable tree without exposing intermediate changes to comparisons.</summary>
            /// <param name="span">The range of at least two elements to sort, relative to the start of the builder.</param>
            /// <param name="comparer">The comparer that checks the builder's version after each comparison.</param>
            /// <exception cref="InvalidOperationException">A comparison modified the builder.</exception>
            /// <remarks>
            /// The sort copies writable paths in the range so a comparison can call <see cref="ToImmutable"/>
            /// without publishing a partially sorted tree. If a comparison throws without modifying the
            /// builder, the builder retains completed changes from the working tree.
            /// </remarks>
            private void SortWritableWithComparer(TreeSpan span, IComparer<T> comparer)
            {
                Node workingRoot = _root.CopyWritableSortRange(span);
                int version = _version;
                try
                {
                    workingRoot = workingRoot.Sort(span, comparer);
                }
                finally
                {
                    // A comparison can edit the builder and then throw before the version check.
                    if (version == _version)
                        SetRoot(workingRoot);
                }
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

            /// <summary>Determines whether every element of the builder satisfies a predicate.</summary>
            /// <param name="match">The predicate to apply to each element.</param>
            /// <returns>
            /// <see langword="true"/> if the builder is empty or all elements satisfy <paramref name="match"/>,
            /// or <see langword="false"/> otherwise.
            /// </returns>
            /// <exception cref="ArgumentNullException"><paramref name="match"/> is <see langword="null"/>.</exception>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            /// <remarks>
            /// The builder checks for changes even when the predicate returns <see langword="false"/>.
            /// Changes made by the predicate are retained.
            /// </remarks>
            public bool TrueForAll(Predicate<T> match)
            {
                ArgumentNullException.ThrowIfNull(match);

                int version = _version;
                foreach (T item in this)
                {
                    bool matches = match(item);
                    ThrowIfModifiedDuringCallback(version);
                    if (!matches)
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

            /// <summary>Checks whether a callback modified the builder.</summary>
            /// <param name="version">The builder's version before the callback.</param>
            /// <exception cref="InvalidOperationException">The builder's version has changed.</exception>
            internal void ThrowIfModifiedDuringCallback(int version)
            {
                if (_version != version)
                    throw new InvalidOperationException("The builder was modified during a callback.");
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
        }
    }
}
