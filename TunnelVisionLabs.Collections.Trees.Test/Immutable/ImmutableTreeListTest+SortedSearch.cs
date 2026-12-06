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

        [Fact]
        public void TestSortedSearchKeepsComparerFailure()
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513));
            var error = new ArgumentException("Comparison failed.");
            var comparer = Comparer<int>.Create((x, y) => throw error);
            var result = Assert.Throws<InvalidOperationException>(() => tree.BinarySearch(7, 500, 14, comparer));
            Assert.Same(error, result.InnerException);
        }
    }
}
