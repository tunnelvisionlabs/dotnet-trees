// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;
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
            var values = Enumerable.Range(0, 129).Reverse().Select(i => (key: i / 3, identity: i)).ToArray();
            values[0] = (-1, values[0].identity);
            values[values.Length - 1] = (130, values[values.Length - 1].identity);
            var source = ImmutableTreeList.CreateRange(values);
            int comparisons = 0;
            var comparer = Comparer<(int key, int identity)>.Create((left, right) =>
            {
                comparisons++;
                return right.key.CompareTo(left.key);
            });

            Assert.Same(source, source.Sort(1, 127, comparer));
            comparisons = 0;
            var builder = source.ToBuilder();
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.Sort(1, 127, comparer));
            Assert.Equal(126, comparisons);
            Assert.Equal(values, builder);
            Assert.Equal(values, source);
        }

        [Theory]
        [InlineData(31)]
        [InlineData(32)]
        [InlineData(33)]
        [InlineData(65)]
        public void TestOrderedBuilderSortKeepsSubsequentRemovalsVisible(int count)
        {
            var values = Enumerable.Range(1, count);
            var source = ImmutableTreeList.CreateRange(values);
            var builder = source.ToBuilder();
            builder.Sort();

            Assert.Equal(1, builder.RemoveAll(_ => builder.Count == count));
            Assert.Equal(values.Skip(1), builder);
            Assert.Equal(values, source);
        }

        [Theory]
        [InlineData(31, 0)]
        [InlineData(32, 0)]
        [InlineData(33, 0)]
        [InlineData(65, 56)]
        public void TestOrderedBuilderSortKeepsLaterPartialSortEdits(int count, int index)
        {
            int[] values = Enumerable.Range(1, count).ToArray();
            var source = ImmutableTreeList.CreateRange(values);
            var builder = source.ToBuilder();
            builder.Sort();

            int comparisons = 0;
            var exception = new InvalidOperationException("comparison failed");
            var comparer = Comparer<int>.Create((left, right) => ++comparisons == 2 ? throw exception : right.CompareTo(left));
            Assert.Same(exception, Assert.Throws<InvalidOperationException>(() => builder.Sort(index, 4, comparer)));

            int[] expected = (int[])values.Clone();
            (expected[index], expected[index + 1]) = (expected[index + 1], expected[index]);
            Assert.Equal(expected, builder);
            Assert.Equal(values, source);
            builder.Validate(ValidationRules.RequirePacked);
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
        [InlineData(7, 4, true)]
        [InlineData(40, 4, true)]
        [InlineData(65, 35, true)]
        [InlineData(40, 4, false)]
        public void TestSortCommitsOnlyTheRangeAfterComparerEditsWritableBuilder(int count, int publishAt, bool writable)
        {
            int[] values = Enumerable.Range(1, count).Reverse().ToArray();
            var source = ImmutableTreeList.CreateRange(values);
            var builder = source.ToBuilder();
            if (writable)
                builder[1] = source[1];

            ImmutableTreeList<int>? beforeEdit = null;
            ImmutableTreeList<int>? afterEdit = null;
            int calls = 0;
            var comparer = Comparer<int>.Create((left, right) =>
            {
                if (++calls == 1)
                {
                    beforeEdit = builder.ToImmutable();
                    builder[0] = -76;
                    builder[count - 1] = -77;
                    builder.Add(-88);
                }
                else if (calls == publishAt)
                {
                    afterEdit = builder.ToImmutable();
                }

                return left.CompareTo(right);
            });

            builder.Sort(1, count - 2, comparer);

            Assert.NotNull(beforeEdit);
            Assert.NotNull(afterEdit);
            Assert.Equal(values, beforeEdit);
            Assert.Equal(values, source);
            int[] edited = values.Concat(new[] { -88 }).ToArray();
            edited[0] = -76;
            edited[count - 1] = -77;
            Assert.Equal(edited, afterEdit);
            int[] expected = writable ? edited : (int[])values.Clone();
            Array.Sort(expected, 1, count - 2);
            Assert.Equal(expected, builder);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestWritableSortKeepsComparerEditsWhenRangeNoLongerFits()
        {
            var values = Enumerable.Range(1, 40).Reverse();
            var source = ImmutableTreeList.CreateRange(values);
            var builder = source.ToBuilder();
            builder[0] = source[0];
            ImmutableTreeList<int>? snapshot = null;
            bool edited = false;
            builder.Sort(0, 39, Comparer<int>.Create((left, right) =>
            {
                if (!edited)
                {
                    edited = true;
                    builder.Clear();
                    builder.Add(77);
                    snapshot = builder.ToImmutable();
                }

                return left.CompareTo(right);
            }));

            Assert.Equal(new[] { 77 }, builder);
            Assert.Same(snapshot, builder.ToImmutable());
            Assert.Equal(values, source);
        }

        [Fact]
        public void TestWritableSortKeepsComparerEditsThatShiftOrOverlapTheRange()
        {
            Verify(builder => builder.Insert(0, 7), new[] { 7, 6, 5, 4, 3, 2, 1 });
            Verify(builder => builder.RemoveAt(0), new[] { 5, 4, 3, 2, 1 });
            Verify(builder => builder.Insert(2, 7), new[] { 6, 5, 7, 4, 3, 2, 1 });
            Verify(builder => builder.RemoveAt(2), new[] { 6, 5, 3, 2, 1 });
            Verify(builder => builder[2] = -7, new[] { 6, 5, -7, 3, 2, 1 });
            Verify(builder => builder.Reverse(0, 2), new[] { 5, 6, 4, 3, 2, 1 });
            Verify(builder => builder.Sort(0, 2, comparer: null), new[] { 5, 6, 4, 3, 2, 1 });
            Verify(builder => builder.InsertRange(1, new[] { 7, 8 }), new[] { 6, 7, 8, 5, 4, 3, 2, 1 });
            Verify(builder => builder.RemoveRange(0, 1), new[] { 5, 4, 3, 2, 1 });
            Verify(builder => builder.RemoveAll(value => value == 6), new[] { 5, 4, 3, 2, 1 });
            Verify(builder => builder.RemoveAll(value => value == 6), new[] { 5, 4, 3, 2, 1 }, publishBeforeEdit: true);
            Verify(ShiftOnWorker, new[] { 5, 4, 3, 2, 1, 7 });

            static void ShiftOnWorker(ImmutableTreeList<int>.Builder builder)
            {
                // The comparer waits for the worker before the sort resumes.
                Task.Run(() =>
                {
                    builder.RemoveAt(0);
                    builder.Add(7);
                }).GetAwaiter().GetResult();
            }

            static void Verify(Action<ImmutableTreeList<int>.Builder> edit, int[] expected, bool publishBeforeEdit = false)
            {
                int[] values = { 6, 5, 4, 3, 2, 1 };
                var source = ImmutableTreeList.CreateRange(values);
                var builder = source.ToBuilder();
                builder[0] = values[0];
                ImmutableTreeList<int>? snapshot = null;
                builder.Sort(1, 3, Comparer<int>.Create((left, right) =>
                {
                    if (snapshot == null)
                    {
                        if (publishBeforeEdit)
                            builder.ToImmutable();

                        edit(builder);
                        snapshot = builder.ToImmutable();
                    }

                    return left.CompareTo(right);
                }));

                Assert.Equal(expected, builder);
                Assert.Equal(expected, snapshot);
                Assert.Equal(values, source);
                builder.Validate(ValidationRules.None);
            }
        }

        [Fact]
        public void TestWritableSortAppliesAfterFrozenRemovalOutsideTheRange()
        {
            var source = ImmutableTreeList.Create(6, 5, 4, 3, 2, 1);
            var builder = source.ToBuilder();
            builder[0] = source[0];
            ImmutableTreeList<int>? snapshot = null;
            builder.Sort(1, 3, Comparer<int>.Create((left, right) =>
            {
                if (snapshot == null)
                {
                    snapshot = builder.ToImmutable();
                    Assert.Equal(1, builder.RemoveAll(value => value == 1));
                }

                return left.CompareTo(right);
            }));

            Assert.Equal(new[] { 6, 3, 4, 5, 2 }, builder);
            Assert.Equal(new[] { 6, 5, 4, 3, 2, 1 }, snapshot);
            Assert.Equal(new[] { 6, 5, 4, 3, 2, 1 }, source);
        }

        [Fact]
        public void TestWritableSortTracksEditsFromNestedComparer()
        {
            var builder = ImmutableTreeList.Create(6, 5, 4, 3, 2, 1).ToBuilder();
            builder[0] = 6;
            bool nested = false;
            builder.Sort(1, 3, Comparer<int>.Create((left, right) =>
            {
                if (!nested)
                {
                    nested = true;
                    builder.Sort(4, 2, Comparer<int>.Create((x, y) =>
                    {
                        builder[2] = -7;
                        return x.CompareTo(y);
                    }));
                }

                return left.CompareTo(right);
            }));

            Assert.Equal(new[] { 6, 5, -7, 3, 1, 2 }, builder);
        }

        [Fact]
        public void TestWritableSortKeepsWorkingAfterNestedSortOnAnotherBuilderThrows()
        {
            var builder = ImmutableTreeList.Create(6, 5, 4, 3, 2, 1).ToBuilder();
            builder[0] = 6;
            var other = builder.ToImmutable().ToBuilder();
            builder[0] = other[0] = 6;
            bool nested = false;
            var error = new InvalidOperationException();
            builder.Sort(1, 3, Comparer<int>.Create((left, right) =>
            {
                if (!nested)
                {
                    nested = true;
                    Assert.Same(error, Assert.Throws<InvalidOperationException>(() => other.Sort((x, y) =>
                    {
                        other.RemoveAt(0);
                        throw error;
                    })));
                    builder.Add(7);
                }

                return left.CompareTo(right);
            }));

            Assert.Equal(new[] { 6, 3, 4, 5, 2, 1, 7 }, builder);
            Assert.Equal(new[] { 5, 4, 3, 2, 1 }, other);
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
