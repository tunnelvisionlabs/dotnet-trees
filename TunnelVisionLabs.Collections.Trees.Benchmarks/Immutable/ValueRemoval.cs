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

    /// <summary>Measures removing requests that contain hits, misses, and repeated values.</summary>
    [JsonExporterAttribute.Brief]
    public class ValueRemoval
    {
        private IImmutableList<int> _tree = ImmutableTreeList<int>.Empty;
        private IImmutableList<int> _list = ImmutableList<int>.Empty;
        private int[] _requests = Array.Empty<int>();
        private IEqualityComparer<int>? _comparer;

        /// <summary>Gets or sets the request and receiver shapes.</summary>
        /// <value>The value removal workload.</value>
        [Params("Empty", "ShortHits", "LongHits", "LongMisses", "DuplicateHits", "EditedCustom")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Prepares equivalent collections and verifies the result.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            const int count = 2_051;
            int[] values = Enumerable.Range(0, count).Select(value => Scenario == "DuplicateHits" ? value % 16 : value).ToArray();
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            _comparer = Scenario == "EditedCustom" ? new ResidueComparer() : null;
            if (_comparer != null)
            {
                for (int i = 0; i < 64; i++)
                {
                    int index = 3 * i;
                    _tree = _tree.Insert(index, values[index]).RemoveAt(index + 1);
                    _list = _list.Insert(index, values[index]).RemoveAt(index + 1);
                }
            }

            _requests = Scenario switch
            {
                "Empty" => Array.Empty<int>(),
                "ShortHits" => Enumerable.Range(count - 4, 4).ToArray(),
                "LongHits" => Enumerable.Range(count - 512, 512).ToArray(),
                "LongMisses" => Enumerable.Range(-512, 512).ToArray(),
                "DuplicateHits" => Enumerable.Range(0, 512).Select(value => value % 4).ToArray(),
                _ => Enumerable.Range(0, 512).Select(value => value % 7).ToArray(),
            };
            JoinOperands.Verify(Tree(), Reference(), nameof(Tree));
        }

        /// <summary>Removes the requested items through the tree interface.</summary>
        /// <returns>The immutable survivors.</returns>
        [Benchmark]
        public IImmutableList<int> Tree() => _tree.RemoveRange(_requests, _comparer);

        /// <summary>Removes the requested items through the reference interface.</summary>
        /// <returns>The immutable survivors.</returns>
        [Benchmark(Baseline = true)]
        public IImmutableList<int> Reference() => _list.RemoveRange(_requests, _comparer);

        private sealed class ResidueComparer : IEqualityComparer<int>
        {
            public bool Equals(int x, int y) => x % 11 == y % 11;

            public int GetHashCode(int value) => value % 11;
        }
    }
}
