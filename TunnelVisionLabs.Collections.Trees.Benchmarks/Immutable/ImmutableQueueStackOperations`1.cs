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

    /// <summary>Measures a single immutable queue or stack operation on a prepared snapshot.</summary>
    /// <typeparam name="T">The element type of the collections.</typeparam>
    /// <remarks>
    /// Setup grows each collection one item at a time. Reusing the same snapshot measures a fixed
    /// shape and lets the reference queue reuse its reversed back stack after the first dequeue.
    /// The fill-and-drain benchmarks also measure the cost of that first reversal on a fresh queue.
    /// The removal overloads with an output parameter store the removed item in a field.
    /// </remarks>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByJob)]
    [JsonExporterAttribute.Brief]
    public class ImmutableQueueStackOperations<T>
    {
        private ImmutableQueue<T> _referenceQueue = ImmutableQueue<T>.Empty;
        private ImmutableTreeQueue<T> _treeQueue = ImmutableTreeQueue<T>.Empty;
        private ImmutableStack<T> _referenceStack = ImmutableStack<T>.Empty;
        private ImmutableTreeStack<T> _treeStack = ImmutableTreeStack<T>.Empty;
        private T _value = default!;
        private T _removed = default!;

        /// <summary>Gets or sets the number of elements before each operation.</summary>
        /// <value>The size of the queue and stack snapshots.</value>
        [ParamsSource(nameof(Counts))]
        public int Count { get; set; }

        /// <summary>Gets the input sizes for the current element type.</summary>
        /// <value>The snapshot lengths to measure.</value>
        /// <remarks>
        /// Integer inputs cover a singleton, a full leaf, and two multilevel trees. The 65-item
        /// case also measures reference copies and copies of 32-byte values at the same size.
        /// </remarks>
        public IEnumerable<int> Counts => typeof(T) == typeof(int) ? new[] { 1, 8, 65, 4_099 } : new[] { 65 };

        /// <summary>Prepares the snapshots and checks the returned items, updated collections, and original inputs.</summary>
        /// <exception cref="InvalidOperationException">An operation returned an unexpected result or changed an input.</exception>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            T[] values = Enumerable.Range(1, Count).Select(PointEditData<T>.CreateValue).ToArray();
            _value = PointEditData<T>.CreateValue(-1);
            _referenceQueue = ImmutableQueue<T>.Empty;
            _treeQueue = ImmutableTreeQueue<T>.Empty;
            _referenceStack = ImmutableStack<T>.Empty;
            _treeStack = ImmutableTreeStack<T>.Empty;
            foreach (T value in values)
            {
                _referenceQueue = _referenceQueue.Enqueue(value);
                _treeQueue = _treeQueue.Enqueue(value);
                _referenceStack = _referenceStack.Push(value);
                _treeStack = _treeStack.Push(value);
            }

            IEnumerable<T> reversed = Enumerable.Reverse(values);
            JoinOperands.Verify(ReferenceEnqueue(), values.Concat(new[] { _value }), nameof(ReferenceEnqueue));
            JoinOperands.Verify(TreeEnqueue(), values.Concat(new[] { _value }), nameof(TreeEnqueue));
            JoinOperands.Verify(ReferenceDequeue(), values.Skip(1), nameof(ReferenceDequeue));
            JoinOperands.Verify(TreeDequeue(), values.Skip(1), nameof(TreeDequeue));
            _removed = _value;
            JoinOperands.Verify(ReferenceDequeueWithValue(), values.Skip(1), nameof(ReferenceDequeueWithValue));
            VerifyItem(_removed, values[0], nameof(ReferenceDequeueWithValue));
            _removed = _value;
            JoinOperands.Verify(TreeDequeueWithValue(), values.Skip(1), nameof(TreeDequeueWithValue));
            VerifyItem(_removed, values[0], nameof(TreeDequeueWithValue));
            VerifyItem(ReferenceQueuePeek(), values[0], nameof(ReferenceQueuePeek));
            VerifyItem(TreeQueuePeek(), values[0], nameof(TreeQueuePeek));

            JoinOperands.Verify(ReferencePush(), new[] { _value }.Concat(reversed), nameof(ReferencePush));
            JoinOperands.Verify(TreePush(), new[] { _value }.Concat(reversed), nameof(TreePush));
            JoinOperands.Verify(ReferencePop(), reversed.Skip(1), nameof(ReferencePop));
            JoinOperands.Verify(TreePop(), reversed.Skip(1), nameof(TreePop));
            _removed = _value;
            JoinOperands.Verify(ReferencePopWithValue(), reversed.Skip(1), nameof(ReferencePopWithValue));
            VerifyItem(_removed, values[Count - 1], nameof(ReferencePopWithValue));
            _removed = _value;
            JoinOperands.Verify(TreePopWithValue(), reversed.Skip(1), nameof(TreePopWithValue));
            VerifyItem(_removed, values[Count - 1], nameof(TreePopWithValue));
            VerifyItem(ReferenceStackPeek(), values[Count - 1], nameof(ReferenceStackPeek));
            VerifyItem(TreeStackPeek(), values[Count - 1], nameof(TreeStackPeek));

            JoinOperands.Verify(_referenceQueue, values, "reference queue snapshot");
            JoinOperands.Verify(_treeQueue, values, "tree queue snapshot");
            JoinOperands.Verify(_referenceStack, reversed, "reference stack snapshot");
            JoinOperands.Verify(_treeStack, reversed, "tree stack snapshot");
        }

        /// <summary>Appends one item to the <see cref="ImmutableQueue{T}"/> snapshot.</summary>
        /// <returns>The resulting queue.</returns>
        [BenchmarkCategory("Enqueue")]
        [Benchmark(Baseline = true)]
        public ImmutableQueue<T> ReferenceEnqueue() => _referenceQueue.Enqueue(_value);

        /// <summary>Appends one item to the <see cref="ImmutableTreeQueue{T}"/> snapshot.</summary>
        /// <returns>The resulting queue.</returns>
        [BenchmarkCategory("Enqueue")]
        [Benchmark]
        public ImmutableTreeQueue<T> TreeEnqueue() => _treeQueue.Enqueue(_value);

        /// <summary>Removes the first item from the <see cref="ImmutableQueue{T}"/> snapshot.</summary>
        /// <returns>The resulting queue.</returns>
        [BenchmarkCategory("Dequeue")]
        [Benchmark(Baseline = true)]
        public ImmutableQueue<T> ReferenceDequeue() => _referenceQueue.Dequeue();

        /// <summary>Removes the first item from the <see cref="ImmutableTreeQueue{T}"/> snapshot.</summary>
        /// <returns>The resulting queue.</returns>
        [BenchmarkCategory("Dequeue")]
        [Benchmark]
        public ImmutableTreeQueue<T> TreeDequeue() => _treeQueue.Dequeue();

        /// <summary>Removes and saves the first item from the <see cref="ImmutableQueue{T}"/> snapshot.</summary>
        /// <returns>The resulting queue.</returns>
        [BenchmarkCategory("DequeueWithValue")]
        [Benchmark(Baseline = true)]
        public ImmutableQueue<T> ReferenceDequeueWithValue() => _referenceQueue.Dequeue(out _removed);

        /// <summary>Removes and saves the first item from the <see cref="ImmutableTreeQueue{T}"/> snapshot.</summary>
        /// <returns>The resulting queue.</returns>
        [BenchmarkCategory("DequeueWithValue")]
        [Benchmark]
        public ImmutableTreeQueue<T> TreeDequeueWithValue() => _treeQueue.Dequeue(out _removed);

        /// <summary>Reads the first item of the <see cref="ImmutableQueue{T}"/> snapshot.</summary>
        /// <returns>The first item.</returns>
        [BenchmarkCategory("QueuePeek")]
        [Benchmark(Baseline = true)]
        public T ReferenceQueuePeek() => _referenceQueue.Peek();

        /// <summary>Reads the first item of the <see cref="ImmutableTreeQueue{T}"/> snapshot.</summary>
        /// <returns>The first item.</returns>
        [BenchmarkCategory("QueuePeek")]
        [Benchmark]
        public T TreeQueuePeek() => _treeQueue.Peek();

        /// <summary>Pushes one item onto the <see cref="ImmutableStack{T}"/> snapshot.</summary>
        /// <returns>The resulting stack.</returns>
        [BenchmarkCategory("Push")]
        [Benchmark(Baseline = true)]
        public ImmutableStack<T> ReferencePush() => _referenceStack.Push(_value);

        /// <summary>Pushes one item onto the <see cref="ImmutableTreeStack{T}"/> snapshot.</summary>
        /// <returns>The resulting stack.</returns>
        [BenchmarkCategory("Push")]
        [Benchmark]
        public ImmutableTreeStack<T> TreePush() => _treeStack.Push(_value);

        /// <summary>Removes the top item from the <see cref="ImmutableStack{T}"/> snapshot.</summary>
        /// <returns>The resulting stack.</returns>
        [BenchmarkCategory("Pop")]
        [Benchmark(Baseline = true)]
        public ImmutableStack<T> ReferencePop() => _referenceStack.Pop();

        /// <summary>Removes the top item from the <see cref="ImmutableTreeStack{T}"/> snapshot.</summary>
        /// <returns>The resulting stack.</returns>
        [BenchmarkCategory("Pop")]
        [Benchmark]
        public ImmutableTreeStack<T> TreePop() => _treeStack.Pop();

        /// <summary>Removes and saves the top item from the <see cref="ImmutableStack{T}"/> snapshot.</summary>
        /// <returns>The resulting stack.</returns>
        [BenchmarkCategory("PopWithValue")]
        [Benchmark(Baseline = true)]
        public ImmutableStack<T> ReferencePopWithValue() => _referenceStack.Pop(out _removed);

        /// <summary>Removes and saves the top item from the <see cref="ImmutableTreeStack{T}"/> snapshot.</summary>
        /// <returns>The resulting stack.</returns>
        [BenchmarkCategory("PopWithValue")]
        [Benchmark]
        public ImmutableTreeStack<T> TreePopWithValue() => _treeStack.Pop(out _removed);

        /// <summary>Reads the top item of the <see cref="ImmutableStack{T}"/> snapshot.</summary>
        /// <returns>The top item.</returns>
        [BenchmarkCategory("StackPeek")]
        [Benchmark(Baseline = true)]
        public T ReferenceStackPeek() => _referenceStack.Peek();

        /// <summary>Reads the top item of the <see cref="ImmutableTreeStack{T}"/> snapshot.</summary>
        /// <returns>The top item.</returns>
        [BenchmarkCategory("StackPeek")]
        [Benchmark]
        public T TreeStackPeek() => _treeStack.Peek();

        private static void VerifyItem(T actual, T expected, string operation)
        {
            if (!EqualityComparer<T>.Default.Equals(actual, expected))
                throw new InvalidOperationException($"Unexpected item in {operation}.");
        }
    }
}
