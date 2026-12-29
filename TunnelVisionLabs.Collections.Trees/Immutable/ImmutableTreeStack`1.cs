// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Runtime.CompilerServices;

    [CollectionBuilder(typeof(ImmutableTreeStack), nameof(ImmutableTreeStack.Create))]
    public sealed partial class ImmutableTreeStack<T> : IImmutableStack<T>
    {
        public static readonly ImmutableTreeStack<T> Empty = new ImmutableTreeStack<T>(ImmutableTreeList<T>.Empty);

        private readonly ImmutableTreeList<T> _treeList;

        private ImmutableTreeStack(ImmutableTreeList<T> treeList)
        {
            _treeList = treeList;
        }

        public bool IsEmpty
            => _treeList.IsEmpty;

        public ImmutableTreeStack<T> Clear()
            => Empty;

        public Enumerator GetEnumerator()
            => new Enumerator(_treeList.GetEnumerator());

        public T Peek()
        {
            if (IsEmpty)
                throw new InvalidOperationException();

            return _treeList[0];
        }

        /// <summary>Gets a read-only reference to the element at the top of the stack.</summary>
        /// <returns>A read-only reference to the top element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The stack is empty.</exception>
        public ref readonly T PeekRef()
        {
            if (IsEmpty)
                throw new InvalidOperationException();

            return ref _treeList.ItemRef(0);
        }

        public ImmutableTreeStack<T> Pop()
            => Pop(out _);

        public ImmutableTreeStack<T> Pop(out T value)
        {
            if (IsEmpty)
                throw new InvalidOperationException();

            value = _treeList[0];
            return new ImmutableTreeStack<T>(_treeList.RemoveAt(0));
        }

        public ImmutableTreeStack<T> Push(T value)
            => new ImmutableTreeStack<T>(_treeList.Insert(0, value));

        IImmutableStack<T> IImmutableStack<T>.Clear()
            => Clear();

        IImmutableStack<T> IImmutableStack<T>.Pop()
            => Pop();

        IImmutableStack<T> IImmutableStack<T>.Push(T value)
            => Push(value);

        IEnumerator<T> IEnumerable<T>.GetEnumerator()
            => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => GetEnumerator();

        /// <summary>Copies a span directly into the stack in last-in, first-out order.</summary>
        /// <param name="items">The elements in push order.</param>
        /// <returns>The stack or <see cref="Empty"/> if the span is empty.</returns>
        internal static ImmutableTreeStack<T> CreateFromSpan(ReadOnlySpan<T> items)
            => items.IsEmpty ? Empty : new ImmutableTreeStack<T>(ImmutableTreeList<T>.CreateFromSpan(items, reverse: true));

        internal void Validate(ValidationRules validationRules)
        {
            _treeList.Validate(validationRules);
        }
    }
}
