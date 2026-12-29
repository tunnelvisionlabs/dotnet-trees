// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Diagnostics;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>Exposes the frozen tree operations used by immutable queues and stacks.</summary>
        /// <remarks>
        /// Only frozen roots may be published through this interface. Edits return a frozen root
        /// and preserve the original snapshot. The node types and their writable operations stay private.
        /// </remarks>
        internal interface ISequenceRoot
        {
            /// <summary>Gets a value indicating whether the sequence is empty.</summary>
            /// <value><see langword="true"/> if the sequence is empty, otherwise <see langword="false"/>.</value>
            bool IsEmpty { get; }

            /// <summary>Gets a read-only reference to the first element.</summary>
            /// <returns>A reference to the first element in this snapshot.</returns>
            /// <exception cref="InvalidOperationException">The sequence is empty.</exception>
            ref readonly T PeekRef();

            /// <summary>Appends an element to the queue.</summary>
            /// <param name="value">The element to enqueue.</param>
            /// <returns>The root of the resulting queue.</returns>
            /// <exception cref="OverflowException">The queue already contains <see cref="int.MaxValue"/> elements.</exception>
            ISequenceRoot Append(T value);

            /// <summary>Prepends an element to the stack.</summary>
            /// <param name="value">The element to push.</param>
            /// <returns>The root of the resulting stack.</returns>
            /// <exception cref="OverflowException">The stack already contains <see cref="int.MaxValue"/> elements.</exception>
            ISequenceRoot Prepend(T value);

            /// <summary>Removes the front element of the queue.</summary>
            /// <param name="value">Receives the removed element.</param>
            /// <returns>The root of the remaining queue.</returns>
            /// <exception cref="InvalidOperationException">The queue is empty.</exception>
            ISequenceRoot Dequeue(out T value);

            /// <summary>Removes the top element of the stack.</summary>
            /// <param name="value">Receives the removed element.</param>
            /// <returns>The root of the remaining stack.</returns>
            /// <exception cref="InvalidOperationException">The stack is empty.</exception>
            ISequenceRoot Pop(out T value);

            /// <summary>Checks the invariants of the frozen tree.</summary>
            /// <param name="rules">Additional validation rules to apply.</param>
            void Validate(ValidationRules rules);
        }

        /// <summary>Gets the frozen root shared by empty queues and stacks.</summary>
        /// <value>The empty tree with no elements.</value>
        internal static ISequenceRoot EmptySequenceRoot => Node.Empty;

        /// <summary>Builds a frozen root for a queue or stack without creating an intermediate list.</summary>
        /// <param name="items">The elements in enqueue or push order.</param>
        /// <param name="reverse"><see langword="true"/> for a stack, or <see langword="false"/> for a queue.</param>
        /// <returns>The packed root in enumeration order.</returns>
        internal static ISequenceRoot CreateSequenceRoot(ReadOnlySpan<T> items, bool reverse)
            => CreateRootFromSpan(items, reverse);

        private abstract partial class Node : ISequenceRoot
        {
            bool ISequenceRoot.IsEmpty => Count == 0;

            ref readonly T ISequenceRoot.PeekRef() => ref PeekFirst();

            ISequenceRoot ISequenceRoot.Append(T value) => Add(this, value, freeze: true);

            ISequenceRoot ISequenceRoot.Prepend(T value) => Insert(this, 0, value, freeze: true);

            ISequenceRoot ISequenceRoot.Dequeue(out T value) => RemoveFirst(out value);

            ISequenceRoot ISequenceRoot.Pop(out T value) => RemoveFirst(out value);

            void ISequenceRoot.Validate(ValidationRules rules) => ValidateRoot(rules);

            /// <summary>Checks that a published tree is frozen and has no redundant root level.</summary>
            /// <param name="rules">Additional validation rules to apply throughout the tree.</param>
            internal void ValidateRoot(ValidationRules rules)
            {
                Debug.Assert(IsFrozen, "An immutable root must be frozen.");
                Debug.Assert(this is not IndexNode index || index.NodeCount > 1, "A root with a single child must be collapsed.");
                Validate(rules, null);
            }

            private ref readonly T PeekFirst()
            {
                LeafNode leaf = FirstLeaf ?? throw new InvalidOperationException();
                return ref leaf.GetItemReference(0);
            }

            private Node RemoveFirst(out T value)
            {
                value = PeekFirst();
                return RemoveAt(this, 0, freeze: true);
            }
        }
    }
}
