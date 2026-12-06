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
            var comparer = new SearchComparer(seen);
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
            Assert.Empty(seen);

            bool Match(int value)
            {
                seen.Add(value);
                return value == 67;
            }
        }

        private sealed class SearchComparer : IEqualityComparer<int>
        {
            private readonly List<int> _seen;

            internal SearchComparer(List<int> seen)
            {
                _seen = seen;
            }

            public bool Equals(int x, int y)
            {
                _seen.Add(y);
                return x == y;
            }

            public int GetHashCode(int value) => value;
        }
    }
}
