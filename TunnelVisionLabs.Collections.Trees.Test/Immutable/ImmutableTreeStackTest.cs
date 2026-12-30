// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using System.Linq.Expressions;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public class ImmutableTreeStackTest
    {
        [Fact]
        public void TestEmptyImmutableTreeStack()
        {
            var stack = ImmutableTreeStack.Create<int>();
            Assert.Same(ImmutableTreeStack<int>.Empty, stack);
            Assert.Same(stack, ImmutableTreeStack.CreateRange(new int[0]));
            Assert.Same(stack, ImmutableTreeStack.CreateRange(Enumerable.Range(0, 1).Where(_ => false)));
            Assert.Empty(stack);
        }

        [Fact]
        public void TestSingleElementStack()
        {
            var value = Generator.GetInt32();
            var queue = ImmutableTreeStack.Create(value);
            Assert.Equal(new[] { value }, queue);
        }

        [Fact]
        public void TestMultipleElementStack()
        {
            var values = new[] { Generator.GetInt32(), Generator.GetInt32(), Generator.GetInt32() };
            AssertStackOrder(ImmutableTreeStack.Create(values), values);
        }

        [Fact]
        public void TestImmutableTreeStackCreateValidation()
        {
            Assert.Throws<ArgumentNullException>("items", () => ImmutableTreeStack.Create<int>(null!));
            Assert.Throws<ArgumentNullException>("items", () => ImmutableTreeStack.Create<object>((string[])null!));
        }

        [Fact]
        public void TestCreateAndCreateRangeCopyCovariantArray()
        {
            string[] items = { "a", "b" };
            var stack = ImmutableTreeStack.Create<object>(items);
            var range = ImmutableTreeStack.CreateRange<object>(items);
            items[0] = "changed";
            AssertStackOrder(stack, "a", "b");
            AssertStackOrder(range, "a", "b");
        }

        [Fact]
        public void TestExpandedCreateArgumentsStillBindToArrayInExpressionTrees()
        {
            AssertStackOrder(ImmutableTreeStack.Create(1, 2, 2), 1, 2, 2);
            Expression<Func<ImmutableTreeStack<int>>> create = () => ImmutableTreeStack.Create(1, 2, 2);
            var call = Assert.IsAssignableFrom<MethodCallExpression>(create.Body);
            Assert.Equal(typeof(int[]), Assert.Single(call.Arguments).Type);
        }

        [Fact]
        public void TestCreateFromSpanCopiesOnlyTheSlice()
        {
            Assert.Same(ImmutableTreeStack<int>.Empty, ImmutableTreeStack.Create(default(ReadOnlySpan<int>)));

            int[] items = { -1, 1, 2, 3, 4, 5, 6, 7, 8, 8, 9, -2 };
            var single = ImmutableTreeStack.Create(new ReadOnlySpan<int>(items, 1, 1));
            var slice = ImmutableTreeStack.Create(new ReadOnlySpan<int>(items, 1, 10));
            Array.Clear(items, 0, items.Length);

            AssertStackOrder(single, 1);
            slice.Validate(ValidationRules.RequirePacked);
            AssertStackOrder(slice, 1, 2, 3, 4, 5, 6, 7, 8, 8, 9);
        }

        [Fact]
        public void TestCollectionExpressionsPreserveOrderAndCopySpreadElements()
        {
            int[] middle = { 2, 3 };
            ImmutableTreeStack<int> empty =
                [];
            ImmutableTreeStack<int> populated =
                [1, 2, 2];
            ImmutableTreeStack<int> spread =
                [1, ..middle, 4];

            middle[0] = -1;
            Assert.Same(ImmutableTreeStack<int>.Empty, empty);
            AssertStackOrder(populated, 1, 2, 2);
            AssertStackOrder(spread, 1, 2, 3, 4);
        }

        [Fact]
        public void TestImmutableTreeStackCreateRange()
        {
            var values = new[] { Generator.GetInt32(), Generator.GetInt32(), Generator.GetInt32() };
            var queue = ImmutableTreeStack.CreateRange(values);
            Assert.Equal(Enumerable.Reverse(values), queue);
        }

        [Fact]
        public void TestCreateRangePacksStackInOnePass()
        {
            int passes = 0;
            var stack = ImmutableTreeStack.CreateRange(Items());
            Assert.Equal(1, passes);
            stack.Validate(ValidationRules.RequirePacked);
            AssertStackOrder(stack, Enumerable.Range(1, 65).ToArray());

            IEnumerable<int> Items()
            {
                passes++;
                for (int i = 1; i <= 65; i++)
                    yield return i;
            }
        }

        [Fact]
        public void TestImmutableTreeStackCreateRangeValidation()
        {
            Assert.Throws<ArgumentNullException>("items", () => ImmutableTreeStack.CreateRange<int>(null!));
        }

        [Fact]
        public void TestPush()
        {
            int value = Generator.GetInt32();

            var stack = ImmutableTreeStack.Create<int>();
            Assert.Empty(stack);

            // Push doesn't change the original stack
            stack.Push(value);
            Assert.Empty(stack);

            stack = stack.Push(value);
            Assert.Single(stack);
            Assert.Equal(value, stack.Peek());
            int[] expected = { value };
            int[] actual = stack.ToArray();
            Assert.Equal(expected, actual);

            // Test through the IImmutableStack<T> interface
            IImmutableStack<int> immutableStack = stack;
            immutableStack.Push(Generator.GetInt32());
            Assert.Equal(expected, immutableStack);

            int nextValue = Generator.GetInt32();
            immutableStack = immutableStack.Push(nextValue);
            Assert.Equal(new[] { nextValue, value }, immutableStack);
        }

        [Fact]
        public void TestClear()
        {
            ImmutableTreeStack<int> stack = ImmutableTreeStack<int>.Empty;

            Assert.Same(stack, stack.Clear());

            foreach (int item in Enumerable.Range(0, 10))
                stack = stack.Push(item);

            Assert.NotEmpty(stack);
            Assert.Same(ImmutableTreeStack<int>.Empty, stack.Clear());

            // Test through the IImmutableStack<T> interface
            IImmutableStack<int> immutableStack = stack;
            Assert.NotEmpty(immutableStack);
            Assert.Same(ImmutableTreeStack<int>.Empty, immutableStack.Clear());
        }

        [Fact]
        public void TestEmptyStack()
        {
            ImmutableTreeStack<int> stack = ImmutableTreeStack<int>.Empty;
            Assert.True(stack.IsEmpty);
            Assert.Throws<InvalidOperationException>(() => stack.Peek());
            Assert.Throws<InvalidOperationException>(() => stack.PeekRef());
            Assert.Throws<InvalidOperationException>(() => stack.Pop());
        }

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(65)]
        public void TestPeekRefPreservesOriginalTopAcrossStackUpdates(int count)
        {
            var stack = ImmutableTreeStack.CreateRange(Enumerable.Range(1, count));
            ref readonly int original = ref stack.PeekRef();
            Assert.Equal(count, original);
            Assert.Equal(stack.Peek(), original);

            stack = stack.Push(count + 1);
            Assert.Equal(count + 1, stack.PeekRef());
            Assert.Equal(count, original);
            for (int expected = count; expected >= 1; expected--)
            {
                stack = stack.Pop();
                ref readonly int top = ref stack.PeekRef();
                Assert.Equal(expected, top);
                Assert.Equal(stack.Peek(), top);
            }

            Assert.Equal(count, original);
        }

        [Fact]
        public void TestStackBranchesPreserveSnapshotAndActiveEnumerator()
        {
            int[] items = Enumerable.Range(1, 65).ToArray();
            var snapshot = ImmutableTreeStack.Create(items);
            ref readonly int top = ref snapshot.PeekRef();
            using var enumerator = snapshot.GetEnumerator();

            var extended = snapshot.Push(66);
            var edited = snapshot;
            foreach (int item in Enumerable.Reverse(items))
            {
                Assert.True(enumerator.MoveNext());
                Assert.Equal(item, enumerator.Current);
                edited = edited.Push(-item);
                edited.Validate(ValidationRules.RequirePacked);
                edited = edited.Pop(out int added);
                Assert.Equal(-item, added);
                edited = edited.Pop(out int removed);
                Assert.Equal(item, removed);
                edited.Validate(ValidationRules.RequirePacked);
            }

            Assert.False(enumerator.MoveNext());
            Assert.True(edited.IsEmpty);
            Assert.Equal(Enumerable.Range(1, 66).Reverse(), extended);
            Assert.Equal(Enumerable.Reverse(items), snapshot);
            Assert.Equal(65, top);
        }

        [Fact]
        public void TestStackLikeBehavior()
        {
            var stack = ImmutableTreeStack.Create<int>();
            var reference = new Stack<int>();

            // Grow past a full parent of leaves. Only the last node at each level may be partially filled.
            for (int i = 0; i < (8 * 8) + 3; i++)
            {
                int item = Generator.GetInt32();
                stack = stack.Push(item);
                stack.Validate(ValidationRules.RequirePacked);
                reference.Push(item);
            }

            while (!stack.IsEmpty)
            {
                var expected = reference.Peek();
                Assert.Equal(expected, stack.Peek());
                Assert.Equal(expected, reference.Pop());

                IImmutableStack<int> immutableStack = stack;

                stack = stack.Pop(out int value);
                Assert.Equal(expected, value);
                stack.Validate(ValidationRules.RequirePacked);

                Assert.Equal(reference, stack);

                // Test through the IImmutableStack<T> interface (initialized above)
                immutableStack = immutableStack.Pop(out value);
                Assert.Equal(expected, value);
                Assert.Equal(reference, immutableStack);
            }

            Assert.Empty(stack);
            Assert.Empty(reference);
        }

        [Fact]
        public void TestEnumerator()
        {
            ImmutableTreeStack<int> stack = ImmutableTreeStack<int>.Empty;
            ImmutableTreeStack<int>.Enumerator enumerator = stack.GetEnumerator();
            Assert.Equal(0, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(0, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(0, enumerator.Current);

            // Adding an item to the stack does not invalidate an enumerator
            CollectionAssert.EnumeratorNotInvalidated(stack, () => stack.Push(1));

            stack = stack.Push(1);
            enumerator = stack.GetEnumerator();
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
        public void TestCopiedEnumeratorKeepsIndependentPositionAcrossLeafParents()
        {
            const int count = (8 * 8 * 8) + 3;
            const int copiedAt = count - 3 - 8 + 1;
            var stack = ImmutableTreeStack.CreateRange(Enumerable.Range(1, count));
            using var enumerator = stack.GetEnumerator();

            // Pass the partial leaf and finish one full leaf before copying the traversal state.
            for (int expected = count; expected >= copiedAt; expected--)
            {
                Assert.True(enumerator.MoveNext());
                Assert.Equal(expected, enumerator.Current);
            }

            using IEnumerator<int> copy = enumerator;
            for (int expected = copiedAt - 1; expected >= 1; expected--)
            {
                Assert.True(enumerator.MoveNext());
                Assert.Equal(expected, enumerator.Current);
            }

            Assert.False(enumerator.MoveNext());
            Assert.False(enumerator.MoveNext());
            Assert.Equal(1, enumerator.Current);
            Assert.Equal(copiedAt, copy.Current);
            Assert.True(copy.MoveNext());
            Assert.Equal(copiedAt - 1, copy.Current);

            copy.Reset();
            Assert.Equal(0, copy.Current);
            for (int expected = count; expected >= copiedAt - 1; expected--)
            {
                Assert.True(copy.MoveNext());
                Assert.Equal(expected, copy.Current);
            }

            Assert.Equal(1, enumerator.Current);
        }

        [Fact]
        public void TestIEnumeratorT()
        {
            var stack = ImmutableTreeStack.Create<int>();
            IEnumerator<int> enumerator = stack.GetEnumerator();
            Assert.Equal(0, enumerator.Current);
            Assert.False(enumerator.MoveNext());
            Assert.Equal(0, enumerator.Current);

            // Adding an item to the stack does not invalidate an enumerator
            CollectionAssert.EnumeratorNotInvalidated(stack, () => stack.Push(1));

            stack = stack.Push(1);
            enumerator = stack.GetEnumerator();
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

        private static void AssertStackOrder<T>(ImmutableTreeStack<T> stack, params T[] items)
        {
            var reference = new Stack<T>(items);
            Assert.Equal(reference, stack);
            while (reference.Count != 0)
            {
                Assert.Equal(reference.Peek(), stack.Peek());
                stack = stack.Pop(out T value);
                Assert.Equal(reference.Pop(), value);
            }

            Assert.True(stack.IsEmpty);
        }
    }
}
