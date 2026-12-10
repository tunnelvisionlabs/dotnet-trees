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
        [InlineData(18, 9)]
        [InlineData(19, ~10)]
        public void TestSortedSearchMovesWithComparedLeaf(int item, int expected)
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

            Assert.Equal(expected, builder.BinarySearch(item, comparer));
            Assert.Equal(16, builder.Count);
            Assert.Equal(-2, builder[0]);
            Assert.Equal(0, snapshot[0]);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(true, 0, 1)]
        [InlineData(true, 1, ~2)]
        [InlineData(false, 0, ~1)]
        [InlineData(false, 1, ~1)]
        public void TestSortedSearchUsesRequestedBoundsAfterGrowth(bool wholeList, int item, int expected)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            builder.Add(0);
            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (builder.Count == 1)
                    builder.Insert(0, -1);

                return x.CompareTo(y);
            });

            int result = wholeList ? builder.BinarySearch(item, comparer) : builder.BinarySearch(0, 1, item, comparer);
            Assert.Equal(expected, result);
            Assert.Equal(new[] { -1, 0 }, builder);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestSortedSearchDiscardsMatchAfterReplacement(bool freeze)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            builder.Add(0);
            builder.Add(1);
            if (freeze)
                builder.ToImmutable();

            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (x == y)
                {
                    builder.Clear();
                    builder.Add(2);
                }

                return x.CompareTo(y);
            });

            Assert.Equal(~0, builder.BinarySearch(0, 2, 1, comparer));
            Assert.Equal(new[] { 2 }, builder);
        }

        [Fact]
        public void TestSortedSearchBoundaryRemovesChild()
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            for (int i = 0; i <= 8; i++)
                builder.Add(i);

            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (x == 8)
                    builder.RemoveAt(8);

                return x.CompareTo(y);
            });

            Assert.Equal(~8, builder.BinarySearch(9, comparer));
            Assert.Equal(Enumerable.Range(0, 8), builder);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(16)]
        [InlineData(64)]
        public void TestSortedSearchRelocatesMatchAfterRootReplacement(int insertedCount)
        {
            var snapshot = ImmutableTreeList.CreateRange(Enumerable.Range(0, 64));
            var builder = snapshot.ToBuilder();
            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (x == y)
                    builder.InsertRange(0, Enumerable.Range(-insertedCount, insertedCount));

                return x.CompareTo(y);
            });

            int expected = 24 + insertedCount;
            Assert.Equal(expected, builder.BinarySearch(24, comparer));
            Assert.Equal(64 + insertedCount, builder.Count);
            Assert.Equal(24, builder[expected]);
            Assert.Equal(24, snapshot[24]);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestSortedSearchBoundarySplitsChild()
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            for (int i = 0; i < 16; i++)
                builder.Add(i);

            var comparer = Comparer<int>.Create((x, y) =>
            {
                if (builder.Count == 16)
                    builder.Insert(0, -1);

                return x.CompareTo(y);
            });

            Assert.Equal(8, builder.BinarySearch(7, 3, 7, comparer));
            Assert.Equal(7, builder[8]);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestSortedSearchClearsWritableLeaf()
        {
            var builder = ImmutableTreeList.CreateBuilder<string>();
            builder.Add("a");
            builder.Add("b");
            builder.Add("c");
            var comparer = Comparer<string>.Create((x, y) =>
            {
                Assert.Equal(3, builder.Count);
                builder.Clear();
                return StringComparer.Ordinal.Compare(x, y);
            });

            Assert.Equal(~0, builder.BinarySearch(1, 2, "z", comparer));
            Assert.Empty(builder);
        }

        [Fact]
        public void TestSortedSearchStopsWhenComparerInvalidatesBothAttempts()
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            for (int i = 0; i < 16; i++)
                builder.Add(i);

            int comparisons = 0;
            var comparer = Comparer<int>.Create((x, y) =>
            {
                comparisons++;
                builder.RemoveAt(builder.Count - 1);
                return x.CompareTo(y);
            });

            Assert.Throws<InvalidOperationException>(() => builder.BinarySearch(16, comparer));
            Assert.Equal(2, comparisons);
            Assert.Equal(Enumerable.Range(0, 14), builder);
            builder.Validate(ValidationRules.None);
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
    }
}
