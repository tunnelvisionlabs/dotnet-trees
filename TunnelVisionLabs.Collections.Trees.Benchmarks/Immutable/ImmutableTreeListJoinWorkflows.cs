// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using BenchmarkDotNet.Configs;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Compares the performance of range insertions at the beginning, in the middle, and at the end
    /// of an immutable list or its builder.
    /// </summary>
    /// <remarks>
    /// Each invocation starts with the same immutable destination and source lists. The immutable list
    /// benchmarks measure a single call to <c>InsertRange</c>. The builder benchmarks include
    /// <c>ToBuilder()</c>, one call to <c>AddRange</c> or <c>InsertRange</c>, and <c>ToImmutable()</c>.
    /// </remarks>
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByJob)]
    [JsonExporterAttribute.Brief]
    public class ImmutableTreeListJoinWorkflows
    {
        private ImmutableTreeList<int> _treeLeft = ImmutableTreeList<int>.Empty;
        private ImmutableTreeList<int> _treeRight = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _listLeft = ImmutableList<int>.Empty;
        private ImmutableList<int> _listRight = ImmutableList<int>.Empty;
        private int _middleIndex;
        private int _endIndex;

        /// <summary>
        /// Gets or sets a value indicating whether to edit both lists before the benchmark.
        /// </summary>
        /// <value><see langword="true"/> to edit both lists, or <see langword="false"/> to use packed lists.</value>
        [Params(false, true)]
        public bool Edited
        {
            get;
            set;
        }

        /// <summary>
        /// Prepares the operands and verifies the values produced by each measured operation.
        /// </summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            var operands = new JoinOperands(4_099, 2_051, leftEdited: Edited, rightEdited: Edited);
            (_treeLeft, _listLeft, int[] leftValues) = operands.CreateLeft<int>();
            (_treeRight, _listRight, int[] rightValues) = operands.CreateRight<int>();
            _endIndex = leftValues.Length;
            _middleIndex = _endIndex / 2;

            IEnumerable<int> front = rightValues.Concat(leftValues);
            IEnumerable<int> middle = leftValues.Take(_middleIndex).Concat(rightValues).Concat(leftValues.Skip(_middleIndex));
            IEnumerable<int> end = leftValues.Concat(rightValues);

            JoinOperands.Verify(ListInsertFront(), front, nameof(ListInsertFront));
            JoinOperands.Verify(TreeInsertFront(), front, nameof(TreeInsertFront));
            JoinOperands.Verify(ListInsertMiddle(), middle, nameof(ListInsertMiddle));
            JoinOperands.Verify(TreeInsertMiddle(), middle, nameof(TreeInsertMiddle));
            JoinOperands.Verify(ListInsertEnd(), end, nameof(ListInsertEnd));
            JoinOperands.Verify(TreeInsertEnd(), end, nameof(TreeInsertEnd));
            JoinOperands.Verify(ListBuilderAddRange(), end, nameof(ListBuilderAddRange));
            JoinOperands.Verify(TreeBuilderAddRange(), end, nameof(TreeBuilderAddRange));
            JoinOperands.Verify(ListBuilderInsertFront(), front, nameof(ListBuilderInsertFront));
            JoinOperands.Verify(TreeBuilderInsertFront(), front, nameof(TreeBuilderInsertFront));
            JoinOperands.Verify(ListBuilderInsertMiddle(), middle, nameof(ListBuilderInsertMiddle));
            JoinOperands.Verify(TreeBuilderInsertMiddle(), middle, nameof(TreeBuilderInsertMiddle));
            JoinOperands.Verify(ListBuilderInsertEnd(), end, nameof(ListBuilderInsertEnd));
            JoinOperands.Verify(TreeBuilderInsertEnd(), end, nameof(TreeBuilderInsertEnd));
            JoinOperands.Verify(_listLeft, leftValues, "reference receiver snapshot");
            JoinOperands.Verify(_listRight, rightValues, "reference source snapshot");
            JoinOperands.Verify(_treeLeft, leftValues, "tree receiver snapshot");
            JoinOperands.Verify(_treeRight, rightValues, "tree source snapshot");
        }

        /// <summary>
        /// Inserts the source elements at the beginning of the destination <see cref="ImmutableList{T}"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("InsertFront")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListInsertFront() => _listLeft.InsertRange(0, _listRight);

        /// <summary>
        /// Inserts the source elements at the beginning of the destination <see cref="ImmutableTreeList{T}"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("InsertFront")]
        [Benchmark]
        public ImmutableTreeList<int> TreeInsertFront() => _treeLeft.InsertRange(0, _treeRight);

        /// <summary>Inserts the source elements in the middle of the destination <see cref="ImmutableList{T}"/>.</summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("InsertMiddle")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListInsertMiddle() => _listLeft.InsertRange(_middleIndex, _listRight);

        /// <summary>
        /// Inserts the source elements in the middle of the destination <see cref="ImmutableTreeList{T}"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("InsertMiddle")]
        [Benchmark]
        public ImmutableTreeList<int> TreeInsertMiddle() => _treeLeft.InsertRange(_middleIndex, _treeRight);

        /// <summary>Inserts the source elements at the end of the destination <see cref="ImmutableList{T}"/>.</summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("InsertEnd")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListInsertEnd() => _listLeft.InsertRange(_endIndex, _listRight);

        /// <summary>
        /// Inserts the source elements at the end of the destination <see cref="ImmutableTreeList{T}"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("InsertEnd")]
        [Benchmark]
        public ImmutableTreeList<int> TreeInsertEnd() => _treeLeft.InsertRange(_endIndex, _treeRight);

        /// <summary>Appends the source elements to a new <see cref="ImmutableList{T}.Builder"/>.</summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderAddRange")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderAddRange()
        {
            var builder = _listLeft.ToBuilder();
            builder.AddRange(_listRight);
            return builder.ToImmutable();
        }

        /// <summary>Appends the source elements to a new <see cref="ImmutableTreeList{T}.Builder"/>.</summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderAddRange")]
        [Benchmark]
        public ImmutableTreeList<int> TreeBuilderAddRange()
        {
            var builder = _treeLeft.ToBuilder();
            builder.AddRange(_treeRight);
            return builder.ToImmutable();
        }

        /// <summary>
        /// Inserts the source elements at the beginning of a new <see cref="ImmutableList{T}.Builder"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderInsertFront")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderInsertFront() => ListBuilderInsert(0);

        /// <summary>
        /// Inserts the source elements at the beginning of a new <see cref="ImmutableTreeList{T}.Builder"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderInsertFront")]
        [Benchmark]
        public ImmutableTreeList<int> TreeBuilderInsertFront() => TreeBuilderInsert(0);

        /// <summary>Inserts the source elements in the middle of a new <see cref="ImmutableList{T}.Builder"/>.</summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderInsertMiddle")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderInsertMiddle() => ListBuilderInsert(_middleIndex);

        /// <summary>
        /// Inserts the source elements in the middle of a new <see cref="ImmutableTreeList{T}.Builder"/>.
        /// </summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderInsertMiddle")]
        [Benchmark]
        public ImmutableTreeList<int> TreeBuilderInsertMiddle() => TreeBuilderInsert(_middleIndex);

        /// <summary>Inserts the source elements at the end of a new <see cref="ImmutableList{T}.Builder"/>.</summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderInsertEnd")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderInsertEnd() => ListBuilderInsert(_endIndex);

        /// <summary>Inserts the source elements at the end of a new <see cref="ImmutableTreeList{T}.Builder"/>.</summary>
        /// <returns>The resulting immutable list.</returns>
        [BenchmarkCategory("BuilderInsertEnd")]
        [Benchmark]
        public ImmutableTreeList<int> TreeBuilderInsertEnd() => TreeBuilderInsert(_endIndex);

        private ImmutableList<int> ListBuilderInsert(int index)
        {
            var builder = _listLeft.ToBuilder();
            builder.InsertRange(index, _listRight);
            return builder.ToImmutable();
        }

        private ImmutableTreeList<int> TreeBuilderInsert(int index)
        {
            var builder = _treeLeft.ToBuilder();
            builder.InsertRange(index, _treeRight);
            return builder.ToImmutable();
        }
    }
}
