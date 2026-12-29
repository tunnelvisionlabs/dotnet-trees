// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Compares the performance of <c>AddRange</c> on <see cref="ImmutableList{T}"/> and
    /// <see cref="ImmutableTreeList{T}"/> for lists of different sizes and edit histories.
    /// </summary>
    /// <remarks>
    /// Each invocation appends the same source list to the same destination list. Setup creates
    /// the lists, applies any edits, and verifies the results before timing begins. Packed and
    /// edited lists of the same size contain the same elements in both implementations.
    /// The benchmarks cover all combinations of sizes and edit histories defined for integers
    /// and a subset of those combinations for strings and 32-byte tuples.
    /// </remarks>
    /// <typeparam name="T">The element type of both operands.</typeparam>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    [JsonExporterAttribute.Brief]
    public class ImmutableTreeListJoin<T>
    {
        private ImmutableTreeList<T> _treeLeft = ImmutableTreeList<T>.Empty;
        private ImmutableTreeList<T> _treeRight = ImmutableTreeList<T>.Empty;
        private ImmutableList<T> _listLeft = ImmutableList<T>.Empty;
        private ImmutableList<T> _listRight = ImmutableList<T>.Empty;

        /// <summary>
        /// Gets or sets the operand pair used in the benchmark.
        /// </summary>
        /// <value>The sizes and edit histories of the destination and source lists.</value>
        [ParamsSource(nameof(OperandPairs))]
        public JoinOperands Operands
        {
            get;
            set;
        }

        /// <summary>
        /// Gets the representative operand pairs for this element type.
        /// </summary>
        /// <value>Pairs of small and large lists with equal or unequal element counts.</value>
        public IEnumerable<JoinOperands> OperandPairs
        {
            get
            {
                yield return new JoinOperands(8, 8);
                yield return new JoinOperands(65_536, 65_536);
                yield return new JoinOperands(65_536, 65_536, leftEdited: true, rightEdited: true);
                yield return new JoinOperands(7, 65_536);

                if (typeof(T) == typeof(int))
                {
                    // Two partial leaves that fit in one leaf or need two leaves.
                    yield return new JoinOperands(3, 4);
                    yield return new JoinOperands(5, 5);

                    // Full trees at increasing heights, followed by a partially filled right edge.
                    yield return new JoinOperands(64, 64);
                    yield return new JoinOperands(512, 512);
                    yield return new JoinOperands(4_096, 4_096);
                    yield return new JoinOperands(4_099, 4_099);
                    yield return new JoinOperands(4_099, 4_099, leftEdited: true, rightEdited: true);

                    // Hold result size constant while reversing which operand contributes most of it.
                    yield return new JoinOperands(65_536, 7);
                    yield return new JoinOperands(512, 65_536);
                    yield return new JoinOperands(65_536, 512);
                    yield return new JoinOperands(512, 65_536, leftEdited: true, rightEdited: true);
                    yield return new JoinOperands(65_536, 512, leftEdited: true, rightEdited: true);

                    yield return new JoinOperands(65_536, 65_536, rightEdited: true);
                    yield return new JoinOperands(65_536, 65_536, leftEdited: true);
                    yield return new JoinOperands(0, 65_536);
                    yield return new JoinOperands(65_536, 0);
                }
            }
        }

        /// <summary>
        /// Creates the lists and verifies the concatenated elements and the contents of the original lists.
        /// </summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            (_treeLeft, _listLeft, T[] leftValues) = Operands.CreateLeft<T>();
            (_treeRight, _listRight, T[] rightValues) = Operands.CreateRight<T>();

            IEnumerable<T> expected = leftValues.Concat(rightValues);
            JoinOperands.Verify(JoinImmutableList(), expected, nameof(JoinImmutableList));
            JoinOperands.Verify(JoinImmutableTreeList(), expected, nameof(JoinImmutableTreeList));
            JoinOperands.Verify(_listLeft, leftValues, "reference receiver snapshot");
            JoinOperands.Verify(_listRight, rightValues, "reference source snapshot");
            JoinOperands.Verify(_treeLeft, leftValues, "tree receiver snapshot");
            JoinOperands.Verify(_treeRight, rightValues, "tree source snapshot");
        }

        /// <summary>
        /// Appends the elements of the source list to the destination <see cref="ImmutableList{T}"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [Benchmark(Baseline = true)]
        public ImmutableList<T> JoinImmutableList() => _listLeft.AddRange(_listRight);

        /// <summary>
        /// Appends the elements of the source list to the destination <see cref="ImmutableTreeList{T}"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [Benchmark]
        public ImmutableTreeList<T> JoinImmutableTreeList() => _treeLeft.AddRange(_treeRight);
    }
}
