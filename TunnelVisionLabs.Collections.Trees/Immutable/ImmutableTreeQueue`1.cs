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

        // New items form a packed tree in enqueue order. Only the path to the oldest
        // item in the dequeue tree is reversed, so both edits act on the last leaf.
        private readonly ImmutableTreeList<T>.ISequenceRoot _enqueue;
        private readonly ImmutableTreeList<T>.ISequenceRoot _dequeue;

        private ImmutableTreeQueue(ImmutableTreeList<T>.ISequenceRoot enqueue)
            : this(enqueue, ImmutableTreeList<T>.EmptySequenceRoot)
        {
        }

        private ImmutableTreeQueue(ImmutableTreeList<T>.ISequenceRoot enqueue, ImmutableTreeList<T>.ISequenceRoot dequeue)
        {
            _enqueue = enqueue;
            _dequeue = dequeue;
        }

        /// <summary>Gets a value indicating whether the queue is empty.</summary>
        /// <value><see langword="true"/> if the queue is empty, otherwise <see langword="false"/>.</value>
        public bool IsEmpty
            => _dequeue == ImmutableTreeList<T>.EmptySequenceRoot && _enqueue == ImmutableTreeList<T>.EmptySequenceRoot;

        public ImmutableTreeQueue<T> Clear()
            => Empty;

        public ImmutableTreeQueue<T> Dequeue()
            => Dequeue(out _);

        /// <summary>Removes the element at the front of the queue.</summary>
        /// <param name="value">Receives the removed element.</param>
        /// <returns>The queue containing the remaining elements.</returns>
        /// <exception cref="InvalidOperationException">The queue is empty.</exception>
        public ImmutableTreeQueue<T> Dequeue(out T value)
        {
            if (_dequeue == ImmutableTreeList<T>.EmptySequenceRoot)
                return new ImmutableTreeQueue<T>(ImmutableTreeList<T>.EmptySequenceRoot, _enqueue.TransferAndDequeue(out value));

            return new ImmutableTreeQueue<T>(_enqueue, _dequeue.Dequeue(out value));
        }

        /// <summary>Adds an element to the back of the queue.</summary>
        /// <param name="value">The element to enqueue.</param>
        /// <returns>The queue containing the added element.</returns>
        /// <exception cref="OverflowException">The queue already contains <see cref="int.MaxValue"/> elements.</exception>
        public ImmutableTreeQueue<T> Enqueue(T value)
        {
            // Append checks the enqueue tree's own count.
            if (_dequeue != ImmutableTreeList<T>.EmptySequenceRoot)
                _ = checked(_enqueue.Count + _dequeue.Count + 1);

            return new ImmutableTreeQueue<T>(_enqueue.Append(value), _dequeue);
        }

        /// <summary>Gets an enumerator over this queue in dequeue order.</summary>
        /// <returns>An enumerator over this snapshot.</returns>
        public Enumerator GetEnumerator()
            => new Enumerator(_enqueue, _dequeue);

        /// <summary>Gets the element at the front of the queue without removing it.</summary>
        /// <returns>The first element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The queue is empty.</exception>
        public T Peek()
            => PeekRef();

        /// <summary>Gets a read-only reference to the element at the front of the queue.</summary>
        /// <returns>A read-only reference to the first element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The queue is empty.</exception>
        public ref readonly T PeekRef()
        {
            if (_dequeue == ImmutableTreeList<T>.EmptySequenceRoot)
                return ref _enqueue.PeekFirstRef();

            return ref _dequeue.PeekLastRef();
        }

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
            => items.IsEmpty ? Empty : new ImmutableTreeQueue<T>(ImmutableTreeList<T>.CreateSequenceRoot(items));

        /// <summary>Creates a queue from a sequence in enqueue order.</summary>
        /// <param name="items">The elements to copy.</param>
        /// <returns>The queue or <see cref="Empty"/> if the sequence is empty.</returns>
        internal static ImmutableTreeQueue<T> CreateFromRange(IEnumerable<T> items)
        {
            ImmutableTreeList<T>.ISequenceRoot root = ImmutableTreeList<T>.CreateSequenceRoot(items);
            return root == ImmutableTreeList<T>.EmptySequenceRoot ? Empty : new ImmutableTreeQueue<T>(root);
        }

        internal void Validate(ValidationRules validationRules)
        {
            _enqueue.Validate(validationRules | ValidationRules.RequirePacked);
            _dequeue.ValidateDequeue(validationRules | ValidationRules.RequirePacked);
        }
    }
}
