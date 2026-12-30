// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;

    public static class ImmutableTreeStack
    {
        public static ImmutableTreeStack<T> Create<T>()
            => ImmutableTreeStack<T>.Empty;

        public static ImmutableTreeStack<T> Create<T>(T item)
            => ImmutableTreeStack<T>.Empty.Push(item);

        /// <summary>Creates an immutable stack by pushing the array elements in order.</summary>
        /// <typeparam name="T">The type of element in the stack.</typeparam>
        /// <param name="items">The elements to copy, including any duplicates.</param>
        /// <returns>An empty stack or a stack with the last element on top.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        public static ImmutableTreeStack<T> Create<T>(params T[] items)
        {
            ArgumentNullException.ThrowIfNull(items);

            return ImmutableTreeStack<T>.CreateFromSpan(items);
        }

        /// <summary>Creates an immutable stack by pushing the span elements in order.</summary>
        /// <typeparam name="T">The type of element in the stack.</typeparam>
        /// <param name="items">The elements to copy, including any duplicates.</param>
        /// <returns>An empty stack or a stack with the last element on top.</returns>
        /// <remarks>
        /// Direct spans and collection expressions targeting <see cref="ImmutableTreeStack{T}"/> use this factory.
        /// The array overload takes precedence for expanded arguments and covariant arrays. This keeps
        /// expanded calls valid in expression trees and preserves null array validation in C# 14.
        /// </remarks>
        [OverloadResolutionPriority(-1)]
        public static ImmutableTreeStack<T> Create<T>(params ReadOnlySpan<T> items) => ImmutableTreeStack<T>.CreateFromSpan(items);

        /// <summary>Creates an immutable stack by pushing the elements in enumeration order.</summary>
        /// <typeparam name="T">The type of element in the stack.</typeparam>
        /// <param name="items">The elements to copy, including any duplicates.</param>
        /// <returns>An empty stack or a stack with the last element on top.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        /// <exception cref="OverflowException">The sequence contains more than <see cref="int.MaxValue"/> elements.</exception>
        public static ImmutableTreeStack<T> CreateRange<T>(IEnumerable<T> items)
            => ImmutableTreeStack<T>.CreateFromRange(items);
    }
}
