// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Runtime.CompilerServices;
#if !NET8_0_OR_GREATER
    using System.Runtime.InteropServices;
#endif

#if NET8_0_OR_GREATER
    [InlineArray(8)]
#else
    [StructLayout(LayoutKind.Sequential)]
#endif
    internal struct FixedArray8<T>
    {
#if NETFRAMEWORK
        // Direct field stores let the .NET Framework x64 JIT use unchecked write barriers
        // for child references when constructing a frozen node.
        internal T _item0;
        internal T _item1;
        internal T _item2;
        internal T _item3;
        internal T _item4;
        internal T _item5;
        internal T _item6;
        internal T _item7;
#else
        private T _item0;
#if !NET8_0_OR_GREATER
        private T _item1;
        private T _item2;
        private T _item3;
        private T _item4;
        private T _item5;
        private T _item6;
        private T _item7;
#endif
#endif

        public int Length => 8;

#if !NETCOREAPP3_0_OR_GREATER
        internal T Item0 => _item0;

        internal T Item1 => _item1;

        internal T Item2 => _item2;

        internal T Item3 => _item3;

        internal T Item4 => _item4;

        internal T Item5 => _item5;

        internal T Item6 => _item6;

        internal T Item7 => _item7;
#endif

#if !NET8_0_OR_GREATER
        public T this[int index]
        {
            get
            {
                switch (index)
                {
                case 0:
                    return _item0;

                case 1:
                    return _item1;

                case 2:
                    return _item2;

                case 3:
                    return _item3;

                case 4:
                    return _item4;

                case 5:
                    return _item5;

                case 6:
                    return _item6;

                case 7:
                    return _item7;

                default:
                    throw new IndexOutOfRangeException();
                }
            }

            set
            {
                switch (index)
                {
                case 0:
                    _item0 = value;
                    break;

                case 1:
                    _item1 = value;
                    break;

                case 2:
                    _item2 = value;
                    break;

                case 3:
                    _item3 = value;
                    break;

                case 4:
                    _item4 = value;
                    break;

                case 5:
                    _item5 = value;
                    break;

                case 6:
                    _item6 = value;
                    break;

                case 7:
                    _item7 = value;
                    break;

                default:
                    throw new IndexOutOfRangeException();
                }
            }
        }
#endif

#if !NET8_0_OR_GREATER
        /// <summary>Gets a read-only reference to a slot in the supplied buffer.</summary>
        /// <param name="items">The buffer that owns the slot.</param>
        /// <param name="index">The zero-based offset of the slot.</param>
        /// <returns>A reference to the stored item.</returns>
        internal static ref readonly T GetItemReference(ref FixedArray8<T> items, int index)
        {
            switch (index)
            {
            case 0:
                return ref items._item0;

            case 1:
                return ref items._item1;

            case 2:
                return ref items._item2;

            case 3:
                return ref items._item3;

            case 4:
                return ref items._item4;

            case 5:
                return ref items._item5;

            case 6:
                return ref items._item6;

            case 7:
                return ref items._item7;

            default:
                throw new IndexOutOfRangeException();
            }
        }
#endif

        internal int IndexOf(T item, int startIndex, int count, IEqualityComparer<T> equalityComparer)
        {
            Debug.Assert(startIndex >= 0, $"Assertion failed: {nameof(startIndex)} >= 0");
            Debug.Assert(Length - startIndex >= count, $"Assertion failed: {nameof(Length)} - {nameof(startIndex)} >= {nameof(count)}");
            Debug.Assert(equalityComparer != null, $"Assertion failed: {nameof(equalityComparer)} != null");

            for (int i = 0; i < count; i++)
            {
                if (equalityComparer.Equals(item, this[i + startIndex]))
                    return i + startIndex;
            }

            return -1;
        }

        internal int FindIndex(int startIndex, int count, Predicate<T> match)
        {
            Debug.Assert(startIndex >= 0, $"Assertion failed: {nameof(startIndex)} >= 0");
            Debug.Assert(Length - startIndex >= count, $"Assertion failed: {nameof(Length)} - {nameof(startIndex)} >= {nameof(count)}");
            Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

            for (int i = 0; i < count; i++)
            {
                if (match(this[i + startIndex]))
                    return i + startIndex;
            }

            return -1;
        }

        internal int LastIndexOf(T item, int startIndex, int count, IEqualityComparer<T> equalityComparer)
        {
            Debug.Assert(startIndex >= 0, $"Assertion failed: {nameof(startIndex)} >= 0");
            Debug.Assert(count >= 0, $"Assertion failed: {nameof(count)} >= 0");
            Debug.Assert((uint)startIndex < (uint)Length, $"Assertion failed: (uint){nameof(startIndex)} < (uint){nameof(Length)}");
            Debug.Assert(count >= 0 && startIndex - count + 1 >= 0, $"Assertion failed: {nameof(count)} >= 0 && {nameof(startIndex)} - {nameof(count)} + 1 >= 0");
            Debug.Assert(equalityComparer != null, $"Assertion failed: {nameof(equalityComparer)} != null");

#if NET8_0_OR_GREATER
            ReadOnlySpan<T> items = this;
#else
            ref FixedArray8<T> items = ref this;
#endif
            for (int i = startIndex; i > startIndex - count; i--)
            {
                if (equalityComparer.Equals(item, items[i]))
                    return i;
            }

            return -1;
        }

        internal int FindLastIndex(int startIndex, int length, Predicate<T> match)
        {
            Debug.Assert(startIndex >= 0, $"Assertion failed: {nameof(startIndex)} >= 0");
            Debug.Assert(length >= 0, $"Assertion failed: {nameof(length)} >= 0");
            Debug.Assert((uint)startIndex < (uint)Length, $"Assertion failed: (uint){nameof(startIndex)} < (uint){nameof(Length)}");
            Debug.Assert(length >= 0 && startIndex - length + 1 >= 0, $"Assertion failed: {nameof(length)} >= 0 && {nameof(startIndex)} - {nameof(length)} + 1 >= 0");
            Debug.Assert(match != null, $"Assertion failed: {nameof(match)} != null");

            for (int i = startIndex; i > startIndex - length; i--)
            {
                if (match(this[i]))
                    return i;
            }

            return -1;
        }

        internal void CopyTo(ref FixedArray8<T> destination)
        {
            // Packed SetItem benchmarks on .NET 10.0.15 x64 favored span copies over direct assignment.
            // The benchmarks used the net8.0 build because the library had no net10.0 target at the time.
            // Newer runtimes have not been benchmarked for this choice.
#if NET8_0_OR_GREATER
            if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                // A span of one buffer preserves the GC layout of T without converting each inline array to a span.
                var source = new ReadOnlySpan<FixedArray8<T>>(in this);
                source.CopyTo(new Span<FixedArray8<T>>(ref destination));
                return;
            }
#endif

            destination = this;
        }

        internal void CopyTo(ref FixedArray8<T> destinationArray, int count)
        {
            CopyTo(0, ref destinationArray, 0, count);
        }

        internal void CopyTo(int sourceIndex, ref FixedArray8<T> destinationArray, int destinationIndex, int count)
        {
#if NET8_0_OR_GREATER
            ReadOnlySpan<T> source = this;
            Span<T> destination = destinationArray;
            source.Slice(sourceIndex, count).CopyTo(destination.Slice(destinationIndex, count));
#else
            if (destinationIndex > sourceIndex)
            {
                // Copy in reverse order just in case the source and destination arrays are the same instance
                for (int i = count - 1; i >= 0; i--)
                {
                    destinationArray[i + destinationIndex] = this[i + sourceIndex];
                }
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    destinationArray[i + destinationIndex] = this[i + sourceIndex];
                }
            }
#endif
        }

        internal void CopyTo(int sourceIndex, Array destinationArray, int destinationIndex, int count)
        {
            for (int i = 0; i < count; i++)
            {
                destinationArray.SetValue(this[i + sourceIndex], i + destinationIndex);
            }
        }

        internal void MarkAsUnused(int index, int length)
        {
            if (!RuntimeHelpers.IsReferenceOrContainsReferences<T>())
            {
                return;
            }

#if NET8_0_OR_GREATER
            ((Span<T>)this).Slice(index, length).Clear();
#else
            for (int i = 0; i < length; i++)
            {
                this[i + index] = default!;
            }
#endif
        }

        internal int BinarySearch(int index, int length, T value) => BinarySearch(index, length, value, comparer: Comparer<T>.Default);

        internal int BinarySearch(int index, int length, T value, IComparer<T> comparer)
        {
            Debug.Assert(index >= 0 && length >= 0 && (Length - index >= length), "Assertion failed: index >= 0 && length >= 0 && (Length - index >= length)");
            Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

            int lo = index;
            int hi = index + length - 1;
            while (lo <= hi)
            {
                int i = lo + ((hi - lo) >> 1);
                int order = comparer.Compare(this[i], value);

                if (order == 0)
                    return i;

                if (order < 0)
                {
                    lo = i + 1;
                }
                else
                {
                    hi = i - 1;
                }
            }

            return ~lo;
        }

        internal void Sort(int index, int length, IComparer<T> comparer)
        {
            Debug.Assert(index >= 0, $"Assertion failed: {nameof(index)} >= 0");
            Debug.Assert(Length - index >= length, $"Assertion failed: {nameof(Length)} - {nameof(index)} >= {nameof(length)}");
            Debug.Assert(comparer != null, $"Assertion failed: {nameof(comparer)} != null");

            if (length < 2)
            {
                // No work to do
                return;
            }
            else if (length == 2)
            {
                SwapIfGreater(ref this, index, index + 1);
            }
            else if (length == 3)
            {
                SwapIfGreater(ref this, index, index + 1);
                SwapIfGreater(ref this, index, index + 2);
                SwapIfGreater(ref this, index + 1, index + 2);
            }
            else
            {
                InsertionSort(ref this, index, index + length - 1);
            }

            void SwapIfGreater(ref FixedArray8<T> keys, int i, int j)
            {
                if (comparer.Compare(keys[i], keys[j]) > 0)
                {
                    T temp = keys[i];
                    keys[i] = keys[j];
                    keys[j] = temp;
                }
            }

            void InsertionSort(ref FixedArray8<T> keys, int lo, int hi)
            {
                for (int i = lo + 1; i <= hi; i++)
                {
                    T value = keys[i];
                    int destination = i;
                    while (destination > lo && comparer.Compare(value, keys[destination - 1]) < 0)
                        destination--;

                    // Finish the comparisons before opening a slot. A throwing comparer
                    // leaves every item present and retains earlier completed insertions.
                    if (destination != i)
                    {
                        keys.CopyTo(destination, ref keys, destination + 1, i - destination);
                        keys[destination] = value;
                    }
                }
            }
        }
    }
}
