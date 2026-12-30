// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using System.Linq.Expressions;
    using System.Reflection;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public class ImmutableTreeQueueTest
    {
        [Fact]
        public void TestEmptyImmutableTreeQueue()
        {
            var queue = ImmutableTreeQueue.Create<int>();
            Assert.Same(ImmutableTreeQueue<int>.Empty, queue);
            Assert.Same(queue, ImmutableTreeQueue.CreateRange(new int[0]));
            Assert.Same(queue, ImmutableTreeQueue.CreateRange(Enumerable.Range(0, 1).Where(_ => false)));
            Assert.Empty(queue);
        }

        [Fact]
        public void TestSingleElementQueue()
        {
            var value = Generator.GetInt32();
            var queue = ImmutableTreeQueue.Create(value);
            Assert.Equal(new[] { value }, queue);
        }

        [Fact]
        public void TestMultipleElementQueue()
        {
            var values = new[] { Generator.GetInt32(), Generator.GetInt32(), Generator.GetInt32() };
            AssertQueueOrder(ImmutableTreeQueue.Create(values), values);
        }

        [Fact]
        public void TestImmutableTreeQueueCreateValidation()
        {
            Assert.Throws<ArgumentNullException>("items", () => ImmutableTreeQueue.Create<int>(null!));
            Assert.Throws<ArgumentNullException>("items", () => ImmutableTreeQueue.Create<object>((string[])null!));
        }

        [Fact]
        public void TestCreateAndCreateRangeCopyCovariantArray()
        {
            string[] items = { "a", "b" };
            var queue = ImmutableTreeQueue.Create<object>(items);
            var range = ImmutableTreeQueue.CreateRange<object>(items);
            items[0] = "changed";
            AssertQueueOrder(queue, "a", "b");
            AssertQueueOrder(range, "a", "b");
        }

        [Fact]
        public void TestExpandedCreateArgumentsStillBindToArrayInExpressionTrees()
        {
            AssertQueueOrder(ImmutableTreeQueue.Create(1, 2, 2), 1, 2, 2);
            Expression<Func<ImmutableTreeQueue<int>>> create = () => ImmutableTreeQueue.Create(1, 2, 2);
            var call = Assert.IsAssignableFrom<MethodCallExpression>(create.Body);
            Assert.Equal(typeof(int[]), Assert.Single(call.Arguments).Type);
        }

        [Fact]
        public void TestCreateFromSpanCopiesOnlyTheSlice()
        {
            Assert.Same(ImmutableTreeQueue<int>.Empty, ImmutableTreeQueue.Create(default(ReadOnlySpan<int>)));

            int[] items = { -1, 1, 2, 3, 4, 5, 6, 7, 8, 8, 9, -2 };
            var single = ImmutableTreeQueue.Create(new ReadOnlySpan<int>(items, 1, 1));
            var slice = ImmutableTreeQueue.Create(new ReadOnlySpan<int>(items, 1, 10));
            Array.Clear(items, 0, items.Length);

            AssertQueueOrder(single, 1);
            slice.Validate(ValidationRules.RequirePacked);
            AssertQueueOrder(slice, 1, 2, 3, 4, 5, 6, 7, 8, 8, 9);
        }

        [Fact]
        public void TestCollectionExpressionsPreserveOrderAndCopySpreadElements()
        {
            int[] middle = { 2, 3 };
            ImmutableTreeQueue<int> empty =
                [];
            ImmutableTreeQueue<int> populated =
                [1, 2, 2];
            ImmutableTreeQueue<int> spread =
                [1, ..middle, 4];

            middle[0] = -1;
            Assert.Same(ImmutableTreeQueue<int>.Empty, empty);
            AssertQueueOrder(populated, 1, 2, 2);
            AssertQueueOrder(spread, 1, 2, 3, 4);
        }

        [Fact]
        public void TestImmutableTreeQueueCreateRange()
        {
            var values = new[] { Generator.GetInt32(), Generator.GetInt32(), Generator.GetInt32() };
            var queue = ImmutableTreeQueue.CreateRange(values);
            Assert.Equal(values, queue);
        }

        [Fact]
        public void TestCreateRangeRepacksListBeforeQueueTransfer()
        {
            // Removing the first item leaves a short leaf before the end of the list.
            var source = ImmutableTreeList.CreateRange(Enumerable.Range(0, 66)).RemoveAt(0);
            var queue = ImmutableTreeQueue.CreateRange(source);
            queue.Validate(ValidationRules.RequirePacked);
            AssertQueueOrder(queue, Enumerable.Range(1, 65).ToArray());
        }

        [Fact]
        public void TestImmutableTreeQueueCreateRangeValidation()
        {
            Assert.Throws<ArgumentNullException>("items", () => ImmutableTreeQueue.CreateRange<int>(null!));

            var failing = Enumerable.Range(1, 9).Concat(EverythingThrowsEnumerable<int>.Instance);
            Assert.Throws<NotSupportedException>(() => ImmutableTreeQueue.CreateRange(failing));
        }

        [Fact]
        public void TestEnqueue()
        {
            int value = Generator.GetInt32();

            var queue = ImmutableTreeQueue.Create<int>();
            Assert.Empty(queue);

            // Enqueue doesn't change the original queue
            queue.Enqueue(value);
            Assert.Empty(queue);

            queue = queue.Enqueue(value);
            Assert.Single(queue);
            Assert.Equal(value, queue.Peek());
            int[] expected = { value };
            int[] actual = queue.ToArray();
            Assert.Equal(expected, actual);

            // Test through the IImmutableQueue<T> interface
            IImmutableQueue<int> immutableQueue = queue;
            immutableQueue.Enqueue(Generator.GetInt32());
            Assert.Equal(expected, immutableQueue);

            int nextValue = Generator.GetInt32();
            immutableQueue = immutableQueue.Enqueue(nextValue);
            Assert.Equal(new[] { value, nextValue }, immutableQueue);
        }

        [Fact]
        public void TestEnqueueStaysPacked()
        {
            const int count = 4 * 8 * 8;
            var queue = ImmutableTreeQueue.Create<int>();
            for (int i = 0; i < count; i++)
                queue = queue.Enqueue(i);

            Assert.Equal(Enumerable.Range(0, count), queue);
            queue.Validate(ValidationRules.RequirePacked);
        }

        [Fact]
        public void TestEnqueueChecksCombinedRootCount()
        {
            // Build 2^30 items by sharing packed subtrees. Queuing them individually
            // would require billions of edits just to reach the capacity boundary.
            var half = ImmutableTreeList.Create(1);
            for (int i = 0; i < 30; i++)
                half = half.AddRange(half);

            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var root = (ImmutableTreeList<int>.ISequenceRoot)typeof(ImmutableTreeList<int>).GetField("_root", flags)!.GetValue(half)!;
            var front = root.TransferAndDequeue(out _);
            Assert.Equal(int.MaxValue, root.Count + front.Count);
            Type rootType = typeof(ImmutableTreeList<int>.ISequenceRoot);
            var constructor = typeof(ImmutableTreeQueue<int>).GetConstructor(flags, null, new[] { rootType, rootType }, null)!;
            var queue = (ImmutableTreeQueue<int>)constructor.Invoke(new object[] { root, front });

            Assert.Throws<OverflowException>(() => queue.Enqueue(2));
            var rotated = queue.Dequeue(out int first).Enqueue(2);
            Assert.Equal(1, first);
            Assert.Throws<OverflowException>(() => rotated.Enqueue(3));
            Assert.Equal(1, queue.Peek());
        }

        [Fact]
        public void TestClear()
        {
            ImmutableTreeQueue<int> queue = ImmutableTreeQueue<int>.Empty;

            Assert.Same(queue, queue.Clear());

            foreach (int item in Enumerable.Range(0, 10))
                queue = queue.Enqueue(item);

            Assert.NotEmpty(queue);
            Assert.Same(ImmutableTreeQueue<int>.Empty, queue.Clear());

            // Test through the IImmutableQueue<T> interface
            IImmutableQueue<int> immutableQueue = queue;
            Assert.NotEmpty(immutableQueue);
            Assert.Same(ImmutableTreeQueue<int>.Empty, immutableQueue.Clear());
        }

        [Fact]
        public void TestEmptyQueue()
        {
            ImmutableTreeQueue<int> queue = ImmutableTreeQueue<int>.Empty;
            Assert.True(queue.IsEmpty);
            Assert.Throws<InvalidOperationException>(() => queue.Peek());
            Assert.Throws<InvalidOperationException>(() => queue.PeekRef());
            Assert.Throws<InvalidOperationException>(() => queue.Dequeue());
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(65)]
        public void TestPeekRefPreservesOriginalFrontAcrossQueueUpdates(int count)
        {
            var queue = ImmutableTreeQueue.CreateRange(Enumerable.Range(1, count));
            ref readonly int original = ref queue.PeekRef();
            Assert.Equal(1, original);
            Assert.Equal(queue.Peek(), original);

            queue = queue.Enqueue(count + 1);
            Assert.Equal(1, queue.PeekRef());
            for (int expected = 2; expected <= count + 1; expected++)
            {
                queue = queue.Dequeue();
                ref readonly int front = ref queue.PeekRef();
                Assert.Equal(expected, front);
                Assert.Equal(queue.Peek(), front);
            }

            Assert.Equal(1, original);
        }

        [Fact]
        public void TestQueueBranchesPreserveSnapshotAndActiveEnumerator()
        {
            int[] items = Enumerable.Range(1, 65).ToArray();
            var snapshot = ImmutableTreeQueue.Create(items);
            ref readonly int front = ref snapshot.PeekRef();
            using var enumerator = snapshot.GetEnumerator();

            var extended = snapshot.Enqueue(66);
            var edited = snapshot;
            foreach (int item in items)
            {
                Assert.True(enumerator.MoveNext());
                Assert.Equal(item, enumerator.Current);
                edited = edited.Dequeue(out int removed);
                Assert.Equal(item, removed);
                edited.Validate(ValidationRules.None);
                edited = edited.Enqueue(-item);
                edited.Validate(ValidationRules.None);
            }

            Assert.False(enumerator.MoveNext());
            AssertQueueOrder(edited, items.Select(item => -item).ToArray());
            Assert.Equal(Enumerable.Range(1, 66), extended);
            Assert.Equal(items, snapshot);
            Assert.Equal(1, front);
        }

        [Theory]
        [InlineData((7 * 8) + 3)]
        [InlineData((7 * 64) + 3)]
        [InlineData((7 * 512) + 3)]
        [InlineData(4096)]
        [InlineData(4099)]
        public void TestQueueRotationPreservesOrderAcrossPageAndRootBoundaries(int count)
        {
            // Exercise full pages with a short last child at each height, then a full tree and a partial new level.
            var queue = ImmutableTreeQueue.Create(Enumerable.Range(1, count).ToArray());
            for (int removed = 1; removed <= count + 1; removed++)
            {
                queue = queue.Dequeue(out int item).Enqueue(count + removed);
                Assert.Equal(removed, item);

                // Check each new front path and its forward siblings, then both sides of the next transfer.
                if (removed is 1 or 8 or 64 or 512 or 4096 || removed >= count - 1)
                {
                    Assert.Equal(removed + 1, queue.PeekRef());
                    Assert.Equal(Enumerable.Range(removed + 1, count), queue);
                    queue.Validate(removed == count ? ValidationRules.RequirePacked : ValidationRules.None);
                }
            }
        }

        [Fact]
        public void TestQueueLikeBehavior()
        {
            var queue = ImmutableTreeQueue.Create<int>();
            var reference = new Queue<int>();
            for (int i = 0; i < 2 * 4 * 4; i++)
            {
                int item = Generator.GetInt32();
                queue = queue.Enqueue(item);
                reference.Enqueue(item);
            }

            while (!queue.IsEmpty)
            {
                var expected = reference.Peek();
                Assert.Equal(expected, queue.Peek());
                Assert.Equal(expected, reference.Dequeue());

                IImmutableQueue<int> immutableQueue = queue;

                queue = queue.Dequeue(out int value);
                Assert.Equal(expected, value);
                queue.Validate(ValidationRules.None);

                Assert.Equal(reference, queue);

                // Test through the IImmutableQueue<T> interface (initialized above)
                immutableQueue = immutableQueue.Dequeue(out value);
                Assert.Equal(expected, value);
                Assert.Equal(reference, immutableQueue);
            }

            Assert.Empty(queue);
            Assert.Empty(reference);
        }

        [Fact]
        public void TestEnumerator()
        {
            ImmutableTreeQueue<int> queue = ImmutableTreeQueue<int>.Empty;
            ImmutableTreeQueue<int>.Enumerator enumerator = queue.GetEnumerator();
            Assert.Equal(0, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(0, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(0, enumerator.Current);

            // Adding an item to the queue does not invalidate an enumerator
            CollectionAssert.EnumeratorNotInvalidated(queue, () => queue.Enqueue(1));

            queue = queue.Enqueue(1);
            enumerator = queue.GetEnumerator();
            Assert.Equal(0, enumerator.Current);
            Assert.True(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);

            // Reset has no effect due to boxing the value type
            ((IEnumerator<int>)enumerator).Reset();
            Assert.Equal(1, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);
        }

        [Fact]
        public void TestCopiedEnumeratorPreservesBothRootsAfterDrainAndReset()
        {
            const int initialCount = 19;
            var items = Enumerable.Range(0, initialCount + 9).Select(i => i == 12 ? null : new object()).ToArray();
            var queue = ImmutableTreeQueue.Create(new ReadOnlySpan<object?>(items, 0, initialCount)).Dequeue();
            for (int i = initialCount; i < items.Length; i++)
                queue = queue.Enqueue(items[i]);

            // Copy at the transition from the reversed leaf to the first untouched forward leaf.
            using var enumerator = queue.GetEnumerator();
            for (int i = 1; i < 8; i++)
            {
                Assert.True(enumerator.MoveNext());
                Assert.Same(items[i], enumerator.Current);
            }

            using IEnumerator<object?> copy = enumerator;
            AssertQueueOrder(queue, items.Skip(1).ToArray());
            for (int i = 8; i < items.Length; i++)
            {
                Assert.True(enumerator.MoveNext());
                Assert.Same(items[i], enumerator.Current);
            }

            Assert.False(enumerator.MoveNext());
            Assert.Same(items[7], copy.Current);
            Assert.True(copy.MoveNext());
            Assert.Same(items[8], copy.Current);

            copy.Reset();
            Assert.Null(copy.Current);
            for (int i = 1; i < items.Length; i++)
            {
                Assert.True(copy.MoveNext());
                Assert.Same(items[i], copy.Current);
            }

            Assert.False(copy.MoveNext());
            Assert.Same(items[items.Length - 1], enumerator.Current);
        }

        [Fact]
        public void TestIEnumeratorT()
        {
            var queue = ImmutableTreeQueue.Create<int>();
            IEnumerator<int> enumerator = queue.GetEnumerator();
            Assert.Equal(0, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(0, enumerator.Current);

            // Adding an item to the queue does not invalidate an enumerator
            CollectionAssert.EnumeratorNotInvalidated(queue, () => queue.Enqueue(1));

            queue = queue.Enqueue(1);
            enumerator = queue.GetEnumerator();
            Assert.Equal(0, enumerator.Current);
            Assert.True(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);

            enumerator.Reset();
            Assert.Equal(0, enumerator.Current);
            Assert.True(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);
            enumerator.Reset();
            Assert.Equal(0, enumerator.Current);
            Assert.True(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);
        }

        private static void AssertQueueOrder<T>(ImmutableTreeQueue<T> queue, params T[] items)
        {
            var reference = new Queue<T>(items);
            Assert.Equal(reference, queue);
            while (reference.Count != 0)
            {
                Assert.Equal(reference.Peek(), queue.Peek());
                queue = queue.Dequeue(out T value);
                Assert.Equal(reference.Dequeue(), value);
                queue.Validate(ValidationRules.None);
            }

            Assert.True(queue.IsEmpty);
        }
    }
}
