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
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void TestRemoveAllVisitsEachItemOnceInOrder(bool writable, bool alternating)
        {
            int[] values = Enumerable.Range(0, 513).ToArray();
            var tree = ImmutableTreeList.CreateRange(values);
            var builder = tree.ToBuilder();
            var seen = new List<int>();
            bool Include(int value) => alternating ? (value & 1) == 0 : value >= 63 && value <= 193;

            if (writable)
            {
                builder[0] = values[0] = -1;
                int removed = builder.RemoveAll(Record);
                Assert.Equal(values.Count(Include), removed);
                builder.Validate(ValidationRules.None);
                Assert.Equal(values.Where(value => !Include(value)), builder);
            }
            else
            {
                var result = tree.RemoveAll(Record);
                result.Validate(ValidationRules.None);
                Assert.Equal(values.Where(value => !Include(value)), result);
            }

            Assert.Equal(values, seen);
            Assert.Equal(Enumerable.Range(0, 513), tree);

            bool Record(int value)
            {
                seen.Add(value);
                return Include(value);
            }
        }

        [Fact]
        public void TestRemoveAllSharesLeavesBetweenSparseRuns()
        {
            var values = Enumerable.Range(0, 65_536);
            var tree = ImmutableTreeList.CreateRange(values);
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(visited++, value);
                return value % 1_024 == 0 && value / 1_024 < 9;
            });

            Assert.Equal(tree.Count, visited);
            result.Validate(ValidationRules.None);
            Assert.Equal(values.Where(i => i % 1_024 != 0 || i >= 9 * 1_024), result);
            for (int run = 0; run < 9; run++)
            {
                int index = (run * 1_024) + 512;
                Assert.Same(GetLeaf(tree, index), GetLeaf(result, index - run - 1));
            }
        }

        [Theory]
        [InlineData(65)]
        [InlineData(129)]
        public void TestRemoveAllWithMultipleBatchesOfSparseRuns(int matches)
        {
            int[] values = Enumerable.Range(0, 8_192).ToArray();
            var tree = ImmutableTreeList.CreateRange(values);
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(values[visited++], value);
                return value % 32 == 0 && value / 32 < matches;
            });

            Assert.Equal(values.Length, visited);
            Assert.Equal(values.Where(i => i % 32 != 0 || i / 32 >= matches), result);
            result.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(63)]
        [InlineData(64)]
        public void TestRemoveAllSharesLeavesBetweenIsolatedMatches(int spacing)
        {
            var values = Enumerable.Range(0, 4_096);
            var tree = ImmutableTreeList.CreateRange(values);
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(visited++, value);
                return value % spacing == 0;
            });

            Assert.Equal(tree.Count, visited);
            Assert.Equal(values.Where(value => value % spacing != 0), result);
            result.Validate(ValidationRules.None);

            // Copying these untouched leaves is particularly costly for wide values.
            for (int i = 32; i < tree.Count; i += spacing)
                Assert.Same(GetLeaf(tree, i), GetLeaf(result, i - (i / spacing) - 1));
        }

        [Fact]
        public void TestRemoveAllSharesSparseRegionsOnBothSidesOfDenseMatches()
        {
            var values = Enumerable.Range(0, 16_384);
            var tree = ImmutableTreeList.CreateRange(values);
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(visited++, value);
                return Matches(value);
            });

            Assert.Equal(tree.Count, visited);
            Assert.Equal(values.Where(value => !Matches(value)), result);
            Assert.Equal(values, tree);
            result.Validate(ValidationRules.None);
            foreach (int i in new[] { 2_048, 12_000 })
                Assert.Same(GetLeaf(tree, i), GetLeaf(result, i - values.Take(i).Count(Matches)));

            bool Matches(int value) => value >= 4_096 && value < 8_192 ? (value & 1) == 0 : value % 63 == 0;
        }

        [Theory]
        [InlineData(0, 65, false)]
        [InlineData(512, 66, true)]
        public void TestRemoveAllSharesLeavesOutsideClusteredRuns(int start, int matches, bool secondCluster)
        {
            var values = Enumerable.Range(0, 4_096);
            var tree = ImmutableTreeList.CreateRange(values);
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(visited++, value);
                return Matches(value);
            });

            Assert.Equal(tree.Count, visited);
            Assert.Equal(values.Where(i => !Matches(i)), result);
            foreach (int index in new[] { 256, 2_048, 4_000 })
                Assert.Same(GetLeaf(tree, index), GetLeaf(result, index - values.Take(index).Count(Matches)));
            result.Validate(ValidationRules.None);

            bool Matches(int value) => (value & 1) == 0
                && ((value >= start && value < start + (2 * matches)) || (secondCluster && value >= 3_072 && value < 3_204));
        }

        [Theory]
        [InlineData(0, 64)]
        [InlineData(0, 65)]
        [InlineData(0, 66)]
        [InlineData(32_768, 65)]
        public void TestRemoveAllPacksDenseRunsAndSharesOutsideLeaves(int start, int groups)
        {
            var values = Enumerable.Range(0, 65_536);
            var tree = ImmutableTreeList.CreateRange(values);
            int end = start + (groups * 32);
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(visited++, value);
                return value >= start && value < end && value % 32 < 31;
            });

            Assert.Equal(tree.Count, visited);
            var survivors = Enumerable.Range(1, groups).Select(i => start + (i * 32) - 1);
            Assert.Equal(values.Take(start).Concat(survivors).Concat(values.Skip(end)), result);
            result.Validate(ValidationRules.None);

            // The survivors of consecutive long runs should fill leaves together,
            // while the unchanged regions on either side retain their original leaves.
            for (int i = start; i + 8 < start + groups; i += 8)
                Assert.Same(GetLeaf(result, i), GetLeaf(result, i + 7));
            if (start > 0)
                Assert.Same(GetLeaf(tree, start / 2), GetLeaf(result, start / 2));
            Assert.Same(GetLeaf(tree, end + 512), GetLeaf(result, start + groups + 512));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(9)]
        [InlineData(32)]
        public void TestRemoveAllPacksSparseSurvivorsInOrder(int survivors)
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65_536));
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(visited++, value);
                return value % 64 < 64 - survivors;
            });

            Assert.Equal(tree.Count, visited);
            Assert.Equal(Enumerable.Range(1, 1_024).SelectMany(i => Enumerable.Range((i * 64) - survivors, survivors)), result);
            result.Validate(ValidationRules.RequirePacked);
        }

        [Theory]
        [InlineData(3, false, 0)]
        [InlineData(3, true, 0)]
        [InlineData(3, false, 1)]
        [InlineData(3, true, 1)]
        [InlineData(65, false, 18)]
        [InlineData(65, false, 19)]
        [InlineData(65, true, 19)]
        [InlineData(65, false, 64)]
        [InlineData(65, true, 64)]
        public void TestBuilderRemoveAllStopsAfterGrowth(int count, bool writable, int editAt)
        {
            var values = Enumerable.Range(0, count);
            var original = ImmutableTreeList.CreateRange(values);
            var builder = original.ToBuilder();
            if (writable)
                builder[0] = 0;

            // Alternating matches fill the first batch of runs. The frozen scan searches
            // for the next match at 18 and begins packing the following elements at 19.
            int calls = 0;
            Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value =>
            {
                Assert.Equal(calls++, value);
                if (value == editAt)
                    builder.Add(count);

                return (value & 1) == 0;
            }));

            Assert.Equal(editAt + 1, calls);
            var expected = values.Where(value => !writable || value >= editAt || (value & 1) != 0);
            Assert.Equal(expected.Concat(new[] { count }), builder);
            Assert.Equal(values, original);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(3, false)]
        [InlineData(3, true)]
        [InlineData(17, false)]
        [InlineData(17, true)]
        public void TestBuilderRemoveAllRejectsRootReplacement(int count, bool writable)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(1, count));
            var builder = original.ToBuilder();
            if (writable)
                builder[0] = 1;

            int calls = 0;
            Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value =>
            {
                Assert.Equal(1, value);
                calls++;
                builder.Clear();
                builder.Add(400);
                return true;
            }));

            Assert.Equal(1, calls);
            Assert.Equal(new[] { 400 }, builder);
            Assert.Equal(Enumerable.Range(1, count), original);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestBuilderRemoveAllRejectsReplacementOnLastElement(bool writable)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            var builder = original.ToBuilder();
            if (writable)
                builder[0] = 0;

            Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value =>
            {
                if (value == 64)
                    builder[0] = -1;

                return false;
            }));

            Assert.Equal(-1, builder[0]);
            Assert.Equal(65, builder.Count);
            Assert.Equal(0, original[0]);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void TestBuilderRemoveAllRejectsInvalidatingNoOp(bool writable, bool nestedRemoval)
        {
            var builder = ImmutableTreeList.CreateRange(Enumerable.Range(1, 17)).ToBuilder();
            if (writable)
                builder[0] = 1;

            int calls = 0;
            Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value =>
            {
                calls++;
                if (value == 2)
                {
                    if (nestedRemoval)
                        Assert.Equal(0, builder.RemoveAll(_ => false));
                    else
                        builder.InsertRange(0, new int[0]);
                }

                return true;
            }));

            Assert.Equal(2, calls);
            Assert.Equal(writable ? Enumerable.Range(2, 16) : Enumerable.Range(1, 17), builder);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestBuilderRemoveAllAllowsEmptyRangeRemoval()
        {
            var builder = ImmutableTreeList.Create(1, 2, 3).ToBuilder();
            Assert.Equal(1, builder.RemoveAll(value =>
            {
                builder.RemoveRange(0, 0);
                return value == 2;
            }));
            Assert.Equal(new[] { 1, 3 }, builder);
        }

        [Fact]
        public void TestBuilderRemoveAllRejectsInvalidatingRangeOperations()
        {
            Check(builder => builder.Reverse(0, 1));
            Check(builder => builder.Sort(0, 1, comparer: null));

            static void Check(Action<ImmutableTreeList<int>.Builder> edit)
            {
                var builder = ImmutableTreeList.CreateRange(Enumerable.Range(1, 17)).ToBuilder();
                builder[0] = 1;
                Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value =>
                {
                    Assert.Equal(1, value);
                    edit(builder);
                    return false;
                }));

                Assert.Equal(Enumerable.Range(1, 17), builder);
                builder.Validate(ValidationRules.None);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestBuilderRemoveAllPreservesPredicateFailureAfterEdit(bool writable)
        {
            var builder = ImmutableTreeList.Create(1, 2, 3).ToBuilder();
            if (writable)
                builder[0] = 1;

            var failure = new ApplicationException();
            var actual = Assert.Throws<ApplicationException>(() => builder.RemoveAll(value =>
            {
                if (value == 1)
                    return true;

                builder.Add(4);
                throw failure;
            }));

            Assert.Same(failure, actual);
            Assert.Equal(writable ? new[] { 2, 3, 4 } : new[] { 1, 2, 3, 4 }, builder);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestBuilderRemoveAllRejectsPartialSortAfterComparerFailure()
        {
            var builder = ImmutableTreeList.Create(3, 2, 1).ToBuilder();
            builder[0] = 3;
            var failure = new ApplicationException();
            int comparisons = 0;
            Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value =>
            {
                Assert.Equal(3, value);
                Assert.Same(failure, Assert.Throws<ApplicationException>(() => builder.Sort((left, right) =>
                    ++comparisons == 2 ? throw failure : left.CompareTo(right))));
                return true;
            }));

            Assert.Equal(new[] { 2, 3, 1 }, builder);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestBuilderRemoveAllChecksSharedRootAfterTailRemoval()
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 9));
            var builder = original.ToBuilder();
            Assert.Equal(1, builder.RemoveAll(value => value == 8));

            Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value =>
            {
                if (value == 1)
                    builder.RemoveAt(builder.Count - 1);

                return true;
            }));

            Assert.Equal(Enumerable.Range(1, 6), builder);
            Assert.Equal(Enumerable.Range(0, 9), original);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestBuilderNoOpInsertRangeAndRemoveAllInvalidateEnumerators()
        {
            var builder = ImmutableTreeList.Create(1, 2, 3).ToBuilder();
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.InsertRange(0, new int[0]));
            CollectionAssert.EnumeratorInvalidated(builder, () => Assert.Equal(0, builder.RemoveAll(_ => false)));
            Assert.Equal(new[] { 1, 2, 3 }, builder);
        }

        [Theory]
        [InlineData(8)]
        [InlineData(64)]
        public void TestRemoveAllAfterRemovingASharedSubtree(int count)
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(1, count * 2));
            var builder = tree.ToBuilder();
            Assert.Equal(count, builder.RemoveAll(value => value <= count));
            Assert.Equal(1, builder.RemoveAll(_ => builder.Count == count));
            Assert.Equal(Enumerable.Range(count + 2, count - 1), builder);
            Assert.Equal(Enumerable.Range(1, count * 2), tree);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(8, false)]
        [InlineData(8, true)]
        [InlineData(64, false)]
        [InlineData(64, true)]
        public void TestBuilderRemoveAllSharesTheSurvivingSubtree(int count, bool editedTail)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, count + 1));
            var builder = original.ToBuilder();
            int target = editedTail ? -1 : count;
            if (editedTail)
                builder[count] = target;

            Assert.Equal(1, builder.RemoveAll(value => value == target));
            var snapshot = builder.ToImmutable();
            Assert.Same(snapshot, builder.ToImmutable());
            for (int i = 0; i < count; i += 8)
                Assert.Same(GetLeaf(original, i), GetLeaf(snapshot, i));

            Assert.Equal(count, builder.RemoveAll(_ => builder.Count == count));
            Assert.Equal(Enumerable.Range(0, count), snapshot);
            Assert.Equal(Enumerable.Range(0, count + 1), original);
        }

        [Theory]
        [InlineData(8, false)]
        [InlineData(8, true)]
        [InlineData(64, false)]
        [InlineData(64, true)]
        [InlineData(512, false)]
        [InlineData(512, true)]
        public void TestBuilderRemoveAllObservesUnpublishedTailRemoval(int count, bool editedTail)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, count + 1));
            var builder = original.ToBuilder();
            int target = editedTail ? -1 : count;
            if (editedTail)
                builder[count] = target;

            Assert.Equal(1, builder.RemoveAll(value => value == target));
            builder.AddRange(ImmutableTreeList<int>.Empty);
            Assert.Equal(0, builder.RemoveAll(_ => false));
            Assert.Equal(1, builder.RemoveAll(_ => builder.Count == count));
            Assert.Equal(Enumerable.Range(1, count - 1), builder);
            Assert.Equal(Enumerable.Range(0, count + 1), original);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestBuilderConvertAllLeavesSharedRemoveAllSurvivorsUnpublished()
        {
            var builder = ImmutableTreeList.CreateRange(Enumerable.Range(0, 9)).ToBuilder();
            Assert.Equal(1, builder.RemoveAll(value => value == 8));
            var converted = builder.ConvertAll(value => value);
            Assert.Equal(1, builder.RemoveAll(_ => builder.Count == 8));
            Assert.Equal(Enumerable.Range(1, 7), builder);
            Assert.Equal(Enumerable.Range(0, 8), converted);
        }

        [Fact]
        public void TestBuilderRemoveAllAfterReplacingSharedRoot()
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            var builder = original.ToBuilder();
            Assert.Equal(1, builder.RemoveAll(value => value == 64));
            builder.RemoveRange(0, 56);
            Assert.Equal(8, builder.RemoveAll(_ => builder.Count == 8));
            Assert.Equal(Enumerable.Range(0, 65), original);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void TestWritableRemoveAllPublishesCollapsedRoot(bool fail)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            for (int i = 1; i <= 9; i++)
                builder.Add(i);

            ImmutableTreeList<int>? snapshot = null;
            if (fail)
                Assert.Throws<ApplicationException>(() => builder.RemoveAll(Match));
            else
                Assert.Equal(8, builder.RemoveAll(Match));

            Assert.Equal(new[] { 8, 9 }, snapshot);
            snapshot!.Validate(ValidationRules.None);
            Assert.Equal(fail ? new[] { 8, 9 } : new[] { 9 }, builder);
            builder.Validate(ValidationRules.None);

            bool Match(int value)
            {
                if (value == 8)
                {
                    snapshot = builder.ToImmutable();
                    if (fail)
                        throw new ApplicationException();
                }

                return value <= 8;
            }
        }

        [Fact]
        public void TestRemoveAllPreservesThrowingPredicateBehavior()
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            var builder = tree.ToBuilder();
            Assert.Same(tree, tree.RemoveAll(_ => false));
            Assert.Empty(tree.RemoveAll(_ => true));
            Assert.Throws<InvalidOperationException>(() => builder.RemoveAll(value => value == 17 ? throw new InvalidOperationException() : value < 10));
            Assert.Same(tree, builder.ToImmutable());

            var leaf = ImmutableTreeList.CreateRange(Enumerable.Range(0, 7)).ToBuilder();
            leaf[0] = -1;
            Assert.Throws<InvalidOperationException>(() => leaf.RemoveAll(value => value == 3 ? throw new InvalidOperationException() : value == 1));
            Assert.Equal(new[] { -1, 2, 3, 4, 5, 6 }, leaf);
        }
    }
}
