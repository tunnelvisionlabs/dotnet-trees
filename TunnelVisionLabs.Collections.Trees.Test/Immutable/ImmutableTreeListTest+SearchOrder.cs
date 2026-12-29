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
        public void BuilderSearchRejectsRemovalOfNextChild(bool useComparer)
        {
            var builder = CreateWritableRange(0, 9);
            var seen = new List<int>();
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, 0, builder.Count, -1, Visit, backward: false, useComparer));
            Assert.Equal(new[] { 0 }, seen);
            Assert.Equal(Enumerable.Range(0, 8), builder);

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
        public void BuilderSearchRejectsInsertionOnMatch(bool backward, bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            builder.RemoveAt(0);
            int start = backward ? builder.Count - 1 : 0;
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, start, builder.Count, 8, Visit, backward, useComparer));
            Assert.Equal(-1, builder[0]);
            Assert.Equal(8, builder[8]);
            builder.Validate(ValidationRules.None);

            void Visit(int value)
            {
                if (value == 8)
                    builder.Insert(0, -1);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderForwardSearchRejectsInsertionBeforeCrossingLeafBoundary(bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            builder.RemoveAt(0);
            var seen = new List<int>();
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, 0, 8, 8, Visit, backward: false, useComparer));
            Assert.Equal(-1, builder[0]);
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
        public void BuilderForwardSearchRejectsRemovalOnLastComparison(bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, 0, 8, 8, Visit, backward: false, useComparer));
            Assert.Equal(Enumerable.Range(1, 15), builder);

            void Visit(int value)
            {
                if (value == 7)
                    builder.RemoveAt(0);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderReverseSearchRejectsRemovalFromEarlierChild(bool useComparer)
        {
            var builder = CreateWritableRange(1, 16);
            var seen = new List<int>();
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, builder.Count - 1, builder.Count, 0, Visit, backward: true, useComparer));
            Assert.Equal(new[] { 16 }, seen);
            Assert.Equal(Enumerable.Range(2, 15), builder);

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
        public void BuilderReverseSearchRejectsRemovalOfCurrentChild(bool useComparer)
        {
            var builder = CreateWritableRange(0, 25);
            var seen = new List<int>();
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, 24, 25, 8, Visit, backward: true, useComparer));
            Assert.Equal(new[] { 24 }, seen);
            Assert.Equal(Enumerable.Range(0, 9), builder);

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
        public void BuilderSearchRejectsAppend(bool useComparer)
        {
            var builder = CreateWritableRange(0, 16);
            var seen = new List<int>();
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, 0, builder.Count, 16, Visit, backward: false, useComparer));
            Assert.Equal(new[] { 0 }, seen);
            Assert.Equal(Enumerable.Range(0, 17), builder);

            void Visit(int value)
            {
                seen.Add(value);
                if (value == 0)
                    builder.Add(16);
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderFindRejectsEditOnMatch(bool backward)
        {
            var builder = CreateWritableRange(0, 16);
            if (backward)
                Assert.Throws<InvalidOperationException>(() => builder.FindLast(Match));
            else
                Assert.Throws<InvalidOperationException>(() => builder.Find(Match));

            Assert.Empty(builder);

            bool Match(int value)
            {
                if (value != 8)
                    return false;

                builder.Clear();
                return true;
            }
        }

        [Fact]
        public void BuilderFindIndexStopsBeforeReadingARemovedElement()
        {
            var builder = CreateWritableRange(1, 2);
            var seen = new List<int>();
            Assert.Throws<InvalidOperationException>(() => builder.FindIndex(value =>
            {
                seen.Add(value);
                if (value == 1)
                    builder.RemoveAt(1);

                return value == 0;
            }));

            Assert.Equal(new[] { 1 }, seen);
            Assert.Equal(new[] { 1 }, builder);
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void BuilderSearchRejectsReplacementOnLastComparison(bool backward, bool useComparer)
        {
            // A replacement can leave both the root and the count unchanged.
            var builder = CreateWritableRange(0, 3);
            int start = backward ? 2 : 0;
            int last = backward ? 0 : 2;
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, start, 3, -1, Visit, backward, useComparer));
            Assert.Equal(-1, builder[last]);

            void Visit(int value)
            {
                if (value == last)
                    builder[last] = -1;
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void BuilderSearchChecksFrozenSubtreesAndPreservesSnapshot(bool backward, bool useComparer)
        {
            var snapshot = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513));
            var builder = snapshot.ToBuilder();
            var seen = new List<int>();
            int start = backward ? 80 : 61;
            Assert.Throws<InvalidOperationException>(() => SearchBuilder(builder, start, 20, 67, Visit, backward, useComparer));
            Assert.Equal(backward ? Enumerable.Range(67, 14).Reverse() : Enumerable.Range(61, 7), seen);
            Assert.Equal(-1, builder[67]);
            Assert.Equal(67, snapshot[67]);
            builder.Validate(ValidationRules.None);

            void Visit(int value)
            {
                seen.Add(value);
                if (value == 67)
                    builder[67] = -1;
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderSearchAllowsSnapshotsAndNestedReads(bool useComparer)
        {
            var builder = CreateWritableRange(0, 17);
            ImmutableTreeList<int>? snapshot = null;
            Assert.Equal(16, SearchBuilder(builder, 0, builder.Count, 16, Visit, backward: false, useComparer));
            builder[0] = -1;
            Assert.Equal(0, snapshot![0]);

            void Visit(int value)
            {
                if (value == 7)
                {
                    snapshot = builder.ToImmutable();
                    Assert.Equal(16, builder.LastIndexOf(16));
                }
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void BuilderSearchPreservesCallbackExceptionAfterEdit(bool useComparer)
        {
            var builder = CreateWritableRange(0, 9);
            var failure = new NotSupportedException();
            var actual = Assert.Throws<NotSupportedException>(() => SearchBuilder(builder, 0, 9, 0, Visit, backward: false, useComparer));
            Assert.Same(failure, actual);
            Assert.Empty(builder);

            void Visit(int value)
            {
                builder.Clear();
                throw failure;
            }
        }

        [Theory]
        [InlineData(1)]
        [InlineData(8)]
        [InlineData(65)]
        public void BuilderSearchRejectsMutationFromDefaultEquality(int count)
        {
            var builder = ImmutableTreeList.CreateBuilder<SearchItem>();
            var item = new SearchItem(builder.Clear);
            var other = new SearchItem(() => throw new InvalidOperationException("Unexpected operand order."));
            Check(() => builder.IndexOf(item));
            Check(() => builder.LastIndexOf(item));
            Check(() => builder.Contains(item));
            Check(() => builder.Remove(item));
            Check(() => builder.RemoveRange(new[] { item }));
            Check(() => builder.Replace(item, other));

            void Check(Action search)
            {
                for (int i = 0; i < count; i++)
                    builder.Add(other);

                Assert.Throws<InvalidOperationException>(search);
                Assert.Empty(builder);
            }
        }

        [Fact]
        public void BuilderPredicateQueriesRejectChangesEvenWhenTheyCanReturnImmediately()
        {
            var builder = CreateWritableRange(0, 1);
            Assert.Throws<InvalidOperationException>(() => builder.Exists(Match));
            Assert.Equal(1, builder[0]);
            Assert.Throws<InvalidOperationException>(() => builder.TrueForAll(value => !Match(value)));
            Assert.Equal(2, builder[0]);
            Assert.Throws<InvalidOperationException>(() => builder.FindAll(Match));
            Assert.Equal(3, builder[0]);

            bool Match(int value)
            {
                builder[0] = value + 1;
                return true;
            }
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

        private sealed class SearchItem : IEquatable<SearchItem>
        {
            private readonly Action _onEquals;

            internal SearchItem(Action onEquals) => _onEquals = onEquals;

            public bool Equals(SearchItem? other)
            {
                _onEquals();
                return true;
            }

            public override bool Equals(object? obj) => obj is SearchItem other && Equals(other);

            public override int GetHashCode() => 0;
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
