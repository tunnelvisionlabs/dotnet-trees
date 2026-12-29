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
        public static readonly ImmutableTreeQueue<T> Empty = new ImmutableTreeQueue<T>(ImmutableTreeList<T>.Empty);

        private readonly ImmutableTreeList<T> _treeList;

        private ImmutableTreeQueue(ImmutableTreeList<T> treeList)
        {
            _treeList = treeList;
        }

        public bool IsEmpty
            => _treeList.IsEmpty;

        public ImmutableTreeQueue<T> Clear()
            => Empty;

        public ImmutableTreeQueue<T> Dequeue()
            => Dequeue(out _);

        public ImmutableTreeQueue<T> Dequeue(out T value)
        {
            if (IsEmpty)
                throw new InvalidOperationException();

            value = _treeList[0];
            return new ImmutableTreeQueue<T>(_treeList.RemoveAt(0));
        }

        public ImmutableTreeQueue<T> Enqueue(T value)
            => new ImmutableTreeQueue<T>(_treeList.Add(value));

        public Enumerator GetEnumerator()
            => new Enumerator(_treeList.GetEnumerator());

        public T Peek()
        {
            if (IsEmpty)
                throw new InvalidOperationException();

            return _treeList[0];
        }

        /// <summary>Gets a read-only reference to the element at the front of the queue.</summary>
        /// <returns>A read-only reference to the first element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The queue is empty.</exception>
        public ref readonly T PeekRef()
        {
            if (IsEmpty)
                throw new InvalidOperationException();

            return ref _treeList.ItemRef(0);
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
            => items.IsEmpty ? Empty : new ImmutableTreeQueue<T>(ImmutableTreeList<T>.CreateFromSpan(items));

        internal void Validate(ValidationRules validationRules)
        {
            _treeList.Validate(validationRules);
        }
    }
}
