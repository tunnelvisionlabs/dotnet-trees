// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Reflection;
    using System.Runtime.ExceptionServices;

    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
            private static readonly bool HasPrimitiveOrdering =
                typeof(T).GetTypeInfo().IsPrimitive && typeof(T) != typeof(IntPtr) && typeof(T) != typeof(UIntPtr);

            internal Node SortRange(TreeSpan span, IComparer<T> comparer)
            {
                if (span.Count < 32)
                    return Sort(span, comparer);

                bool primitiveDefault = HasPrimitiveOrdering && ReferenceEquals(comparer, Comparer<T>.Default);
                if (!IsFrozen && !primitiveDefault)
                {
                    // A comparison can throw after the writable sort has already moved items.
                    // Keep that path for builders that run user comparison code.
                    return Sort(span, comparer);
                }

                if (IsOrdered(span, comparer))
                    return this;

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
