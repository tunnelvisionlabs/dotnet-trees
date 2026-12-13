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
            private static readonly bool HasPrimitiveOrdering =
                typeof(T).GetTypeInfo().IsPrimitive && typeof(T) != typeof(IntPtr) && typeof(T) != typeof(UIntPtr);

            /// <summary>Checks whether the comparer uses built-in primitive ordering without callbacks.</summary>
            /// <param name="comparer">The comparer to check.</param>
            /// <returns>Whether the comparer uses built-in primitive ordering.</returns>
            internal static bool IsPrimitiveDefaultOrdering(IComparer<T> comparer)
                => HasPrimitiveOrdering && ReferenceEquals(comparer, Comparer<T>.Default);

            internal Node SortRange(TreeSpan span, IComparer<T> comparer)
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

                return IsOrdered(span, comparer) ? this : SortInArray(span, comparer, primitiveDefault);
            }

            // The runtime can reject the T[] local while compiling the method, before
            // executing even the short-range check in the dispatcher.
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

            private bool IsOrdered(TreeSpan span, IComparer<T> comparer)
            {
                T previous = this[span.Start];
                return FindIndex(TreeSpan.FromBounds(span.Start + 1, span.EndExclusive), IsInversion, builder: null) < 0;

                bool IsInversion(T current)
                {
                    bool inverted = comparer.Compare(previous, current) > 0;
                    previous = current;
                    return inverted;
                }
            }

            private static void SortBuffer(T[] values, IComparer<T> comparer)
            {
                var forwarding = new SortBufferComparer(comparer);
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

            private sealed class SortBufferComparer : IComparer<T>
            {
                private readonly IComparer<T> _comparer;

                internal SortBufferComparer(IComparer<T> comparer)
                {
                    _comparer = comparer;
                }

                internal ExceptionDispatchInfo? Failure { get; private set; }

                public int Compare([AllowNull] T x, [AllowNull] T y)
                {
                    try
                    {
                        return _comparer.Compare(x!, y!);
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
