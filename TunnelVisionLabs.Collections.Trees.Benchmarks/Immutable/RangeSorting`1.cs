// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Measures sorting across range sizes, input orders, and builder states.</summary>
    /// <typeparam name="T">The element type of the two collections.</typeparam>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    [JsonExporterAttribute.Brief]
    public class RangeSorting<T>
    {
        private const int LargeCount = 2_049;
        private static readonly Comparison<T> DescendingComparison = (left, right) => Comparer<T>.Default.Compare(right, left);
        private static readonly IComparer<T> DescendingComparer = Comparer<T>.Create(DescendingComparison);

        private ImmutableTreeList<T> _tree = ImmutableTreeList<T>.Empty;
        private ImmutableList<T> _list = ImmutableList<T>.Empty;
        private int _start;
        private int _count;
        private T _replacement = default!;

        /// <summary>Gets or sets the input order, range, and sorting overload.</summary>
        /// <value>The sorting case to measure.</value>
        [Params("SingleLeaf", "CrossLeaf", "PackedSorted", "PackedDescending", "PackedDuplicates", "PackedShuffled", "RangeComparer", "ComparisonDelegate", "BuilderPublished", "BuilderWritable")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Builds equivalent inputs and checks the sort results against an array.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            int length = Scenario switch
            {
                "SingleLeaf" => 8,
                "CrossLeaf" => 64,
                _ => LargeCount,
            };
            T[] values = PointEditData<T>.CreateValues(length);
            switch (Scenario)
            {
            case "PackedSorted":
                break;
            case "PackedDescending":
                Array.Reverse(values);
                break;
            default:
                if (Scenario == "PackedDuplicates")
                {
                    for (int i = 0; i < values.Length; i++)
                        values[i] = values[i % 12];
                }

                var random = new Random(123);
                for (int i = values.Length - 1; i > 0; i--)
                {
                    int other = random.Next(i + 1);
                    (values[i], values[other]) = (values[other], values[i]);
                }

                break;
            }

            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            _replacement = PointEditData<T>.CreateValue(-1);
            (_start, _count) = Scenario switch
            {
                "CrossLeaf" => (6, 7),
                "RangeComparer" => (37, length - 57),
                _ => (0, length),
            };
            if (Scenario == "BuilderWritable")
                values[length / 2] = _replacement;

            var comparer = Scenario == "RangeComparer" || Scenario == "ComparisonDelegate" ? DescendingComparer : null;
            Array.Sort(values, _start, _count, comparer);
            JoinOperands.Verify(Tree(), values, nameof(Tree));
            JoinOperands.Verify(Reference(), values, nameof(Reference));
        }

        /// <summary>Sorts through the tree operation corresponding to the scenario.</summary>
        /// <returns>The sorted snapshot.</returns>
        [Benchmark]
        public ImmutableTreeList<T> Tree()
        {
            switch (Scenario)
            {
            case "CrossLeaf":
                return _tree.Sort(_start, _count, comparer: null);
            case "RangeComparer":
                return _tree.Sort(_start, _count, DescendingComparer);
            case "ComparisonDelegate":
                return _tree.Sort(DescendingComparison);
            case "BuilderPublished":
            case "BuilderWritable":
                var builder = _tree.ToBuilder();
                if (Scenario == "BuilderWritable")
                    builder[_count / 2] = _replacement;

                builder.Sort();
                return builder.ToImmutable();
            default:
                return _tree.Sort();
            }
        }

        /// <summary>Sorts through the matching reference operation.</summary>
        /// <returns>The sorted snapshot.</returns>
        [Benchmark(Baseline = true)]
        public ImmutableList<T> Reference()
        {
            switch (Scenario)
            {
            case "CrossLeaf":
                return _list.Sort(_start, _count, comparer: null);
            case "RangeComparer":
                return _list.Sort(_start, _count, DescendingComparer);
            case "ComparisonDelegate":
                return _list.Sort(DescendingComparison);
            case "BuilderPublished":
            case "BuilderWritable":
                var builder = _list.ToBuilder();
                if (Scenario == "BuilderWritable")
                    builder[_count / 2] = _replacement;

                builder.Sort();
                return builder.ToImmutable();
            default:
                return _list.Sort();
            }
        }
    }
}
