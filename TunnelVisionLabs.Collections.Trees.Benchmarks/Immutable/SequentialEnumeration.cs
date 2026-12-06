// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Compares scans through the public list and builder enumeration paths.</summary>
    [JsonExporterAttribute.Brief]
    public class SequentialEnumeration
    {
        private readonly Action<int> _add;
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;
        private ImmutableTreeList<int>.Builder _treeBuilder = null!;
        private ImmutableList<int>.Builder _listBuilder = null!;
        private long _sum;

        /// <summary>Initializes a new instance of the <see cref="SequentialEnumeration"/> class.</summary>
        public SequentialEnumeration()
        {
            _add = Add;
        }

        /// <summary>Gets or sets the enumeration path and source shape.</summary>
        /// <value>The case to measure.</value>
        [Params("ConcretePacked", "ConcreteEdited", "GenericEdited", "NonGenericEdited", "ForEachPacked", "PublishedBuilder", "EditedBuilder", "FirstLeaf")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Prepares matched inputs and checks the resulting sums.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            const int count = 4_099;
            int[] values = Enumerable.Range(1, count).ToArray();
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            if (Scenario.EndsWith("Edited", StringComparison.Ordinal))
            {
                for (int i = 0; i < 128; i++)
                {
                    int position = (29 * i) % count;
                    _tree = _tree.Insert(position, -1).RemoveAt(position + 1);
                    _list = _list.Insert(position, -1).RemoveAt(position + 1);
                    values[position] = -1;
                }
            }

            _treeBuilder = _tree.ToBuilder();
            _listBuilder = _list.ToBuilder();
            if (Scenario == "EditedBuilder")
                values[0] = -2;

            long expected = Scenario == "FirstLeaf" ? values.Take(4).Sum() : values.Sum();
            if (Tree() != expected || Reference() != expected)
                throw new InvalidOperationException("Unexpected scan result.");
        }

        /// <summary>Runs a scan on the tree collection.</summary>
        /// <returns>The sum of the elements visited.</returns>
        [Benchmark]
        public long Tree()
        {
            long sum = 0;
            switch (Scenario)
            {
            case "GenericEdited":
                return SumGeneric(_tree);
            case "NonGenericEdited":
                return SumNonGeneric(_tree);
            case "ForEachPacked":
                _sum = 0;
                _tree.ForEach(_add);
                return _sum;
            case "EditedBuilder":
            case "PublishedBuilder":
                var builder = _treeBuilder;
                if (Scenario == "EditedBuilder")
                {
                    builder = _tree.ToBuilder();
                    builder[0] = -2;
                }

                foreach (int item in builder)
                    sum += item;

                return sum;
            case "FirstLeaf":
                using (var enumerator = _tree.GetEnumerator())
                {
                    for (int i = 0; i < 4 && enumerator.MoveNext(); i++)
                        sum += enumerator.Current;
                }

                return sum;
            default:
                foreach (int item in _tree)
                    sum += item;

                return sum;
            }
        }

        /// <summary>Runs a scan on the reference collection.</summary>
        /// <returns>The sum of the elements visited.</returns>
        [Benchmark(Baseline = true)]
        public long Reference()
        {
            long sum = 0;
            switch (Scenario)
            {
            case "GenericEdited":
                return SumGeneric(_list);
            case "NonGenericEdited":
                return SumNonGeneric(_list);
            case "ForEachPacked":
                _sum = 0;
                _list.ForEach(_add);
                return _sum;
            case "EditedBuilder":
            case "PublishedBuilder":
                var builder = _listBuilder;
                if (Scenario == "EditedBuilder")
                {
                    builder = _list.ToBuilder();
                    builder[0] = -2;
                }

                foreach (int item in builder)
                    sum += item;

                return sum;
            case "FirstLeaf":
                using (var enumerator = _list.GetEnumerator())
                {
                    for (int i = 0; i < 4 && enumerator.MoveNext(); i++)
                        sum += enumerator.Current;
                }

                return sum;
            default:
                foreach (int item in _list)
                    sum += item;

                return sum;
            }
        }

        private static long SumGeneric(IEnumerable<int> values)
        {
            long sum = 0;
            foreach (int value in values)
                sum += value;

            return sum;
        }

        private static long SumNonGeneric(IEnumerable values)
        {
            long sum = 0;
            foreach (object? value in values)
                sum += (int)value!;

            return sum;
        }

        private void Add(int value) => _sum += value;
    }
}
