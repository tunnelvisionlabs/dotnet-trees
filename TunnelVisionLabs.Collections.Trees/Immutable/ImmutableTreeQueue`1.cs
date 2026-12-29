// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Runtime.CompilerServices;

    [CollectionBuilder(typeof(ImmutableTreeQueue), nameof(ImmutableTreeQueue.Create))]
    public sealed partial class ImmutableTreeQueue<T> : IImmutableQueue<T>
    {
        /// <summary>The empty queue.</summary>
        public static readonly ImmutableTreeQueue<T> Empty = new ImmutableTreeQueue<T>(ImmutableTreeList<T>.EmptySequenceRoot);

        private readonly ImmutableTreeList<T>.ISequenceRoot _root;

        private ImmutableTreeQueue(ImmutableTreeList<T>.ISequenceRoot root)
        {
            _root = root;
        }

        /// <summary>Gets a value indicating whether the queue is empty.</summary>
        /// <value><see langword="true"/> if the queue is empty, otherwise <see langword="false"/>.</value>
        public bool IsEmpty
            => _root.IsEmpty;

        public ImmutableTreeQueue<T> Clear()
            => Empty;

        public ImmutableTreeQueue<T> Dequeue()
            => Dequeue(out _);

        /// <summary>Removes the element at the front of the queue.</summary>
        /// <param name="value">Receives the removed element.</param>
        /// <returns>The queue containing the remaining elements.</returns>
        /// <exception cref="InvalidOperationException">The queue is empty.</exception>
        public ImmutableTreeQueue<T> Dequeue(out T value)
            => new ImmutableTreeQueue<T>(_root.Dequeue(out value));

        /// <summary>Adds an element to the back of the queue.</summary>
        /// <param name="value">The element to enqueue.</param>
        /// <returns>The queue containing the added element.</returns>
        /// <exception cref="OverflowException">The queue already contains <see cref="int.MaxValue"/> elements.</exception>
        public ImmutableTreeQueue<T> Enqueue(T value)
            => new ImmutableTreeQueue<T>(_root.Append(value));

        /// <summary>Gets an enumerator over this queue in dequeue order.</summary>
        /// <returns>An enumerator over this snapshot.</returns>
        public Enumerator GetEnumerator()
            => new Enumerator(_root);

        /// <summary>Gets the element at the front of the queue without removing it.</summary>
        /// <returns>The first element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The queue is empty.</exception>
        public T Peek()
            => _root.PeekRef();

        /// <summary>Gets a read-only reference to the element at the front of the queue.</summary>
        /// <returns>A read-only reference to the first element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The queue is empty.</exception>
        public ref readonly T PeekRef()
            => ref _root.PeekRef();

        IImmutableQueue<T> IImmutableQueue<T>.Clear()
            => Clear();

        IImmutableQueue<T> IImmutableQueue<T>.Dequeue()
            => Dequeue();

        IImmutableQueue<T> IImmutableQueue<T>.Enqueue(T value)
            => Enqueue(value);

        IEnumerator<T> IEnumerable<T>.GetEnumerator()
            => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();

        /// <summary>Copies a span directly into the queue in first-in, first-out order.</summary>
        /// <param name="items">The elements in enqueue order.</param>
        /// <returns>The queue or <see cref="Empty"/> if the span is empty.</returns>
        internal static ImmutableTreeQueue<T> CreateFromSpan(ReadOnlySpan<T> items)
            => items.IsEmpty ? Empty : new ImmutableTreeQueue<T>(ImmutableTreeList<T>.CreateSequenceRoot(items, reverse: false));

        internal void Validate(ValidationRules validationRules)
        {
            _root.Validate(validationRules);
        }
    }
}
