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
        [InlineData(false)]
        [InlineData(true)]
        public void TestBoundedLeafSearchOrder(bool builder)
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513));
            var writable = tree.ToBuilder();
            writable[0] = -1;
            var seen = new List<int>();
            var comparer = new SearchComparer(seen.Add);
            const int first = 61;
            const int last = 80;
            const int count = 20;
            int result = builder ? writable.IndexOf(67, first, count, comparer) : tree.IndexOf(67, first, count, comparer);
            Assert.Equal(67, result);
            Assert.Equal(Enumerable.Range(first, 7), seen);

            seen.Clear();
            result = builder ? writable.LastIndexOf(67, last, count, comparer) : tree.LastIndexOf(67, last, count, comparer);
            Assert.Equal(67, result);
            Assert.Equal(Enumerable.Range(67, 14).Reverse(), seen);

            seen.Clear();
            result = builder ? writable.FindIndex(first, count, Match) : tree.FindIndex(first, count, Match);
            Assert.Equal(67, result);
            Assert.Equal(Enumerable.Range(first, 7), seen);

            seen.Clear();
            result = builder ? writable.FindLastIndex(last, count, Match) : tree.FindLastIndex(last, count, Match);
            Assert.Equal(67, result);
            Assert.Equal(Enumerable.Range(67, 14).Reverse(), seen);

            seen.Clear();
            Assert.Equal(-1, tree.FindIndex(tree.Count, 0, Match));
            Assert.Equal(-1, tree.FindLastIndex(0, 0, Match));
            Assert.Equal(-1, builder ? writable.LastIndexOf(67, last, 0, comparer) : tree.LastIndexOf(67, last, 0, comparer));
            Assert.Empty(seen);

            bool Match(int value)
            {
                seen.Add(value);
                return value == 67;
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderSearchStopsAtRemovedChild(bool useComparer)
        {
            var builder = CreateWritableRange(0, 9);
            var seen = new List<int>();
            int result = SearchBuilder(builder, 0, builder.Count, -1, Visit, backward: false, useComparer);

            Assert.Equal(-1, result);
            Assert.Equal(Enumerable.Range(0, 8), seen);

            void Visit(int value)
            {
                seen.Add(value);
                if (value == 0)
                    builder.RemoveAt(8);
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void BuilderSearchReturnsUpdatedOffset(bool backward, bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            builder.RemoveAt(0);
            int result = SearchBuilder(builder, backward ? builder.Count - 1 : 0, builder.Count, 8, Visit, backward, useComparer);

            Assert.Equal(8, result);
            Assert.Equal(8, builder[result]);

            void Visit(int value)
            {
                if (value == 8)
                    builder.Insert(0, -1);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderForwardSearchHonorsRangeAfterInsertion(bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            builder.RemoveAt(0);
            var seen = new List<int>();
            int result = SearchBuilder(builder, 0, 8, 8, Visit, backward: false, useComparer);

            Assert.Equal(-1, result);
            Assert.Equal(Enumerable.Range(1, 7), seen);

            void Visit(int value)
            {
                seen.Add(value);
                if (value == 7)
                    builder.Insert(0, -1);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderForwardSearchIncludesChildMovedIntoRange(bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            int result = SearchBuilder(builder, 0, 8, 8, Visit, backward: false, useComparer);

            Assert.Equal(7, result);
            Assert.Equal(8, builder[result]);

            void Visit(int value)
            {
                if (value == 7)
                    builder.RemoveAt(0);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderReverseSearchHonorsShortenedChild(bool useComparer)
        {
            var builder = CreateWritableRange(1, 16);
            var seen = new List<int>();
            int result = SearchBuilder(builder, builder.Count - 1, builder.Count, 0, Visit, backward: true, useComparer);

            Assert.Equal(-1, result);
            Assert.Equal(Enumerable.Range(2, 15).Reverse(), seen);

            void Visit(int value)
            {
                seen.Add(value);
                if (value == 16)
                    builder.RemoveAt(0);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderReverseSearchResumesAtSurvivingChild(bool useComparer)
        {
            var builder = CreateWritableRange(0, 25);
            var seen = new List<int>();
            int result = SearchBuilder(builder, 24, 25, 8, Visit, backward: true, useComparer);

            Assert.Equal(8, result);
            Assert.Equal(new[] { 24, 8 }, seen);

            void Visit(int value)
            {
                seen.Add(value);
                if (value == 24)
                {
                    while (builder.Count > 9)
                        builder.RemoveAt(builder.Count - 1);
                }
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderSearchKeepsOriginalEndAfterAppend(bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            var seen = new List<int>();
            int result = SearchBuilder(builder, 0, builder.Count, 16, Visit, backward: false, useComparer);

            Assert.Equal(-1, result);
            Assert.Equal(Enumerable.Range(0, 16), seen);

            void Visit(int value)
            {
                seen.Add(value);
                if (value == 0)
                    builder.Add(16);
            }
        }

        [Fact]
        public void BuilderFindLastReturnsAcceptedValueAfterInsertion()
        {
            var builder = CreateWritableRange(0, 16);
            builder.RemoveAt(0);
            Assert.Equal(8, builder.FindLast(value =>
            {
                if (value != 8)
                    return false;

                builder.Insert(0, -1);
                return true;
            }));
        }

        [Fact]
        public void ImmutableFindReturnsFirstMatchOrDefaultInSingleLeaf()
        {
            var list = ImmutableTreeList.Create(3, 5, 7);
            Assert.Equal(5, list.Find(value => value > 3));
            Assert.Equal(0, list.Find(value => value > 7));
        }

        [Fact]
        public void ImmutableFindVisitsEditedLeavesInOrder()
        {
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(1, 513)).RemoveAt(0).Insert(9, -1);
            var seen = new List<int>();
            Assert.Equal(512, list.Find(value =>
            {
                seen.Add(value);
                return value == 512;
            }));
            Assert.Equal(list.Take(list.Count - 1), seen);
            Assert.Equal(0, ImmutableTreeList<int>.Empty.Find(value => throw new InvalidOperationException()));
        }

        private static int SearchBuilder(ImmutableTreeList<int>.Builder builder, int startIndex, int count, int target, Action<int> visit, bool backward, bool useComparer)
        {
            if (useComparer)
            {
                var comparer = new SearchComparer(visit);
                return backward ? builder.LastIndexOf(target, startIndex, count, comparer) : builder.IndexOf(target, startIndex, count, comparer);
            }

            return backward ? builder.FindLastIndex(startIndex, count, Match) : builder.FindIndex(startIndex, count, Match);

            bool Match(int value)
            {
                visit(value);
                return value == target;
            }
        }

        private static ImmutableTreeList<int>.Builder CreateWritableRange(int first, int count)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            foreach (int value in Enumerable.Range(first, count))
                builder.Add(value);

            return builder;
        }

        private sealed class SearchComparer : IEqualityComparer<int>
        {
            private readonly Action<int> _visit;

            internal SearchComparer(Action<int> visit)
            {
                _visit = visit;
            }

            public bool Equals(int x, int y)
            {
                _visit(y);
                return x == y;
            }

            public int GetHashCode(int value) => value;
        }
    }
}
