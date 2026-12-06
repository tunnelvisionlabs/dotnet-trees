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
