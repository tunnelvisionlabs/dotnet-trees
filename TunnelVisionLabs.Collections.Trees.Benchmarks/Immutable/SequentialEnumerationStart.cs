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
    using BenchmarkDotNet.Configs;
    using BenchmarkDotNet.Engines;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Measures starting enumeration and moving to the first item.</summary>
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams)]
    [JsonExporterAttribute.Brief]
    public class SequentialEnumerationStart
    {
        private readonly Consumer _consumer = new Consumer();
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;

        /// <summary>Gets or sets the source length.</summary>
        /// <value>The number of elements available to enumerate.</value>
        [Params(0, 4_099)]
        public int Count { get; set; }

        /// <summary>Prepares equally sized lists.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            int[] values = Enumerable.Range(0, Count).ToArray();
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
        }

        /// <summary>Obtains the reference enumerator.</summary>
        [BenchmarkCategory("Start")]
        [Benchmark(Baseline = true)]
        public void ReferenceStart()
        {
            using var enumerator = _list.GetEnumerator();
            _consumer.Consume(in enumerator);
        }

        /// <summary>Obtains the tree enumerator.</summary>
        [BenchmarkCategory("Start")]
        [Benchmark]
        public void TreeStart()
        {
            using var enumerator = _tree.GetEnumerator();
            _consumer.Consume(in enumerator);
        }

        /// <summary>Starts and advances the reference enumerator once.</summary>
        /// <returns>Whether an element is available.</returns>
        [BenchmarkCategory("First")]
        [Benchmark(Baseline = true)]
        public bool ReferenceFirst()
        {
            using var enumerator = _list.GetEnumerator();
            return enumerator.MoveNext();
        }

        /// <summary>Starts and advances the tree enumerator once.</summary>
        /// <returns>Whether an element is available.</returns>
        [BenchmarkCategory("First")]
        [Benchmark]
        public bool TreeFirst()
        {
            using var enumerator = _tree.GetEnumerator();
            return enumerator.MoveNext();
        }
    }
}
