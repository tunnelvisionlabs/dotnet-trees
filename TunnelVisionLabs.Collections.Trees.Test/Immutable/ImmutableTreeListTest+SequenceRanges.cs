// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(0)]
        [InlineData(8)]
        [InlineData(9)]
        [InlineData(64)]
        [InlineData(65)]
        [InlineData(513)]
        public void TestCreatePackedFromArrayAndOnePassSequence(int count)
        {
            int[] input = Enumerable.Range(1, count).ToArray();
            var fromArray = ImmutableTreeList.Create<int>(input);
            var fromIterator = SingleUse(input).ToImmutableTreeList();
            var builder = ImmutableTreeList.CreateBuilder<int>();
            builder.AddRange(SingleUse(input));
            var fromBuilder = builder.ToImmutable();
            Assert.Same(fromArray, fromArray.ToImmutableTreeList());

            Array.Clear(input, 0, input.Length);
            foreach (var result in new[] { fromArray, fromIterator, fromBuilder })
            {
                result.Validate(ValidationRules.RequirePacked);
                Assert.Equal(Enumerable.Range(1, count), result);
                if (count == 0)
                    Assert.Same(ImmutableTreeList<int>.Empty, result);
            }
        }

        [Fact]
        public void TestCreateFromCovariantArrayCopiesReferences()
        {
            var array = Enumerable.Range(0, 17).Select(i => i.ToString()).ToArray();
            var result = ImmutableTreeList.CreateRange<object>(array);
            var expected = array.ToArray();
            array[0] = "changed";
            Assert.Equal(expected, result.Cast<string>());
        }

        [Theory]
        [InlineData(3)]
        [InlineData(33)]
        [InlineData(65)]
        public void TestInsertSequenceIntoExistingTree(int index)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            int[] values = Enumerable.Range(100, 513).ToArray();
            var expected = original.Take(index).Concat(values).Concat(original.Skip(index)).ToArray();
            var inserted = original.InsertRange(index, SingleUse(values));
            var builder = original.ToBuilder();
            builder.InsertRange(index, values);
            var snapshot = builder.ToImmutable();
            Array.Clear(values, 0, values.Length);

            inserted.Validate(ValidationRules.None);
            snapshot.Validate(ValidationRules.None);
            Assert.Equal(expected, inserted);
            Assert.Equal(expected, snapshot);
            Assert.Equal(Enumerable.Range(0, 65), original);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(4)]
        [InlineData(8)]
        [InlineData(9)]
        [InlineData(10)]
        [InlineData(17)]
        [InlineData(513)]
        public void TestSplicePreparedLeavesAtEveryOffset(int count)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513));
            int[] source = Enumerable.Range(-count, count).ToArray();
            for (int index = 64; index < 72; index++)
            {
                int[] expected = original.Take(index).Concat(source).Concat(original.Skip(index)).ToArray();
                var inserted = original.InsertRange(index, source);
                inserted.Validate(ValidationRules.None);
                Assert.Equal(expected, inserted);

                var builder = original.ToBuilder();
                builder.InsertRange(index, SingleUse(source));
                builder.Validate(ValidationRules.None);
                Assert.Equal(expected, builder);
            }

            Assert.Equal(Enumerable.Range(0, 513), original);
        }

        [Fact]
        public void TestSpliceFinalizesShortTailBeforeAttachingLeaves()
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 128));
            var inserted = original.InsertRange(71, Enumerable.Range(-9, 9));
            inserted.Validate(ValidationRules.None);

            // Replace the leaf at 64 with leaves of 8, 5, and 4 items. Keep both adjacent leaves.
            object[] boundaries = { GetLeaf(inserted, 64), GetLeaf(inserted, 72), GetLeaf(inserted, 77) };
            Assert.Same(boundaries[0], GetLeaf(inserted, 71));
            Assert.Same(boundaries[1], GetLeaf(inserted, 76));
            Assert.Same(boundaries[2], GetLeaf(inserted, 80));
            Assert.NotSame(boundaries[0], boundaries[1]);
            Assert.NotSame(boundaries[1], boundaries[2]);
            Assert.Same(GetLeaf(original, 56), GetLeaf(inserted, 56));
            Assert.Same(GetLeaf(original, 72), GetLeaf(inserted, 81));

            static object GetLeaf(ImmutableTreeList<int> list, int index)
            {
                var rootField = typeof(ImmutableTreeList<int>).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic)!;
                object root = rootField.GetValue(list)!;
                var getLeaf = root.GetType().GetMethod("GetLeafNode", BindingFlags.Instance | BindingFlags.NonPublic)!;
                object result = getLeaf.Invoke(root, new object[] { index })!;
                return result.GetType().GetField("Item1")!.GetValue(result)!;
            }
        }

        [Fact]
        public void TestFailingSequenceLeavesFrozenBuilderSnapshotIntact()
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            var builder = original.ToBuilder();
            CollectionAssert.EnumeratorNotInvalidated(builder, () =>
            {
                Assert.Throws<InvalidOperationException>(() => builder.InsertRange(31, FailAfterValues()));
                Assert.Throws<InvalidOperationException>(() => builder.AddRange(FailAfterValues()));
            });
            Assert.Same(original, builder.ToImmutable());

            builder[0] = -1;
            builder.InsertRange(1, SingleUse(Enumerable.Range(100, 65)));
            builder.Validate(ValidationRules.None);
            Assert.Equal(new[] { -1 }.Concat(Enumerable.Range(100, 65)).Concat(original.Skip(1)), builder);

            static IEnumerable<int> FailAfterValues()
            {
                for (int i = 0; i < 65; i++)
                    yield return i;

                throw new InvalidOperationException("The source could not finish enumeration.");
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TestRangeEditRejectsChangesWhenSourceCompletes(bool append)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, append ? 7 : 32));
            var builder = original.ToBuilder();
            if (append)
                Assert.Throws<InvalidOperationException>(() => builder.AddRange(Items()));
            else
                Assert.Throws<InvalidOperationException>(() => builder.InsertRange(8, Items()));

            builder.Validate(ValidationRules.None);
            Assert.Equal(new[] { 99 }, builder);
            Assert.Equal(Enumerable.Range(0, append ? 7 : 32), original);

            IEnumerable<int> Items()
            {
                try
                {
                    for (int i = 0; i < 42; i++)
                        yield return 100 + i;
                }
                finally
                {
                    // The original insertion index is now outside the builder.
                    builder.Clear();
                    builder.Add(99);
                }
            }
        }

        [Fact]
        public void TestRejectedAppendPreservesSnapshotPublishedByCallback()
        {
            var builder = ImmutableTreeList.CreateRange(Enumerable.Range(0, 7)).ToBuilder();
            ImmutableTreeList<int>? published = null;
            Assert.Throws<InvalidOperationException>(() => builder.AddRange(Items()));

            builder.Validate(ValidationRules.None);
            Assert.Equal(Enumerable.Range(0, 8), builder);
            builder[0] = -1;
            Assert.Equal(Enumerable.Range(0, 8), published!);

            IEnumerable<int> Items()
            {
                for (int i = 8; i < 50; i++)
                    yield return i;

                builder.Add(7);
                published = builder.ToImmutable();
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TestRangeEditRejectsChangesDuringDisposalOfEmptySource(bool append)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            builder.Add(1);

            // Replacing an element in a writable leaf changes neither the root nor the count.
            var source = new EmptySequence(() => builder[0] = 2);
            if (append)
                Assert.Throws<InvalidOperationException>(() => builder.AddRange(source));
            else
                Assert.Throws<InvalidOperationException>(() => builder.InsertRange(0, source));

            Assert.Equal(new[] { 2 }, builder);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TestRangeEditPreservesSourceExceptionAfterCallbackEdit(bool append)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            var failure = new NotSupportedException();
            if (append)
                Assert.Same(failure, Assert.Throws<NotSupportedException>(() => builder.AddRange(Items())));
            else
                Assert.Same(failure, Assert.Throws<NotSupportedException>(() => builder.InsertRange(0, Items())));

            Assert.Equal(new[] { 1 }, builder);

            IEnumerable<int> Items()
            {
                builder.Add(1);
                yield return 2;
                throw failure;
            }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TestRangeEditPropagatesExceptionFromDispose(bool append)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            var failure = new NotSupportedException();
            var source = new EmptySequence(() =>
            {
                builder.Add(1);
                throw failure;
            });

            if (append)
                Assert.Same(failure, Assert.Throws<NotSupportedException>(() => builder.AddRange(source)));
            else
                Assert.Same(failure, Assert.Throws<NotSupportedException>(() => builder.InsertRange(0, source)));

            Assert.Equal(new[] { 1 }, builder);
        }

        private static IEnumerable<T> SingleUse<T>(IEnumerable<T> source)
        {
            bool used = false;
            return Enumerate();

            IEnumerable<T> Enumerate()
            {
                if (used)
                    throw new InvalidOperationException("The source was enumerated twice.");

                used = true;
                foreach (T value in source)
                    yield return value;
            }
        }

        private sealed class EmptySequence : IEnumerable<int>, IEnumerator<int>
        {
            private readonly Action _onDispose;

            internal EmptySequence(Action onDispose)
            {
                _onDispose = onDispose;
            }

            public int Current => throw new InvalidOperationException();

            object IEnumerator.Current => Current;

            public IEnumerator<int> GetEnumerator() => this;

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

            public bool MoveNext() => false;

            public void Reset() => throw new NotSupportedException();

            public void Dispose() => _onDispose();
        }
    }
}
