// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Fact]
        public void TestBufferedSortKeepsEqualKeyElementsAndRangeBoundaries()
        {
            var original = Enumerable.Range(0, 145).Select(i => (key: (i * 7) % 13, identity: i)).ToArray();
            var source = ImmutableTreeList.CreateRange(original);
            var comparer = Comparer<(int key, int identity)>.Create((left, right) => left.key.CompareTo(right.key));
            const int index = 7;
            const int count = 129;

            var result = source.Sort(index, count, comparer);
            result.Validate(ValidationRules.RequirePacked);
            Assert.Equal(original.Take(index), result.Take(index));
            Assert.Equal(original.Skip(index + count), result.Skip(index + count));
            var before = original.Skip(index).Take(count);
            var after = result.Skip(index).Take(count);
            Assert.Equal(before.Select(item => item.key).OrderBy(key => key), after.Select(item => item.key));
            Assert.Equal(before, after.OrderBy(item => item.identity));
            Assert.Equal(original, source);
        }

        [Fact]
        public void TestBufferedSortKeepsBuilderSnapshotAndInvalidatesEnumerator()
        {
            int[] values = Enumerable.Range(0, 257).Reverse().ToArray();
            var snapshot = ImmutableTreeList.CreateRange(values);
            var builder = snapshot.ToBuilder();
            builder[30] = -1;
            var expected = (int[])values.Clone();
            expected[30] = -1;
            Array.Sort(expected, 7, 241);

            CollectionAssert.EnumeratorInvalidated(builder, () => builder.Sort(7, 241, comparer: null));

            builder.Validate(ValidationRules.RequirePacked);
            Assert.Equal(expected, builder.ToImmutable());
            Assert.Equal(values, snapshot);
        }

        [Fact]
        public void TestBufferedSortPropagatesOriginalComparerException()
        {
            int[] values = Enumerable.Range(0, 129).Reverse().ToArray();
            var source = ImmutableTreeList.CreateRange(values);
            var exception = new IndexOutOfRangeException("comparison failed");
            int calls = 0;
            Comparison<int> comparison = (left, right) => calls++ == 0 ? left.CompareTo(right) : throw exception;
            var comparer = Comparer<int>.Create(comparison);

            Assert.Same(exception, Assert.Throws<IndexOutOfRangeException>(() => source.Sort(comparison)));
            calls = 0;
            var builder = source.ToBuilder();
            CollectionAssert.EnumeratorNotInvalidated(builder, () =>
                Assert.Same(exception, Assert.Throws<IndexOutOfRangeException>(() => builder.Sort(comparer))));
            Assert.Same(source, builder.ToImmutable());
            Assert.Equal(values, source);
        }

        [Fact]
        public void TestSortKeepsAnAlreadyOrderedSubrange()
        {
            int[] values = Enumerable.Range(0, 129).Reverse().ToArray();
            values[0] = -1;
            values[values.Length - 1] = 130;
            var source = ImmutableTreeList.CreateRange(values);
            var comparer = Comparer<int>.Create((left, right) => right.CompareTo(left));

            Assert.Same(source, source.Sort(1, 127, comparer));
            var builder = source.ToBuilder();
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.Sort(1, 127, comparer));
            Assert.Same(source, builder.ToImmutable());
        }

        [Fact]
        public void TestWritableSortKeepsEditsMadeBeforeComparerThrows()
        {
            int[] values = Enumerable.Range(0, 129).Reverse().ToArray();
            var snapshot = ImmutableTreeList.CreateRange(values);
            var builder = snapshot.ToBuilder();
            builder[0] = -1;
            var exception = new InvalidOperationException("comparison failed");
            var comparer = Comparer<int>.Create((left, right) =>
                left == 120 || right == 120 ? throw exception : left.CompareTo(right));

            Assert.Same(exception, Assert.Throws<InvalidOperationException>(() => builder.Sort(comparer)));
            Assert.Equal(new[] { -1, 121, 122, 123, 124, 125, 126, 127 }, builder.Take(8));
            Assert.Equal(values, snapshot);
        }

        [Theory]
        [InlineData(7, 1, 5, 1)]
        [InlineData(7, 1, 5, 4)]
        [InlineData(17, 5, 11, 10)]
        [InlineData(64, 0, 64, 1)]
        [InlineData(129, 7, 119, 260)]
        public void TestWritableSortDoesNotChangeSnapshotsPublishedByComparer(int count, int index, int length, int publishAt)
        {
            int[] values = Enumerable.Range(1, count).Reverse().ToArray();
            var original = ImmutableTreeList.CreateRange(values);
            var builder = original.ToBuilder();
            builder[index] = values[index];
            int[] expected = (int[])values.Clone();
            Array.Sort(expected, index, length);

            ImmutableTreeList<int>? snapshot = null;
            int[]? capturedItems = null;
            IEnumerator<int>? enumerator = null;
            int calls = 0;
            builder.Sort(index, length, Comparer<int>.Create((left, right) =>
            {
                if (++calls == publishAt)
                {
                    snapshot = builder.ToImmutable();
                    capturedItems = snapshot.ToArray();
                    enumerator = ((IEnumerable<int>)builder).GetEnumerator();
                }

                return left.CompareTo(right);
            }));

            Assert.NotNull(snapshot);
            Assert.Equal(capturedItems, snapshot);
            using (enumerator)
                Assert.Throws<InvalidOperationException>(() => enumerator!.MoveNext());

            Assert.Equal(expected, builder);
            Assert.Equal(values, original);
            builder.Validate(ValidationRules.RequirePacked);
        }

        [Theory]
        [InlineData(7)]
        [InlineData(65)]
        public void TestWritableSortProtectsSnapshotPublishedByComparable(int count)
        {
            ImmutableTreeList<PublishingSortItem>.Builder? builder = null;
            ImmutableTreeList<PublishingSortItem>? snapshot = null;
            var keys = Enumerable.Range(1, count);
            var original = ImmutableTreeList.CreateRange(keys.Reverse().Select(key => new PublishingSortItem(key, Publish)));
            builder = original.ToBuilder();
            builder[0] = original[0];
            builder.Sort();

            Assert.NotNull(snapshot);
            Assert.Equal(keys.Reverse(), snapshot!.Select(item => item.Key));
            Assert.Equal(keys, builder.Select(item => item.Key));

            void Publish() => snapshot ??= builder!.ToImmutable();
        }

        [Theory]
        [InlineData(7, false)]
        [InlineData(40, false)]
        [InlineData(40, true)]
        public void TestWritableSortPreservesPublishedSnapshotAndItemsAfterComparerThrows(int count, bool comparerEdits)
        {
            int[] values = Enumerable.Range(1, count).Reverse().ToArray();
            var original = ImmutableTreeList.CreateRange(values);
            var builder = original.ToBuilder();
            builder[0] = count;
            ImmutableTreeList<int>? snapshot = null;
            IEnumerator<int>? enumerator = null;
            var exception = new InvalidOperationException("comparison failed");
            int calls = 0;
            var comparer = Comparer<int>.Create((left, right) =>
            {
                calls++;
                if (calls == 2)
                {
                    snapshot = builder.ToImmutable();
                    enumerator = ((IEnumerable<int>)builder).GetEnumerator();
                }

                if (calls == 3)
                {
                    if (comparerEdits)
                        builder[0] = -1;

                    throw exception;
                }

                return left.CompareTo(right);
            });

            Assert.Same(exception, Assert.Throws<InvalidOperationException>(() => builder.Sort(comparer)));
            Assert.NotNull(snapshot);
            Assert.Equal(values, snapshot);
            Assert.Equal(values, original);
            int[] expected = (int[])values.Clone();
            if (comparerEdits)
                expected[0] = -1;
            else
                (expected[0], expected[1]) = (expected[1], expected[0]);

            Assert.Equal(expected, builder);
            builder.Validate(ValidationRules.RequirePacked);
            using (enumerator)
            {
                if (comparerEdits)
                    Assert.Throws<InvalidOperationException>(() => enumerator!.MoveNext());
                else
                    Assert.True(enumerator!.MoveNext());
            }
        }

        private sealed class PublishingSortItem : IComparable<PublishingSortItem>
        {
            private readonly Action _publish;

            internal PublishingSortItem(int key, Action publish)
            {
                Key = key;
                _publish = publish;
            }

            internal int Key { get; }

            public int CompareTo(PublishingSortItem? other)
            {
                _publish();
                return other == null ? 1 : Key.CompareTo(other.Key);
            }
        }
    }
}
