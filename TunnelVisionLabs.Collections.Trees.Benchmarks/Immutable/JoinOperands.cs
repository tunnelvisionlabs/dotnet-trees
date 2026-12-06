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
        /// <param name="leftCount">The number of elements in the receiving list.</param>
        /// <param name="rightCount">The number of elements in the source list.</param>
        /// <param name="leftEdited">Whether the receiving list has a prior edit history.</param>
        /// <param name="rightEdited">Whether the source list has a prior edit history.</param>
        public JoinOperands(int leftCount, int rightCount, bool leftEdited = false, bool rightEdited = false)
        {
            _leftCount = leftCount;
            _rightCount = rightCount;
            _leftEdited = leftEdited;
            _rightEdited = rightEdited;
        }

        /// <summary>
        /// Returns an operand label with the receiver first and source second.
        /// </summary>
        /// <returns>The two counts, each prefixed with P for packed construction or E for prior edits.</returns>
        public override string ToString()
        {
            return FormattableString.Invariant($"{(_leftEdited ? 'E' : 'P')}{_leftCount}+{(_rightEdited ? 'E' : 'P')}{_rightCount}");
        }

        internal static void Verify<T>(IEnumerable<T> actual, IEnumerable<T> expected, string operation)
        {
            if (!actual.SequenceEqual(expected))
                throw new InvalidOperationException($"Unexpected elements in {operation}.");
        }

        internal (ImmutableTreeList<T> tree, ImmutableList<T> list, T[] values) CreateLeft<T>()
            => CreateOperand<T>(_leftCount, _leftEdited, firstValue: 0, seed: 112);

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
