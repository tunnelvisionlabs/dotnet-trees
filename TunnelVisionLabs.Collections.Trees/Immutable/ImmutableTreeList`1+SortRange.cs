// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Runtime.ExceptionServices;

    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
            /// <summary>
            /// <see langword="true"/> if <typeparamref name="T"/> is a primitive type other than
            /// <see cref="IntPtr"/> or <see cref="UIntPtr"/>, or <see langword="false"/> otherwise.
            /// </summary>
            private static readonly bool HasPrimitiveOrdering =
                typeof(T).GetTypeInfo().IsPrimitive && typeof(T) != typeof(IntPtr) && typeof(T) != typeof(UIntPtr);

            /// <summary>Determines whether the sort can use the default ordering for a primitive type.</summary>
            /// <param name="comparer">The comparer to check.</param>
            /// <returns>
            /// <see langword="true"/> if <see cref="HasPrimitiveOrdering"/> is <see langword="true"/>
            /// and <paramref name="comparer"/> is the default comparer, or <see langword="false"/> otherwise.
            /// </returns>
            /// <remarks>When this method returns <see langword="true"/>, comparisons cannot invoke user code.</remarks>
            internal static bool IsPrimitiveDefaultOrdering(IComparer<T> comparer)
                => HasPrimitiveOrdering && ReferenceEquals(comparer, Comparer<T>.Default);

            /// <summary>Sorts the elements in the specified range of this node.</summary>
            /// <param name="span">The range to sort, relative to the start of this node.</param>
            /// <param name="comparer">
            /// The comparer that determines the order of the elements. For a builder, the caller wraps
            /// comparisons that can invoke user code in a <see cref="SortComparer"/>.
            /// </param>
            /// <param name="forBuilder">
            /// <see langword="true"/> to make the sorted paths writable even when the range is already
            /// ordered, or <see langword="false"/> to allow the immutable list to reuse this node.
            /// The default is <see langword="false"/>.
            /// </param>
            /// <returns>The root of the resulting tree, with elements outside the range unchanged.</returns>
            /// <exception cref="InvalidOperationException">A comparison modified the builder.</exception>
            /// <remarks>
            /// Short ranges and ranges that cannot use a temporary array are sorted directly in the tree.
            /// For other ranges, the sort checks the order before allocating the array. The caller must
            /// freeze the result before publishing it as an immutable list.
            /// </remarks>
            internal Node SortRange(TreeSpan span, IComparer<T> comparer, bool forBuilder = false)
            {
                if (span.Count < 32)
                    return Sort(span, comparer);

                bool primitiveDefault = IsPrimitiveDefaultOrdering(comparer);

                // Scalar array stores can repeat a cast and invoke user code. Keep very
                // wide values on the tree path as well, including types that cannot form T[].
                // A shared tree can exceed array limits even when the tree itself is small.
                // Bound contiguous scratch storage to 1 GiB across targets, including x86.
                const int MaxBufferBytes = 1024 * 1024 * 1024;
                if (CheckedElement || Unsafe.SizeOf<T>() > 4 * 1024 || (long)span.Count * Unsafe.SizeOf<T>() > MaxBufferBytes)
                    return Sort(span, comparer);

                if (IsOrdered(span, comparer))
                    return forBuilder ? MakeSortRangeWritable(span) : this;

                return SortInArray(span, comparer, primitiveDefault);
            }

            /// <summary>Makes the paths to the elements in an already sorted range writable.</summary>
            /// <param name="span">The nonempty sorted range, relative to the start of this node.</param>
            /// <returns>The root of the resulting tree, with all elements in their original order.</returns>
            /// <remarks>
            /// Sorting a range in the tree leaves the affected paths writable. Preserving that state
            /// when the range is already ordered lets a later removal predicate observe earlier removals
            /// and lets a later sort retain completed edits if a comparison throws.
            /// </remarks>
            internal virtual Node MakeSortRangeWritable(TreeSpan span) => this;

            /// <summary>Sorts a copy of the specified range in an array and writes it back to the tree.</summary>
            /// <param name="span">The nonempty range to sort, relative to the start of this node.</param>
            /// <param name="comparer">The comparer that determines the order of the elements.</param>
            /// <param name="primitiveDefault">
            /// <see langword="true"/> to use the default ordering for a primitive type, or
            /// <see langword="false"/> to pass comparisons to <paramref name="comparer"/>.
            /// </param>
            /// <returns>The root of the tree with the specified range in sorted order.</returns>
            /// <remarks>
            /// <see cref="SortRange"/> verifies that the range fits in the buffer and that copying the
            /// elements cannot invoke cast callbacks. Keeping the array local to this method lets the
            /// runtime compile <see cref="SortRange"/> even when it cannot construct a <c>T[]</c>.
            /// </remarks>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private Node SortInArray(TreeSpan span, IComparer<T> comparer, bool primitiveDefault)
            {
                var values = new T[span.Count];
                CopyRange(this, span.Start, values, 0, values.Length, exact: true, builder: null);
                if (primitiveDefault)
                    Array.Sort(values);
                else
                    SortBuffer(values, comparer);

                return WriteArray(this, span.Start, values, 0, values.Length);
            }

            /// <summary>Determines whether the elements in a range are already in the requested order.</summary>
            /// <param name="span">The nonempty range to check, relative to the start of this node.</param>
            /// <param name="comparer">The comparer that determines the order of the elements.</param>
            /// <returns>
            /// <see langword="true"/> if each element compares less than or equal to its successor,
            /// or <see langword="false"/> at the first pair that is out of order.
            /// </returns>
            private bool IsOrdered(TreeSpan span, IComparer<T> comparer)
            {
                // For a builder, the comparer itself checks for changes, just as it does during the sort.
                T previous = this[span.Start];
                return FindIndex(TreeSpan.FromBounds(span.Start + 1, span.EndExclusive), IsInversion, builder: null) < 0;

                bool IsInversion(T current)
                {
                    bool inverted = comparer.Compare(previous, current) > 0;
                    previous = current;
                    return inverted;
                }
            }

            /// <summary>Sorts the temporary array in place and propagates any exception thrown by the comparer.</summary>
            /// <param name="values">The array containing the elements to sort.</param>
            /// <param name="comparer">The comparer that determines the order of the elements.</param>
            /// <remarks>
            /// The runtime can wrap or suppress an exception thrown by the comparer. The sort records
            /// the exception so the caller receives it before any elements are written back to the tree.
            /// </remarks>
            private static void SortBuffer(T[] values, IComparer<T> comparer)
            {
                var forwarding = comparer as SortComparer ?? new SortComparer(comparer, builder: null);
                try
                {
                    Array.Sort(values, forwarding);
                }
                catch when (forwarding.Failure != null)
                {
                    forwarding.Failure!.Throw();
                    throw;
                }

                // Some runtimes suppress an IndexOutOfRangeException during an array sort.
                forwarding.Failure?.Throw();
            }

            /// <summary>Forwards comparisons and checks for changes to the builder after each comparison returns.</summary>
            /// <remarks>
            /// The same comparer can check the initial order and sort the elements in the tree or a
            /// temporary array. It captures exceptions so <see cref="SortBuffer"/> can propagate the
            /// original failure even if the runtime wraps it.
            /// </remarks>
            internal sealed class SortComparer : IComparer<T>
            {
                /// <summary>The comparer supplied to the sort.</summary>
                private readonly IComparer<T> _comparer;

                /// <summary>The builder being sorted, or <see langword="null"/> for an immutable list.</summary>
                private readonly Builder? _builder;

                /// <summary>The builder's version before the first comparison.</summary>
                private readonly int _version;

                /// <summary>Initializes a new instance of the <see cref="SortComparer"/> class.</summary>
                /// <param name="comparer">The comparer to which comparisons are forwarded.</param>
                /// <param name="builder">The builder being sorted, or <see langword="null"/> for an immutable list.</param>
                internal SortComparer(IComparer<T> comparer, Builder? builder)
                {
                    _comparer = comparer;
                    _builder = builder;
                    _version = builder?.Version ?? 0;
                }

                /// <summary>Gets the information needed to rethrow the most recent comparison exception.</summary>
                /// <value>The captured exception and its stack trace, or <see langword="null"/> if no comparison failed.</value>
                internal ExceptionDispatchInfo? Failure { get; private set; }

                /// <summary>Compares two elements and records any exception before rethrowing it.</summary>
                /// <param name="x">The first element to compare.</param>
                /// <param name="y">The second element to compare.</param>
                /// <returns>
                /// A negative value if <paramref name="x"/> precedes <paramref name="y"/>, zero if they
                /// compare equal, or a positive value if <paramref name="x"/> follows <paramref name="y"/>.
                /// </returns>
                /// <exception cref="InvalidOperationException">The comparison modified the builder.</exception>
                public int Compare([AllowNull] T x, [AllowNull] T y)
                {
                    try
                    {
                        int result = _comparer.Compare(x!, y!);
                        _builder?.ThrowIfModifiedDuringCallback(_version);
                        return result;
                    }
                    catch (Exception exception)
                    {
                        Failure = ExceptionDispatchInfo.Capture(exception);
                        throw;
                    }
                }
            }
        }
    }
}
