// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Describes the sizes and edit histories of two independently constructed join operands.
    /// </summary>
    public readonly struct JoinOperands
    {
        private readonly int _leftCount;
        private readonly int _rightCount;
        private readonly bool _leftEdited;
        private readonly bool _rightEdited;

        /// <summary>
        /// Initializes a new instance of the <see cref="JoinOperands"/> struct.
        /// </summary>
        /// <param name="leftCount">The number of elements in the destination list.</param>
        /// <param name="rightCount">The number of elements in the source list.</param>
        /// <param name="leftEdited">
        /// <see langword="true"/> to edit the destination list before the benchmark, or <see langword="false"/>
        /// to use the packed list. The default is <see langword="false"/>.
        /// </param>
        /// <param name="rightEdited">
        /// <see langword="true"/> to edit the source list before the benchmark, or <see langword="false"/>
        /// to use the packed list. The default is <see langword="false"/>.
        /// </param>
        /// <remarks>
        /// For each nonempty list selected for editing, setup applies the same sequence of insertions and
        /// removals to both implementations, then restores the original elements in their original order.
        /// </remarks>
        public JoinOperands(int leftCount, int rightCount, bool leftEdited = false, bool rightEdited = false)
        {
            _leftCount = leftCount;
            _rightCount = rightCount;
            _leftEdited = leftEdited;
            _rightEdited = rightEdited;
        }

        /// <summary>
        /// Returns a label identifying the destination and source lists.
        /// </summary>
        /// <returns>
        /// The destination and source counts separated by <c>+</c>. Each count is prefixed with
        /// <c>P</c> for a packed list or <c>E</c> for a list selected for editing.
        /// </returns>
        public override string ToString()
        {
            return FormattableString.Invariant($"{(_leftEdited ? 'E' : 'P')}{_leftCount}+{(_rightEdited ? 'E' : 'P')}{_rightCount}");
        }

        /// <summary>
        /// Verifies that two sequences contain equal elements in the same order.
        /// </summary>
        /// <typeparam name="T">The type of the elements in the sequences.</typeparam>
        /// <param name="actual">The sequence produced by the operation.</param>
        /// <param name="expected">The sequence of expected elements.</param>
        /// <param name="operation">The name of the operation to include in the error message.</param>
        /// <exception cref="InvalidOperationException">
        /// The sequences differ in length or a pair of corresponding elements differs according to the default
        /// equality comparer for <typeparamref name="T"/>.
        /// </exception>
        internal static void Verify<T>(IEnumerable<T> actual, IEnumerable<T> expected, string operation)
        {
            if (!actual.SequenceEqual(expected))
                throw new InvalidOperationException($"Unexpected elements in {operation}.");
        }

        /// <summary>
        /// Creates the destination list for each implementation.
        /// </summary>
        /// <typeparam name="T">The element type used by the benchmark.</typeparam>
        /// <returns>
        /// A tuple containing the destination lists <c>tree</c> and <c>list</c> and an array
        /// <c>values</c> containing their expected elements in order.
        /// </returns>
        /// <exception cref="NotSupportedException">
        /// The list is nonempty and the benchmark cannot generate values of type <typeparamref name="T"/>.
        /// </exception>
        internal (ImmutableTreeList<T> tree, ImmutableList<T> list, T[] values) CreateLeft<T>()
            => CreateOperand<T>(_leftCount, _leftEdited, firstValue: 0, seed: 112);

        /// <summary>
        /// Creates the source list for each implementation.
        /// </summary>
        /// <typeparam name="T">The element type used by the benchmark.</typeparam>
        /// <returns>
        /// A tuple containing the source lists <c>tree</c> and <c>list</c> and an array
        /// <c>values</c> containing their expected elements in order.
        /// </returns>
        /// <exception cref="NotSupportedException">
        /// The list is nonempty and the benchmark cannot generate values of type <typeparamref name="T"/>.
        /// </exception>
        internal (ImmutableTreeList<T> tree, ImmutableList<T> list, T[] values) CreateRight<T>()
            => CreateOperand<T>(_rightCount, _rightEdited, firstValue: -_rightCount, seed: 113);

        private static (ImmutableTreeList<T> tree, ImmutableList<T> list, T[] values) CreateOperand<T>(int count, bool edited, int firstValue, int seed)
        {
            var values = new T[count];
            for (int i = 0; i < values.Length; i++)
                values[i] = PointEditData<T>.CreateValue(firstValue + i);

            var tree = ImmutableTreeList.CreateRange(values);
            var list = ImmutableList.CreateRange(values);
            if (!edited || count == 0)
                return (tree, list, values);

            var treeBuilder = tree.ToBuilder();
            var listBuilder = list.ToBuilder();
            var random = new Random(seed);
            int editPairs = Math.Max(4, count / 16);
            for (int i = 0; i < editPairs; i++)
            {
                int insert = random.Next(count + 1);
                int remove = random.Next(count + 1);
                T value = values[i % count];
                treeBuilder.Insert(insert, value);
                listBuilder.Insert(insert, value);
                treeBuilder.RemoveAt(remove);
                listBuilder.RemoveAt(remove);
            }

            // Restore the original sequence with replacements so the edit history changes the shape alone.
            for (int i = 0; i < values.Length; i++)
            {
                treeBuilder[i] = values[i];
                listBuilder[i] = values[i];
            }

            return (treeBuilder.ToImmutable(), listBuilder.ToImmutable(), values);
        }
    }
}
