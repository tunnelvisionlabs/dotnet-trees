// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using BenchmarkDotNet.Configs;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Measures complete consumer workflows on fresh immutable queues and stacks.</summary>
    /// <remarks>
    /// Each fill-and-drain invocation starts empty and includes all additions and removals, so the
    /// first dequeue on a fresh reference queue includes the cost of reversing its back stack.
    /// Cancellation starts with the single-item factory, adds the remaining items through the
    /// immutable interface, processes the first half with Peek and removal, and clears the rest.
    /// Results include an order-sensitive checksum and are reported per complete workflow.
    /// </remarks>
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByJob)]
    [JsonExporterAttribute.Brief]
    public class ImmutableQueueStackWorkflows
    {
        private int _processed;

        /// <summary>Gets or sets the number of items added before processing starts.</summary>
        /// <value>The peak number of items in the collection.</value>
        [Params(8, 65, 4_099)]
        public int Count { get; set; }

        /// <summary>Checks the order and extent of processing and the result of each cancellation.</summary>
        /// <exception cref="InvalidOperationException">A workflow processed unexpected values or left items after cancellation.</exception>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            int queueHash = 0;
            int stackHash = 0;
            int queuePrefix = 0;
            int stackPrefix = 0;
            for (int i = 1; i <= Count; i++)
            {
                queueHash = unchecked((queueHash * 31) + i);
                stackHash = unchecked((stackHash * 31) + (Count - i + 1));
                if (i == Count / 2)
                {
                    queuePrefix = queueHash;
                    stackPrefix = stackHash;
                }
            }

            Verify(ReferenceQueueFillAndDrain(), queueHash, nameof(ReferenceQueueFillAndDrain));
            Verify(TreeQueueFillAndDrain(), queueHash, nameof(TreeQueueFillAndDrain));
            Verify(ReferenceQueueCancel().IsEmpty, queuePrefix, nameof(ReferenceQueueCancel));
            Verify(TreeQueueCancel().IsEmpty, queuePrefix, nameof(TreeQueueCancel));
            Verify(ReferenceStackFillAndDrain(), stackHash, nameof(ReferenceStackFillAndDrain));
            Verify(TreeStackFillAndDrain(), stackHash, nameof(TreeStackFillAndDrain));
            Verify(ReferenceStackCancel().IsEmpty, stackPrefix, nameof(ReferenceStackCancel));
            Verify(TreeStackCancel().IsEmpty, stackPrefix, nameof(TreeStackCancel));
        }

        /// <summary>Fills a fresh <see cref="ImmutableQueue{T}"/> and removes every item.</summary>
        /// <returns>The checksum of all items in FIFO order.</returns>
        [BenchmarkCategory("QueueFillAndDrain")]
        [Benchmark(Baseline = true)]
        public int ReferenceQueueFillAndDrain()
        {
            var queue = ImmutableQueue.Create<int>();
            for (int i = 1; i <= Count; i++)
                queue = queue.Enqueue(i);

            int hash = 0;
            while (!queue.IsEmpty)
            {
                queue = queue.Dequeue(out int item);
                hash = unchecked((hash * 31) + item);
            }

            return hash;
        }

        /// <summary>Fills a fresh <see cref="ImmutableTreeQueue{T}"/> and removes every item.</summary>
        /// <returns>The checksum of all items in FIFO order.</returns>
        [BenchmarkCategory("QueueFillAndDrain")]
        [Benchmark]
        public int TreeQueueFillAndDrain()
        {
            var queue = ImmutableTreeQueue.Create<int>();
            for (int i = 1; i <= Count; i++)
                queue = queue.Enqueue(i);

            int hash = 0;
            while (!queue.IsEmpty)
            {
                queue = queue.Dequeue(out int item);
                hash = unchecked((hash * 31) + item);
            }

            return hash;
        }

        /// <summary>Processes half of a new <see cref="ImmutableQueue{T}"/> through its interface and clears the rest.</summary>
        /// <returns>The empty queue after cancellation.</returns>
        [BenchmarkCategory("QueueCancel")]
        [Benchmark(Baseline = true)]
        public IImmutableQueue<int> ReferenceQueueCancel() => ProcessQueue(ImmutableQueue.Create(1));

        /// <summary>Processes half of a new <see cref="ImmutableTreeQueue{T}"/> through its interface and clears the rest.</summary>
        /// <returns>The empty queue after cancellation.</returns>
        [BenchmarkCategory("QueueCancel")]
        [Benchmark]
        public IImmutableQueue<int> TreeQueueCancel() => ProcessQueue(ImmutableTreeQueue.Create(1));

        /// <summary>Fills a fresh <see cref="ImmutableStack{T}"/> and removes every item.</summary>
        /// <returns>The checksum of all items in LIFO order.</returns>
        [BenchmarkCategory("StackFillAndDrain")]
        [Benchmark(Baseline = true)]
        public int ReferenceStackFillAndDrain()
        {
            var stack = ImmutableStack.Create<int>();
            for (int i = 1; i <= Count; i++)
                stack = stack.Push(i);

            int hash = 0;
            while (!stack.IsEmpty)
            {
                stack = stack.Pop(out int item);
                hash = unchecked((hash * 31) + item);
            }

            return hash;
        }

        /// <summary>Fills a fresh <see cref="ImmutableTreeStack{T}"/> and removes every item.</summary>
        /// <returns>The checksum of all items in LIFO order.</returns>
        [BenchmarkCategory("StackFillAndDrain")]
        [Benchmark]
        public int TreeStackFillAndDrain()
        {
            var stack = ImmutableTreeStack.Create<int>();
            for (int i = 1; i <= Count; i++)
                stack = stack.Push(i);

            int hash = 0;
            while (!stack.IsEmpty)
            {
                stack = stack.Pop(out int item);
                hash = unchecked((hash * 31) + item);
            }

            return hash;
        }

        /// <summary>Processes half of a new <see cref="ImmutableStack{T}"/> through its interface and clears the rest.</summary>
        /// <returns>The empty stack after cancellation.</returns>
        [BenchmarkCategory("StackCancel")]
        [Benchmark(Baseline = true)]
        public IImmutableStack<int> ReferenceStackCancel() => ProcessStack(ImmutableStack.Create(1));

        /// <summary>Processes half of a new <see cref="ImmutableTreeStack{T}"/> through its interface and clears the rest.</summary>
        /// <returns>The empty stack after cancellation.</returns>
        [BenchmarkCategory("StackCancel")]
        [Benchmark]
        public IImmutableStack<int> TreeStackCancel() => ProcessStack(ImmutableTreeStack.Create(1));

        private static void Verify(int actual, int expected, string operation)
        {
            if (actual != expected)
                throw new InvalidOperationException($"Unexpected checksum in {operation}.");
        }

        private void Verify(bool empty, int expected, string operation)
        {
            if (!empty)
                throw new InvalidOperationException($"Unexpected items after clearing in {operation}.");

            Verify(_processed, expected, operation);
        }

        private IImmutableQueue<int> ProcessQueue(IImmutableQueue<int> queue)
        {
            for (int i = 2; i <= Count; i++)
                queue = queue.Enqueue(i);

            int hash = 0;
            for (int i = 0; i < Count / 2; i++)
            {
                hash = unchecked((hash * 31) + queue.Peek());
                queue = queue.Dequeue();
            }

            _processed = hash;
            return queue.Clear();
        }

        private IImmutableStack<int> ProcessStack(IImmutableStack<int> stack)
        {
            for (int i = 2; i <= Count; i++)
                stack = stack.Push(i);

            int hash = 0;
            for (int i = 0; i < Count / 2; i++)
            {
                hash = unchecked((hash * 31) + stack.Peek());
                stack = stack.Pop();
            }

            _processed = hash;
            return stack.Clear();
        }
    }
}
