// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Measures short, whole-list, and interior reversals.</summary>
    /// <typeparam name="T">The element type of the two collections.</typeparam>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    [JsonExporterAttribute.Brief]
    public class RangeReversal<T>
    {
        private const int Count = 4_099;
        private ImmutableTreeList<T> _tree = ImmutableTreeList<T>.Empty;
        private ImmutableList<T> _list = ImmutableList<T>.Empty;
        private int _start;
        private int _count;
        private T _replacement = default!;

        /// <summary>Gets or sets the range and receiver workflow.</summary>
        /// <value>The reversal case to measure.</value>
        [Params("ShortInLeaf", "ShortCrossLeaf", "CrossLeaf15", "CrossLeaf16", "CrossLeaf17", "WholeOdd", "InteriorEven", "BuilderPublished", "BuilderEdited")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Builds comparable inputs and verifies the complete result.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            T[] values = PointEditData<T>.CreateValues(Count);
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            _replacement = PointEditData<T>.CreateValue(-1);
            if (Scenario == "InteriorEven" || Scenario == "BuilderEdited")
            {
                for (int i = 0; i < 64; i++)
                {
                    int position = i * 17;
                    _tree = _tree.Insert(position, _replacement).RemoveAt(position + 1);
                    _list = _list.Insert(position, _replacement).RemoveAt(position + 1);
                    values[position] = _replacement;
                }
            }

            (_start, _count) = Scenario switch
            {
                "ShortInLeaf" => (1, 4),
                "ShortCrossLeaf" => (7, 6),
                "CrossLeaf15" => (7, 15),
                "CrossLeaf16" => (7, 16),
                "CrossLeaf17" => (7, 17),
                "WholeOdd" => (0, Count),
                _ => (37, Count - 57),
            };
            if (Scenario == "BuilderEdited")
                values[0] = _replacement;

            Array.Reverse(values, _start, _count);
            JoinOperands.Verify(Tree(), values, nameof(Tree));
            JoinOperands.Verify(Reference(), values, nameof(Reference));
        }

        /// <summary>Reverses the selected range of a tree.</summary>
        /// <returns>The published reversal.</returns>
        [Benchmark]
        public ImmutableTreeList<T> Tree()
        {
            if (Scenario == "WholeOdd")
                return _tree.Reverse();
            if (Scenario != "BuilderPublished" && Scenario != "BuilderEdited")
                return _tree.Reverse(_start, _count);

            var builder = _tree.ToBuilder();
            if (Scenario == "BuilderEdited")
                builder[0] = _replacement;

            builder.Reverse(_start, _count);
            return builder.ToImmutable();
        }

        /// <summary>Reverses the selected range of the reference.</summary>
        /// <returns>The published reversal.</returns>
        [Benchmark(Baseline = true)]
        public ImmutableList<T> Reference()
        {
            if (Scenario == "WholeOdd")
                return _list.Reverse();
            if (Scenario != "BuilderPublished" && Scenario != "BuilderEdited")
                return _list.Reverse(_start, _count);

            var builder = _list.ToBuilder();
            if (Scenario == "BuilderEdited")
                builder[0] = _replacement;

            builder.Reverse(_start, _count);
            return builder.ToImmutable();
        }
    }
}
