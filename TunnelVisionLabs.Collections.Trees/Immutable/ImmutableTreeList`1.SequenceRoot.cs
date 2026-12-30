// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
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

            /// <summary>Gets the number of items in this tree.</summary>
            /// <value>The count used to check the combined capacity of both queue roots.</value>
            int Count { get; }

            /// <summary>Gets a read-only reference to the first element.</summary>
            /// <returns>A reference to the first element in this snapshot.</returns>
            /// <exception cref="InvalidOperationException">The sequence is empty.</exception>
            ref readonly T PeekFirstRef();

            /// <summary>Gets a read-only reference to the last element.</summary>
            /// <returns>A reference to the last element in this snapshot.</returns>
            /// <exception cref="InvalidOperationException">The sequence is empty.</exception>
            ref readonly T PeekLastRef();

            /// <summary>Appends an element to the sequence.</summary>
            /// <param name="value">The element to enqueue or push.</param>
            /// <returns>The root of the resulting sequence.</returns>
            /// <exception cref="OverflowException">The sequence already contains <see cref="int.MaxValue"/> elements.</exception>
            ISequenceRoot Append(T value);

            /// <summary>Transfers a packed enqueue tree to dequeue order and removes its first item.</summary>
            /// <param name="value">Receives the removed element.</param>
            /// <returns>The remaining tree with a reversed path to the next item.</returns>
            /// <exception cref="InvalidOperationException">The tree is empty.</exception>
            ISequenceRoot TransferAndDequeue(out T value);

            /// <summary>Removes the front element of a tree already prepared for dequeue.</summary>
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

            /// <summary>Checks a dequeue tree and its untouched forward subtrees.</summary>
            /// <param name="rules">The validation rules for the packed subtrees.</param>
            void ValidateDequeue(ValidationRules rules);
        }

        /// <summary>Gets the frozen root shared by empty queues and stacks.</summary>
        /// <value>The empty tree with no elements.</value>
        internal static ISequenceRoot EmptySequenceRoot => Node.Empty;

        /// <summary>Builds a frozen root for a queue or stack without creating an intermediate list.</summary>
        /// <param name="items">The elements in enqueue or push order.</param>
        /// <returns>The packed root in input order.</returns>
        internal static ISequenceRoot CreateSequenceRoot(ReadOnlySpan<T> items)
            => CreateRootFromSpan(items);

        /// <summary>Builds a frozen root from a sequence in enqueue or push order.</summary>
        /// <param name="items">The elements to copy in enumeration order.</param>
        /// <returns>The packed root, or <see cref="EmptySequenceRoot"/> for an empty sequence.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="items"/> is <see langword="null"/>.</exception>
        /// <exception cref="OverflowException">The sequence contains more than <see cref="int.MaxValue"/> elements.</exception>
        internal static ISequenceRoot CreateSequenceRoot(IEnumerable<T> items)
        {
            ArgumentNullException.ThrowIfNull(items);

            if (items is T[] array)
                return array.Length == 0 ? Node.Empty : CreateRootFromSpan(array);

            // Even an immutable list can have partially filled interior pages. Queue transfer requires packed pages.
            return CreateRootFromEnumerable(items);
        }

        private abstract partial class Node : ISequenceRoot
        {
            bool ISequenceRoot.IsEmpty => Count == 0;

            int ISequenceRoot.Count => Count;

            ref readonly T ISequenceRoot.PeekFirstRef() => ref PeekFirst();

            ref readonly T ISequenceRoot.PeekLastRef() => ref PeekLast();

            ISequenceRoot ISequenceRoot.Append(T value) => Add(this, value, freeze: true);

            ISequenceRoot ISequenceRoot.Pop(out T value)
            {
                value = PeekLast();
                return RemoveAt(this, Count - 1, freeze: true);
            }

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

            private ref readonly T PeekLast()
            {
                Node node = this;
                while (node is IndexNode page)
                    node = page.ChildAt(page.NodeCount - 1);

                if (node is not LeafNode leaf)
                    throw new InvalidOperationException();

                return ref leaf.GetItemReference(leaf.Count - 1);
            }
        }
    }
}
