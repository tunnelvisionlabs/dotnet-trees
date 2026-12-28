// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestSortedSearchAcrossBoundedChildren(bool descending)
        {
            var comparer = descending ? Comparer<int>.Create((x, y) => y.CompareTo(x)) : Comparer<int>.Default;
            int[] source = Enumerable.Range(0, 513).Select(i => 2 * (i / 3)).ToArray();
            if (descending)
                Array.Reverse(source);

            var tree = ImmutableTreeList.CreateRange(source);
            var builder = tree.ToBuilder();
            builder.Insert(64, source[64]);
            builder.RemoveAt(65);
            var reference = ImmutableList.CreateRange(source);
            foreach (int start in new[] { 0, 7, 63, 64, 65, 512, 513 })
            {
                foreach (int count in new[] { 0, Math.Min(11, source.Length - start), source.Length - start })
                {
                    foreach (int target in new[] { -1, 0, 41, 42, 43, 126, 340, 341 })
                    {
                        int expected = reference.BinarySearch(start, count, target, comparer);
                        Verify(tree.BinarySearch(start, count, target, comparer));
                        Verify(builder.BinarySearch(start, count, target, comparer));

                        void Verify(int result)
                        {
                            if (expected < 0)
                            {
                                Assert.Equal(expected, result);
                            }
                            else
                            {
                                Assert.InRange(result, start, start + count - 1);
                                Assert.Equal(target, source[result]);
                            }
                        }
                    }
                }
            }
        }

        [Theory]
        [InlineData(18)]
        [InlineData(19)]
        public void TestSortedSearchRejectsInsertionWhileSearchingFrozenLeaf(int item)
        {
            var snapshot = ImmutableTreeList.CreateRange(Enumerable.Range(0, 16).Select(i => 2 * i));
            var builder = snapshot.ToBuilder();
            builder.RemoveAt(0);
            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (x == 18)
                    builder.Insert(0, -2);

                return x.CompareTo(y);
            });

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(item, comparer));
            Assert.Equal(16, builder.Count);
            Assert.Equal(-2, builder[0]);
            Assert.Equal(0, snapshot[0]);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(true, 0)]
        [InlineData(true, 1)]
        [InlineData(false, 0)]
        [InlineData(false, 1)]
        public void TestSortedSearchRejectsInsertionOnOnlyComparison(bool wholeList, int item)
        {
            var builder = CreateWritableRange(0, 1);
            var comparer = Comparer<int>.Create((x, y) =>
            {
                builder.Insert(0, -1);
                return x.CompareTo(y);
            });

            Assert.Throws<InvalidOperationException>(() => wholeList
                ? builder.BinarySearch(item, comparer)
                : builder.BinarySearch(0, 1, item, comparer));
            Assert.Equal(new[] { -1, 0 }, builder);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestSortedSearchRejectsReplacementOnMatch(bool freeze)
        {
            var builder = CreateWritableRange(0, 2);
            if (freeze)
                builder.ToImmutable();

            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (x == y)
                    builder[1] = 2;

                return x.CompareTo(y);
            });

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(0, 2, 1, comparer));
            Assert.Equal(new[] { 0, 2 }, builder);
        }

        [Theory]
        [InlineData(false, 8)]
        [InlineData(false, 9)]
        [InlineData(true, 8)]
        [InlineData(true, 9)]
        public void TestSortedSearchRejectsChildRemovalAtBoundary(bool freeze, int item)
        {
            var builder = CreateWritableRange(0, 9);
            if (freeze)
                builder.ToImmutable();

            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (x == 8)
                    builder.RemoveAt(8);

                return x.CompareTo(y);
            });

            var error = Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(item, comparer));
            Assert.Null(error.InnerException);
            Assert.Equal(Enumerable.Range(0, 8), builder);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(16)]
        [InlineData(64)]
        public void TestSortedSearchRejectsRootReplacementOnMatch(int insertedCount)
        {
            var snapshot = ImmutableTreeList.CreateRange(Enumerable.Range(0, 64));
            var builder = snapshot.ToBuilder();
            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (x == y)
                    builder.InsertRange(0, Enumerable.Range(-insertedCount, insertedCount));

                return x.CompareTo(y);
            });

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(24, comparer));
            Assert.Equal(64 + insertedCount, builder.Count);
            Assert.Equal(24, builder[24 + insertedCount]);
            Assert.Equal(24, snapshot[24]);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestSortedSearchRejectsChildSplitAtBoundary()
        {
            var builder = CreateWritableRange(0, 16);
            var comparer = Comparer<int>.Create((x, y) =>
            {
                builder.Insert(0, -1);
                return x.CompareTo(y);
            });

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(7, 3, 7, comparer));
            Assert.Equal(17, builder.Count);
            Assert.Equal(7, builder[8]);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestSortedSearchStopsWhenComparisonClearsLeaf(bool freeze)
        {
            var builder = ImmutableTreeList.CreateBuilder<string>();
            builder.Add("a");
            builder.Add("b");
            builder.Add("c");
            if (freeze)
                builder.ToImmutable();

            int comparisons = 0;
            var comparer = Comparer<string>.Create((x, y) =>
            {
                comparisons++;
                builder.Clear();
                return StringComparer.Ordinal.Compare(x, y);
            });

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(1, 2, "z", comparer));
            Assert.Equal(1, comparisons);
            Assert.Empty(builder);
        }

        [Theory]
        [InlineData(16, false)]
        [InlineData(16, true)]
        [InlineData(64, false)]
        [InlineData(64, true)]
        public void TestSortedSearchStopsWhenComparisonClearsTree(int count, bool freeze)
        {
            var builder = CreateWritableRange(0, count);
            if (freeze)
                builder.ToImmutable();

            int comparisons = 0;
            var comparer = Comparer<int>.Create((x, y) =>
            {
                comparisons++;
                builder.Clear();
                return x.CompareTo(y);
            });

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(7, comparer));
            Assert.Equal(1, comparisons);
            Assert.Empty(builder);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(16)]
        public void TestSortedSearchRejectsMutationFromDefaultComparer(int count)
        {
            var builder = ImmutableTreeList.CreateBuilder<ComparableSearchItem>();
            var item = new ComparableSearchItem(builder.Clear);
            for (int i = 0; i < count; i++)
                builder.Add(item);

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(item));
            Assert.Empty(builder);
        }

        [Fact]
        public void TestSortedSearchAllowsSnapshotsAndNestedReads()
        {
            var builder = CreateWritableRange(0, 16);
            ImmutableTreeList<int>? snapshot = null;
            var comparer = Comparer<int>.Create((x, y) =>
            {
                snapshot = builder.ToImmutable();
                Assert.Equal(0, builder.BinarySearch(0));
                return x.CompareTo(y);
            });

            Assert.Equal(7, builder.BinarySearch(7, comparer));
            builder[0] = -1;
            Assert.Equal(0, snapshot![0]);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(16)]
        public void TestSortedSearchPreservesComparerFailureAfterEdit(int count)
        {
            var builder = CreateWritableRange(0, count);
            var error = new ArgumentException("Comparison failed.");
            var comparer = Comparer<int>.Create((x, y) =>
            {
                builder.Clear();
                throw error;
            });

            if (count == 1)
                Assert.Same(error, Assert.Throws<ArgumentException>(() => builder.BinarySearch(0, comparer)));
            else
                Assert.Same(error, Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(0, comparer)).InnerException);

            Assert.Empty(builder);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestSortedSearchKeepsComparerFailure(bool useBuilder)
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 16));
            var builder = tree.ToBuilder();
            builder[1] = 1;
            var error = new ArgumentException("Comparison failed.");
            var comparer = Comparer<int>.Create((x, y) => throw error);
            int Search(int start, int count) => useBuilder
                ? builder.BinarySearch(start, count, 1, comparer)
                : tree.BinarySearch(start, count, 1, comparer);

            Assert.Same(error, Assert.Throws<InvalidOperationException>(() => Search(0, 16)).InnerException);
            Assert.Same(error, Assert.Throws<ArgumentException>(() => Search(1, 1)));
        }

        private sealed class ComparableSearchItem : IComparable<ComparableSearchItem>
        {
            private readonly Action _onCompare;

            internal ComparableSearchItem(Action onCompare) => _onCompare = onCompare;

            public int CompareTo(ComparableSearchItem? other)
            {
                _onCompare();
                return 0;
            }
        }
    }
}
