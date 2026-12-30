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
        /// <summary>Gets the first element of the buffer.</summary>
        /// <value>A copy of the value stored at index zero.</value>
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
        /// <summary>Gets a read-only reference to the element at the specified index in a buffer.</summary>
        /// <param name="items">The buffer containing the element. The buffer remains unchanged.</param>
        /// <param name="index">The zero-based index of the element, from zero through seven.</param>
        /// <returns>A read-only reference to the element in <paramref name="items"/> at <paramref name="index"/>.</returns>
        /// <exception cref="IndexOutOfRangeException"><paramref name="index"/> is less than zero or greater than seven.</exception>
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

        /// <summary>Copies the active slots after slot zero into another buffer in reverse order.</summary>
        /// <param name="destination">A distinct buffer to fill starting at slot zero.</param>
        /// <param name="count">The number of active source slots, including slot zero.</param>
        /// <remarks>
        /// Queue transfers handle the original first slot separately. It is either a child
        /// whose own path needs reversing, an item to remove, or the new last item.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void CopyReversedTailTo(ref FixedArray8<T> destination, int count)
        {
            Debug.Assert(count > 0 && count <= Length, "Only active slots may be copied.");
            if (count == Length)
            {
#if NET8_0_OR_GREATER
                destination[0] = this[7];
                destination[1] = this[6];
                destination[2] = this[5];
                destination[3] = this[4];
                destination[4] = this[3];
                destination[5] = this[2];
                destination[6] = this[1];
#else
                destination._item0 = _item7;
                destination._item1 = _item6;
                destination._item2 = _item5;
                destination._item3 = _item4;
                destination._item4 = _item3;
                destination._item5 = _item2;
                destination._item6 = _item1;
#endif
                return;
            }

            for (int i = 0; i < count - 1; i++)
            {
#if NET8_0_OR_GREATER
                destination[i] = this[count - 1 - i];
#else
                destination[i] = GetItemReference(ref this, count - 1 - i);
#endif
            }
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
