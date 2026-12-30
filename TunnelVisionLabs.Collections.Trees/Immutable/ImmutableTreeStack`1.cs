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
        /// <summary>The empty stack.</summary>
        public static readonly ImmutableTreeStack<T> Empty = new ImmutableTreeStack<T>(ImmutableTreeList<T>.EmptySequenceRoot);

        private readonly ImmutableTreeList<T>.ISequenceRoot _root;

        private ImmutableTreeStack(ImmutableTreeList<T>.ISequenceRoot root)
        {
            _root = root;
        }

        /// <summary>Gets a value indicating whether the stack is empty.</summary>
        /// <value><see langword="true"/> if the stack is empty, otherwise <see langword="false"/>.</value>
        public bool IsEmpty
            => _root.IsEmpty;

        public ImmutableTreeStack<T> Clear()
            => Empty;

        /// <summary>Gets an enumerator over this stack in pop order.</summary>
        /// <returns>An enumerator over this snapshot.</returns>
        public Enumerator GetEnumerator()
            => new Enumerator(_root);

        /// <summary>Gets the element at the top of the stack without removing it.</summary>
        /// <returns>The top element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The stack is empty.</exception>
        public T Peek()
            => _root.PeekLastRef();

        /// <summary>Gets a read-only reference to the element at the top of the stack.</summary>
        /// <returns>A read-only reference to the top element in this snapshot.</returns>
        /// <exception cref="InvalidOperationException">The stack is empty.</exception>
        public ref readonly T PeekRef()
            => ref _root.PeekLastRef();

        public ImmutableTreeStack<T> Pop()
            => Pop(out _);

        /// <summary>Removes the element at the top of the stack.</summary>
        /// <param name="value">Receives the removed element.</param>
        /// <returns>The stack containing the remaining elements.</returns>
        /// <exception cref="InvalidOperationException">The stack is empty.</exception>
        public ImmutableTreeStack<T> Pop(out T value)
            => new ImmutableTreeStack<T>(_root.Pop(out value));

        /// <summary>Adds an element to the top of the stack.</summary>
        /// <param name="value">The element to push.</param>
        /// <returns>The stack containing the added element.</returns>
        /// <exception cref="OverflowException">The stack already contains <see cref="int.MaxValue"/> elements.</exception>
        public ImmutableTreeStack<T> Push(T value)
            => new ImmutableTreeStack<T>(_root.Append(value));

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

        /// <summary>Copies a span directly into the stack in push order.</summary>
        /// <param name="items">The elements in push order.</param>
        /// <returns>The stack or <see cref="Empty"/> if the span is empty.</returns>
        internal static ImmutableTreeStack<T> CreateFromSpan(ReadOnlySpan<T> items)
            => items.IsEmpty ? Empty : new ImmutableTreeStack<T>(ImmutableTreeList<T>.CreateSequenceRoot(items));

        /// <summary>Creates a stack from a sequence in push order.</summary>
        /// <param name="items">The elements to copy.</param>
        /// <returns>The stack or <see cref="Empty"/> if the sequence is empty.</returns>
        internal static ImmutableTreeStack<T> CreateFromRange(IEnumerable<T> items)
        {
            ImmutableTreeList<T>.ISequenceRoot root = ImmutableTreeList<T>.CreateSequenceRoot(items);
            return root == ImmutableTreeList<T>.EmptySequenceRoot ? Empty : new ImmutableTreeStack<T>(root);
        }

        internal void Validate(ValidationRules validationRules)
        {
            _root.Validate(validationRules);
        }
    }
}
