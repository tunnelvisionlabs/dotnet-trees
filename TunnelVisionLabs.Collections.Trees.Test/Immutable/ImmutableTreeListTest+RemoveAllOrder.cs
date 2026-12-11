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
        public void TestRemoveAllAfterGrowingTheRunBuffer(int matches)
        {
            int[] values = Enumerable.Range(0, 8_192).ToArray();
            var tree = ImmutableTreeList.CreateRange(values);
            int visited = 0;
            var result = tree.RemoveAll(value =>
            {
                Assert.Equal(values[visited++], value);
                return (value & 1) == 0 && value / 2 < matches;
            });

            Assert.Equal(values.Length, visited);
            Assert.Equal(values.Where(i => (i & 1) != 0 || i / 2 >= matches), result);
            result.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(3, false)]
        [InlineData(3, true)]
        [InlineData(64, false)]
        [InlineData(64, true)]
        public void TestWritableRemoveAllFollowsPredicateEdits(int count, bool grow)
        {
            var values = Enumerable.Range(1, count);
            var builder = ImmutableTreeList.CreateRange(values).ToBuilder();
            builder[0] = 1;
            var seen = new List<int>();
            builder.RemoveAll(value =>
            {
                seen.Add(value);
                if (value == 1)
                {
                    if (grow)
                        builder.Add(count + 1);
                    else
                        builder.RemoveAt(count - 1);
                }

                return value == count + 1;
            });

            Assert.Equal(Enumerable.Range(1, grow ? count + 1 : count - 1), seen);
            Assert.Equal(values.Take(grow ? count : count - 1), builder);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestWritableRemoveAllResumesOnTheReplacementRoot()
        {
            var builder = ImmutableTreeList.CreateRange(Enumerable.Range(1, 65)).ToBuilder();
            builder[0] = -1;
            var seen = new List<int>();
            builder.RemoveAll(value =>
            {
                seen.Add(value);
                if (value == -1)
                {
                    builder.Clear();
                    builder.Add(100);
                    builder.Add(101);
                }

                return value == 101;
            });

            Assert.Equal(new[] { -1, 101 }, seen);
            Assert.Equal(new[] { 100 }, builder);
            builder.Validate(ValidationRules.None);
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
