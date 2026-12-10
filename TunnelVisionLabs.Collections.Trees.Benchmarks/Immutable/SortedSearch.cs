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

    /// <summary>Measures sorted lookups and reports comparer calls outside the timed operation.</summary>
    [JsonExporterAttribute.Brief]
    public class SortedSearch
    {
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;
        private ImmutableTreeList<int>.Builder _treeBuilder = null!;
        private ImmutableList<int>.Builder _listBuilder = null!;
        private IComparer<int>? _comparer;
        private int _start;
        private int _count;
        private int _value;
        private bool _builder;
        private bool _wholeBuilder;

        /// <summary>Gets or sets the probe and receiver shape.</summary>
        /// <value>The search case to measure.</value>
        [Params("LeafHit", "PackedHit", "PackedBoundary", "PackedMiss", "BoundedMiss", "BoundedDuplicate", "EditedBuilder", "BoundedBuilderMiss", "CustomDescending")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Verifies search results and records comparer calls on each path.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            int count = Scenario == "LeafHit" ? 8 : 4_099;
            bool descending = Scenario == "CustomDescending";
            _comparer = descending ? Comparer<int>.Create((x, y) => y.CompareTo(x)) : null;
            int[] values = Enumerable.Range(0, count).Select(i => 2 * (i / 3)).ToArray();
            if (descending)
                Array.Reverse(values);

            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            _wholeBuilder = Scenario == "EditedBuilder";
            if (_wholeBuilder)
            {
                for (int i = 0; i < 128; i++)
                {
                    int position = (i * 17) % count;
                    _tree = _tree.Insert(position, values[position]).RemoveAt(position + 1);
                    _list = _list.Insert(position, values[position]).RemoveAt(position + 1);
                }
            }

            _treeBuilder = _tree.ToBuilder();
            _listBuilder = _list.ToBuilder();
            if (Scenario == "BoundedBuilderMiss")
            {
                for (int i = 0; i < 128; i++)
                {
                    int position = (i * 17) % count;
                    _treeBuilder.Insert(position, values[position]);
                    _treeBuilder.RemoveAt(position + 1);
                    _listBuilder.Insert(position, values[position]);
                    _listBuilder.RemoveAt(position + 1);
                }
            }

            _builder = _wholeBuilder || Scenario == "BoundedBuilderMiss";
            _start = Scenario.StartsWith("Bounded", StringComparison.Ordinal) ? 63 : 0;
            _count = _start == 0 ? count : 1_026;
            _value = Scenario switch
            {
                "LeafHit" => values[4],
                "PackedBoundary" => values[512],
                "PackedMiss" => values[count - 1] + 1,
                "BoundedMiss" => values[128] + 1,
                "BoundedBuilderMiss" => values[_start + _count - 1] + 1,
                "BoundedDuplicate" => values[64],
                _ => values[count / 2],
            };

            int tree = Tree();
            int reference = Reference();
            if (Scenario == "BoundedBuilderMiss" && tree != ~(_start + _count))
                throw new InvalidOperationException("The insertion point must be the end of the requested range.");

            if (tree < 0 || reference < 0)
            {
                if (tree != reference)
                    throw new InvalidOperationException("The insertion points differ.");
            }
            else if (tree < _start || tree >= _start + _count || values[tree] != _value || values[reference] != _value)
            {
                throw new InvalidOperationException("The result is outside the matching range.");
            }

            var counting = new CountingComparer(_comparer ?? Comparer<int>.Default);
            SearchTree(counting);

            int treeCalls = counting.Calls;
            counting.Calls = 0;
            SearchReference(counting);

            Console.WriteLine($"Comparer calls for {Scenario} tree {treeCalls}, reference {counting.Calls}");
        }

        /// <summary>Searches the tree collection.</summary>
        /// <returns>A matching index or complemented insertion point.</returns>
        [Benchmark]
        public int Tree() => SearchTree(_comparer);

        /// <summary>Searches the reference collection.</summary>
        /// <returns>A matching index or complemented insertion point.</returns>
        [Benchmark(Baseline = true)]
        public int Reference() => SearchReference(_comparer);

        private int SearchTree(IComparer<int>? comparer)
        {
            if (!_builder)
                return _tree.BinarySearch(_start, _count, _value, comparer);

            return _wholeBuilder
                ? _treeBuilder.BinarySearch(_value, comparer)
                : _treeBuilder.BinarySearch(_start, _count, _value, comparer);
        }

        private int SearchReference(IComparer<int>? comparer)
        {
            if (!_builder)
                return _list.BinarySearch(_start, _count, _value, comparer);

            return _wholeBuilder
                ? _listBuilder.BinarySearch(_value, comparer)
                : _listBuilder.BinarySearch(_start, _count, _value, comparer);
        }

        private sealed class CountingComparer : IComparer<int>
        {
            private readonly IComparer<int> _comparer;

            internal CountingComparer(IComparer<int> comparer)
            {
                _comparer = comparer;
            }

            internal int Calls { get; set; }

            public int Compare(int x, int y)
            {
                Calls++;
                return _comparer.Compare(x, y);
            }
        }
    }
}
