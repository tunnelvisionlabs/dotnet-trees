// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;

    public static class ImmutableTreeQueue
    {
        public static ImmutableTreeQueue<T> Create<T>()
            => ImmutableTreeQueue<T>.Empty;

        public static ImmutableTreeQueue<T> Create<T>(T item)
            => ImmutableTreeQueue<T>.Empty.Enqueue(item);

        /// <summary>Creates an immutable queue by enqueuing the array elements in order.</summary>
        /// <typeparam name="T">The type of element in the queue.</typeparam>
        /// <param name="items">The elements to copy, including any duplicates.</param>
        /// <returns>An empty queue or a queue with the first element at the front.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        public static ImmutableTreeQueue<T> Create<T>(params T[] items)
        {
            ArgumentNullException.ThrowIfNull(items);

            return ImmutableTreeQueue<T>.CreateFromSpan(items);
        }

        /// <summary>Creates an immutable queue by enqueuing the span elements in order.</summary>
        /// <typeparam name="T">The type of element in the queue.</typeparam>
        /// <param name="items">The elements to copy, including any duplicates.</param>
        /// <returns>An empty queue or a queue with the first element at the front.</returns>
        /// <remarks>
        /// Direct spans and collection expressions targeting <see cref="ImmutableTreeQueue{T}"/> use this factory.
        /// The array overload takes precedence for expanded arguments and covariant arrays. This keeps
        /// expanded calls valid in expression trees and preserves null array validation in C# 14.
        /// </remarks>
        [OverloadResolutionPriority(-1)]
        public static ImmutableTreeQueue<T> Create<T>(params ReadOnlySpan<T> items) => ImmutableTreeQueue<T>.CreateFromSpan(items);

        /// <summary>Creates an immutable queue by enqueuing the elements in enumeration order.</summary>
        /// <typeparam name="T">The type of element in the queue.</typeparam>
        /// <param name="items">The elements to copy, including any duplicates.</param>
        /// <returns>An empty queue or a queue with the first element at the front.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        /// <exception cref="OverflowException">The sequence contains more than <see cref="int.MaxValue"/> elements.</exception>
        public static ImmutableTreeQueue<T> CreateRange<T>(IEnumerable<T> items)
            => ImmutableTreeQueue<T>.CreateFromRange(items);
    }
}
