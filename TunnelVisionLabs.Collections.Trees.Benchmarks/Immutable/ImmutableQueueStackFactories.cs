// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using BenchmarkDotNet.Configs;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Compares immutable queue and stack factories for array and iterator inputs.</summary>
    /// <remarks>
    /// Each tree factory is paired with the corresponding System.Collections.Immutable factory.
    /// Setup prepares both sources from the same array. Each timed call includes the factory's
    /// traversal of the source and returns the resulting collection without enumerating it.
    /// </remarks>
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByJob)]
    [JsonExporterAttribute.Brief]
    public class ImmutableQueueStackFactories
    {
        private int[] _values = Array.Empty<int>();
        private IEnumerable<int> _iterator = Array.Empty<int>();

        /// <summary>Gets or sets the number of elements supplied to each factory.</summary>
        /// <value>The length of both the array and the iterator sequence.</value>
        [Params(0, 8, 65, 4_099)]
        public int Count { get; set; }

        /// <summary>Prepares both sources and verifies each result and the original input before timing.</summary>
        /// <exception cref="InvalidOperationException">
        /// A factory produces unexpected elements, returns them out of order, or changes the input array.
        /// </exception>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            _values = Enumerable.Range(1, Count).ToArray();
            _iterator = Enumerate(_values);

            IEnumerable<int> ascending = Enumerable.Range(1, Count);
            IEnumerable<int> descending = ascending.Reverse();
            JoinOperands.Verify(ReferenceQueueCreateArray(), ascending, nameof(ReferenceQueueCreateArray));
            JoinOperands.Verify(TreeQueueCreateArray(), ascending, nameof(TreeQueueCreateArray));
            JoinOperands.Verify(ReferenceStackCreateArray(), descending, nameof(ReferenceStackCreateArray));
            JoinOperands.Verify(TreeStackCreateArray(), descending, nameof(TreeStackCreateArray));
            JoinOperands.Verify(ReferenceQueueCreateRangeArray(), ascending, nameof(ReferenceQueueCreateRangeArray));
            JoinOperands.Verify(TreeQueueCreateRangeArray(), ascending, nameof(TreeQueueCreateRangeArray));
            JoinOperands.Verify(ReferenceStackCreateRangeArray(), descending, nameof(ReferenceStackCreateRangeArray));
            JoinOperands.Verify(TreeStackCreateRangeArray(), descending, nameof(TreeStackCreateRangeArray));
            JoinOperands.Verify(ReferenceQueueCreateRangeIterator(), ascending, nameof(ReferenceQueueCreateRangeIterator));
            JoinOperands.Verify(TreeQueueCreateRangeIterator(), ascending, nameof(TreeQueueCreateRangeIterator));
            JoinOperands.Verify(ReferenceStackCreateRangeIterator(), descending, nameof(ReferenceStackCreateRangeIterator));
            JoinOperands.Verify(TreeStackCreateRangeIterator(), descending, nameof(TreeStackCreateRangeIterator));
            JoinOperands.Verify(_values, ascending, "factory input array");
        }

        /// <summary>Creates an <see cref="ImmutableQueue{T}"/> using the array overload of <c>Create</c>.</summary>
        /// <returns>The queue in array order.</returns>
        [BenchmarkCategory("QueueCreateArray")]
        [Benchmark(Baseline = true)]
        public ImmutableQueue<int> ReferenceQueueCreateArray() => ImmutableQueue.Create<int>(_values);

        /// <summary>Creates an <see cref="ImmutableTreeQueue{T}"/> using the array overload of <c>Create</c>.</summary>
        /// <returns>The queue in array order.</returns>
        [BenchmarkCategory("QueueCreateArray")]
        [Benchmark]
        public ImmutableTreeQueue<int> TreeQueueCreateArray() => ImmutableTreeQueue.Create<int>(_values);

        /// <summary>Creates an <see cref="ImmutableStack{T}"/> using the array overload of <c>Create</c>.</summary>
        /// <returns>The stack in reverse array order.</returns>
        [BenchmarkCategory("StackCreateArray")]
        [Benchmark(Baseline = true)]
        public ImmutableStack<int> ReferenceStackCreateArray() => ImmutableStack.Create<int>(_values);

        /// <summary>Creates an <see cref="ImmutableTreeStack{T}"/> using the array overload of <c>Create</c>.</summary>
        /// <returns>The stack in reverse array order.</returns>
        [BenchmarkCategory("StackCreateArray")]
        [Benchmark]
        public ImmutableTreeStack<int> TreeStackCreateArray() => ImmutableTreeStack.Create<int>(_values);

        /// <summary>Creates an <see cref="ImmutableQueue{T}"/> by passing an array to <c>CreateRange</c>.</summary>
        /// <returns>The queue in array order.</returns>
        [BenchmarkCategory("QueueCreateRangeArray")]
        [Benchmark(Baseline = true)]
        public ImmutableQueue<int> ReferenceQueueCreateRangeArray() => ImmutableQueue.CreateRange(_values);

        /// <summary>Creates an <see cref="ImmutableTreeQueue{T}"/> by passing an array to <c>CreateRange</c>.</summary>
        /// <returns>The queue in array order.</returns>
        [BenchmarkCategory("QueueCreateRangeArray")]
        [Benchmark]
        public ImmutableTreeQueue<int> TreeQueueCreateRangeArray() => ImmutableTreeQueue.CreateRange(_values);

        /// <summary>Creates an <see cref="ImmutableStack{T}"/> by passing an array to <c>CreateRange</c>.</summary>
        /// <returns>The stack in reverse array order.</returns>
        [BenchmarkCategory("StackCreateRangeArray")]
        [Benchmark(Baseline = true)]
        public ImmutableStack<int> ReferenceStackCreateRangeArray() => ImmutableStack.CreateRange(_values);

        /// <summary>Creates an <see cref="ImmutableTreeStack{T}"/> by passing an array to <c>CreateRange</c>.</summary>
        /// <returns>The stack in reverse array order.</returns>
        [BenchmarkCategory("StackCreateRangeArray")]
        [Benchmark]
        public ImmutableTreeStack<int> TreeStackCreateRangeArray() => ImmutableTreeStack.CreateRange(_values);

        /// <summary>Creates an <see cref="ImmutableQueue{T}"/> by passing an iterator to <c>CreateRange</c>.</summary>
        /// <returns>The queue in iteration order.</returns>
        [BenchmarkCategory("QueueCreateRangeIterator")]
        [Benchmark(Baseline = true)]
        public ImmutableQueue<int> ReferenceQueueCreateRangeIterator() => ImmutableQueue.CreateRange(_iterator);

        /// <summary>Creates an <see cref="ImmutableTreeQueue{T}"/> by passing an iterator to <c>CreateRange</c>.</summary>
        /// <returns>The queue in iteration order.</returns>
        [BenchmarkCategory("QueueCreateRangeIterator")]
        [Benchmark]
        public ImmutableTreeQueue<int> TreeQueueCreateRangeIterator() => ImmutableTreeQueue.CreateRange(_iterator);

        /// <summary>Creates an <see cref="ImmutableStack{T}"/> by passing an iterator to <c>CreateRange</c>.</summary>
        /// <returns>The stack in reverse iteration order.</returns>
        [BenchmarkCategory("StackCreateRangeIterator")]
        [Benchmark(Baseline = true)]
        public ImmutableStack<int> ReferenceStackCreateRangeIterator() => ImmutableStack.CreateRange(_iterator);

        /// <summary>Creates an <see cref="ImmutableTreeStack{T}"/> by passing an iterator to <c>CreateRange</c>.</summary>
        /// <returns>The stack in reverse iteration order.</returns>
        [BenchmarkCategory("StackCreateRangeIterator")]
        [Benchmark]
        public ImmutableTreeStack<int> TreeStackCreateRangeIterator() => ImmutableTreeStack.CreateRange(_iterator);

        private static IEnumerable<int> Enumerate(int[] values)
        {
            foreach (int value in values)
                yield return value;
        }
    }
}
