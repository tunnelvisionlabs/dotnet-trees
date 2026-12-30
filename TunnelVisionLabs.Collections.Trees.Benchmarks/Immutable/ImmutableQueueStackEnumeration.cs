// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using BenchmarkDotNet.Configs;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Compares full scans of immutable queues and stacks through their concrete and interface enumerators.</summary>
    /// <remarks>
    /// Each invocation scans the same snapshot that setup already scanned to verify the checksum.
    /// This warms the reference <see cref="ImmutableQueue{T}"/> before measurement, so the timing
    /// excludes any work needed to reverse its back stack on the first scan.
    /// </remarks>
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByJob)]
    [JsonExporterAttribute.Brief]
    public class ImmutableQueueStackEnumeration
    {
        private ImmutableQueue<int> _referenceQueue = ImmutableQueue<int>.Empty;
        private ImmutableTreeQueue<int> _treeQueue = ImmutableTreeQueue<int>.Empty;
        private ImmutableStack<int> _referenceStack = ImmutableStack<int>.Empty;
        private ImmutableTreeStack<int> _treeStack = ImmutableTreeStack<int>.Empty;

        /// <summary>Gets or sets the number of elements in each collection.</summary>
        /// <value>The number of items visited in one scan.</value>
        [Params(8, 4_099)]
        public int Count { get; set; }

        /// <summary>Builds matching snapshots and checks each scan against the expected enumeration order.</summary>
        /// <exception cref="InvalidOperationException">A scan returned an unexpected checksum.</exception>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            _referenceQueue = ImmutableQueue<int>.Empty;
            _treeQueue = ImmutableTreeQueue<int>.Empty;
            _referenceStack = ImmutableStack<int>.Empty;
            _treeStack = ImmutableTreeStack<int>.Empty;
            int expectedQueue = 0;
            int expectedStack = 0;
            for (int i = 0; i < Count; i++)
            {
                int item = i + 1;
                _referenceQueue = _referenceQueue.Enqueue(item);
                _treeQueue = _treeQueue.Enqueue(item);
                _referenceStack = _referenceStack.Push(item);
                _treeStack = _treeStack.Push(item);
                expectedQueue = unchecked((expectedQueue * 31) + item);
                expectedStack = unchecked((expectedStack * 31) + (Count - i));
            }

            Verify(ReferenceQueueConcrete(), expectedQueue, nameof(ReferenceQueueConcrete));
            Verify(TreeQueueConcrete(), expectedQueue, nameof(TreeQueueConcrete));
            Verify(ReferenceQueueGeneric(), expectedQueue, nameof(ReferenceQueueGeneric));
            Verify(TreeQueueGeneric(), expectedQueue, nameof(TreeQueueGeneric));
            Verify(ReferenceQueueNonGeneric(), expectedQueue, nameof(ReferenceQueueNonGeneric));
            Verify(TreeQueueNonGeneric(), expectedQueue, nameof(TreeQueueNonGeneric));
            Verify(ReferenceStackConcrete(), expectedStack, nameof(ReferenceStackConcrete));
            Verify(TreeStackConcrete(), expectedStack, nameof(TreeStackConcrete));
            Verify(ReferenceStackGeneric(), expectedStack, nameof(ReferenceStackGeneric));
            Verify(TreeStackGeneric(), expectedStack, nameof(TreeStackGeneric));
            Verify(ReferenceStackNonGeneric(), expectedStack, nameof(ReferenceStackNonGeneric));
            Verify(TreeStackNonGeneric(), expectedStack, nameof(TreeStackNonGeneric));
        }

        /// <summary>Scans the <see cref="ImmutableQueue{T}"/> using its struct enumerator.</summary>
        /// <returns>The checksum of all elements in queue order.</returns>
        [BenchmarkCategory("QueueConcrete")]
        [Benchmark(Baseline = true)]
        public int ReferenceQueueConcrete()
        {
            int hash = 0;
            foreach (int item in _referenceQueue)
                hash = unchecked((hash * 31) + item);

            return hash;
        }

        /// <summary>Scans the <see cref="ImmutableTreeQueue{T}"/> using its struct enumerator.</summary>
        /// <returns>The checksum of all elements in queue order.</returns>
        [BenchmarkCategory("QueueConcrete")]
        [Benchmark]
        public int TreeQueueConcrete()
        {
            int hash = 0;
            foreach (int item in _treeQueue)
                hash = unchecked((hash * 31) + item);

            return hash;
        }

        /// <summary>Scans the <see cref="ImmutableQueue{T}"/> through <see cref="IEnumerable{T}"/>.</summary>
        /// <returns>The checksum of all elements in queue order.</returns>
        [BenchmarkCategory("QueueGeneric")]
        [Benchmark(Baseline = true)]
        public int ReferenceQueueGeneric() => ChecksumGeneric(_referenceQueue);

        /// <summary>Scans the <see cref="ImmutableTreeQueue{T}"/> through <see cref="IEnumerable{T}"/>.</summary>
        /// <returns>The checksum of all elements in queue order.</returns>
        [BenchmarkCategory("QueueGeneric")]
        [Benchmark]
        public int TreeQueueGeneric() => ChecksumGeneric(_treeQueue);

        /// <summary>Scans the <see cref="ImmutableQueue{T}"/> through <see cref="IEnumerable"/>.</summary>
        /// <returns>The checksum of all elements in queue order.</returns>
        [BenchmarkCategory("QueueNonGeneric")]
        [Benchmark(Baseline = true)]
        public int ReferenceQueueNonGeneric() => ChecksumNonGeneric(_referenceQueue);

        /// <summary>Scans the <see cref="ImmutableTreeQueue{T}"/> through <see cref="IEnumerable"/>.</summary>
        /// <returns>The checksum of all elements in queue order.</returns>
        [BenchmarkCategory("QueueNonGeneric")]
        [Benchmark]
        public int TreeQueueNonGeneric() => ChecksumNonGeneric(_treeQueue);

        /// <summary>Scans the <see cref="ImmutableStack{T}"/> using its struct enumerator.</summary>
        /// <returns>The checksum of all elements in stack order.</returns>
        [BenchmarkCategory("StackConcrete")]
        [Benchmark(Baseline = true)]
        public int ReferenceStackConcrete()
        {
            int hash = 0;
            foreach (int item in _referenceStack)
                hash = unchecked((hash * 31) + item);

            return hash;
        }

        /// <summary>Scans the <see cref="ImmutableTreeStack{T}"/> using its struct enumerator.</summary>
        /// <returns>The checksum of all elements in stack order.</returns>
        [BenchmarkCategory("StackConcrete")]
        [Benchmark]
        public int TreeStackConcrete()
        {
            int hash = 0;
            foreach (int item in _treeStack)
                hash = unchecked((hash * 31) + item);

            return hash;
        }

        /// <summary>Scans the <see cref="ImmutableStack{T}"/> through <see cref="IEnumerable{T}"/>.</summary>
        /// <returns>The checksum of all elements in stack order.</returns>
        [BenchmarkCategory("StackGeneric")]
        [Benchmark(Baseline = true)]
        public int ReferenceStackGeneric() => ChecksumGeneric(_referenceStack);

        /// <summary>Scans the <see cref="ImmutableTreeStack{T}"/> through <see cref="IEnumerable{T}"/>.</summary>
        /// <returns>The checksum of all elements in stack order.</returns>
        [BenchmarkCategory("StackGeneric")]
        [Benchmark]
        public int TreeStackGeneric() => ChecksumGeneric(_treeStack);

        /// <summary>Scans the <see cref="ImmutableStack{T}"/> through <see cref="IEnumerable"/>.</summary>
        /// <returns>The checksum of all elements in stack order.</returns>
        [BenchmarkCategory("StackNonGeneric")]
        [Benchmark(Baseline = true)]
        public int ReferenceStackNonGeneric() => ChecksumNonGeneric(_referenceStack);

        /// <summary>Scans the <see cref="ImmutableTreeStack{T}"/> through <see cref="IEnumerable"/>.</summary>
        /// <returns>The checksum of all elements in stack order.</returns>
        [BenchmarkCategory("StackNonGeneric")]
        [Benchmark]
        public int TreeStackNonGeneric() => ChecksumNonGeneric(_treeStack);

        private static int ChecksumGeneric(IEnumerable<int> items)
        {
            int hash = 0;
            foreach (int item in items)
                hash = unchecked((hash * 31) + item);

            return hash;
        }

        private static int ChecksumNonGeneric(IEnumerable items)
        {
            int hash = 0;
            foreach (object? item in items)
                hash = unchecked((hash * 31) + (int)item!);

            return hash;
        }

        private static void Verify(int actual, int expected, string method)
        {
            if (actual != expected)
                throw new InvalidOperationException($"{method} returned checksum {actual} instead of {expected}.");
        }
    }
}
