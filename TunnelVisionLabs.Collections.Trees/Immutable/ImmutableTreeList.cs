// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;

    public static class ImmutableTreeList
    {
        public static ImmutableTreeList<T> Create<T>() => ImmutableTreeList<T>.Empty;

        public static ImmutableTreeList<T> Create<T>(T item) => ImmutableTreeList<T>.Empty.Add(item);

        public static ImmutableTreeList<T> Create<T>(params T[] items) => ImmutableTreeList<T>.Empty.AddRange(items);

        /// <summary>Creates an immutable list by copying the elements of a span in order.</summary>
        /// <typeparam name="T">The type of element in the list.</typeparam>
        /// <param name="items">The elements to copy, including any duplicates.</param>
        /// <returns>An immutable snapshot of the elements, or an empty list if the span is empty.</returns>
        /// <remarks>
        /// Direct spans and collection expressions targeting <see cref="ImmutableTreeList{T}"/> use this factory.
        /// The array overload takes precedence for expanded arguments and covariant arrays. This keeps
        /// expanded calls valid in expression trees and preserves null array validation in C# 14.
        /// </remarks>
        [OverloadResolutionPriority(-1)]
        public static ImmutableTreeList<T> Create<T>(params ReadOnlySpan<T> items) => ImmutableTreeList<T>.CreateFromSpan(items);

        public static ImmutableTreeList<T>.Builder CreateBuilder<T>() => Create<T>().ToBuilder();

        public static ImmutableTreeList<T> CreateRange<T>(IEnumerable<T> items) => ImmutableTreeList<T>.Empty.AddRange(items);

        public static ImmutableTreeList<T> ToImmutableTreeList<T>(this IEnumerable<T> source)
        {
            if (source is ImmutableTreeList<T> existingList)
                return existingList;

            return ImmutableTreeList<T>.Empty.AddRange(source);
        }

        /// <summary>Gets an immutable snapshot of the builder's current contents.</summary>
        /// <typeparam name="TSource">The type of element in the builder.</typeparam>
        /// <param name="builder">The builder whose elements form the snapshot.</param>
        /// <returns>
        /// The same list as <see cref="ImmutableTreeList{TSource}.Builder.ToImmutable"/>. Repeated
        /// calls reuse the snapshot until the builder changes.
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
        public static ImmutableTreeList<TSource> ToImmutableTreeList<TSource>(this ImmutableTreeList<TSource>.Builder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            return builder.ToImmutable();
        }
    }
}
