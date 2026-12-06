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
    /// Compares inserting an existing immutable list at the front, middle, and end of a multilevel list.
    /// </summary>
    /// <remarks>
    /// Each builder invocation measures <c>ToBuilder()</c>, one range edit, and <c>ToImmutable()</c>.
    /// It starts from the same frozen receiver and source on every invocation. The immutable cases
    /// measure a single <c>InsertRange</c> call, including at the end where <c>AddRange</c> also applies.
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
        /// Gets or sets a value indicating whether both operands have undergone prior edits.
        /// </summary>
        /// <value><see langword="true"/> for edited operands, or <see langword="false"/> for packed operands.</value>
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

        /// <summary>Inserts at the front of the reference list.</summary>
        /// <returns>The resulting reference list.</returns>
        [BenchmarkCategory("InsertFront")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListInsertFront() => _listLeft.InsertRange(0, _listRight);

        /// <summary>Inserts at the front of the tree list.</summary>
        /// <returns>The resulting tree list.</returns>
        [BenchmarkCategory("InsertFront")]
        [Benchmark]
        public ImmutableTreeList<int> TreeInsertFront() => _treeLeft.InsertRange(0, _treeRight);

        /// <summary>Inserts at the middle of the reference list.</summary>
        /// <returns>The resulting reference list.</returns>
        [BenchmarkCategory("InsertMiddle")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListInsertMiddle() => _listLeft.InsertRange(_middleIndex, _listRight);

        /// <summary>Inserts at the middle of the tree list.</summary>
        /// <returns>The resulting tree list.</returns>
        [BenchmarkCategory("InsertMiddle")]
        [Benchmark]
        public ImmutableTreeList<int> TreeInsertMiddle() => _treeLeft.InsertRange(_middleIndex, _treeRight);

        /// <summary>Inserts at the end of the reference list.</summary>
        /// <returns>The resulting reference list.</returns>
        [BenchmarkCategory("InsertEnd")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListInsertEnd() => _listLeft.InsertRange(_endIndex, _listRight);

        /// <summary>Inserts at the end of the tree list.</summary>
        /// <returns>The resulting tree list.</returns>
        [BenchmarkCategory("InsertEnd")]
        [Benchmark]
        public ImmutableTreeList<int> TreeInsertEnd() => _treeLeft.InsertRange(_endIndex, _treeRight);

        /// <summary>Appends through a fresh reference builder and takes a snapshot.</summary>
        /// <returns>The published reference list.</returns>
        [BenchmarkCategory("BuilderAddRange")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderAddRange()
        {
            var builder = _listLeft.ToBuilder();
            builder.AddRange(_listRight);
            return builder.ToImmutable();
        }

        /// <summary>Appends through a fresh tree builder and takes a snapshot.</summary>
        /// <returns>The published tree list.</returns>
        [BenchmarkCategory("BuilderAddRange")]
        [Benchmark]
        public ImmutableTreeList<int> TreeBuilderAddRange()
        {
            var builder = _treeLeft.ToBuilder();
            builder.AddRange(_treeRight);
            return builder.ToImmutable();
        }

        /// <summary>Inserts at the front through a fresh reference builder and takes a snapshot.</summary>
        /// <returns>The published reference list.</returns>
        [BenchmarkCategory("BuilderInsertFront")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderInsertFront() => ListBuilderInsert(0);

        /// <summary>Inserts at the front through a fresh tree builder and takes a snapshot.</summary>
        /// <returns>The published tree list.</returns>
        [BenchmarkCategory("BuilderInsertFront")]
        [Benchmark]
        public ImmutableTreeList<int> TreeBuilderInsertFront() => TreeBuilderInsert(0);

        /// <summary>Inserts at the middle through a fresh reference builder and takes a snapshot.</summary>
        /// <returns>The published reference list.</returns>
        [BenchmarkCategory("BuilderInsertMiddle")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderInsertMiddle() => ListBuilderInsert(_middleIndex);

        /// <summary>Inserts at the middle through a fresh tree builder and takes a snapshot.</summary>
        /// <returns>The published tree list.</returns>
        [BenchmarkCategory("BuilderInsertMiddle")]
        [Benchmark]
        public ImmutableTreeList<int> TreeBuilderInsertMiddle() => TreeBuilderInsert(_middleIndex);

        /// <summary>Inserts at the end through a fresh reference builder and takes a snapshot.</summary>
        /// <returns>The published reference list.</returns>
        [BenchmarkCategory("BuilderInsertEnd")]
        [Benchmark(Baseline = true)]
        public ImmutableList<int> ListBuilderInsertEnd() => ListBuilderInsert(_endIndex);

        /// <summary>Inserts at the end through a fresh tree builder and takes a snapshot.</summary>
        /// <returns>The published tree list.</returns>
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
