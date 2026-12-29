// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(64)]
        [InlineData(513)]
        public void TestTrimExcessReusesPackedSnapshot(int count)
        {
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(0, count));
            list.Validate(ValidationRules.RequirePacked);
            Assert.Same(list, list.TrimExcess());
        }

        [Theory]
        [InlineData(72, 0)]
        [InlineData(128, 64)]
        [InlineData(1024, 0)]
        public void TestTrimExcessConsolidatesFragmentedLeavesAndPreservesSnapshots(int count, int start)
        {
            // Remove one item per affected leaf. Starting at 64 leaves the first subtree full,
            // so the last subtree must be replaced even though its element count stays the same.
            var expected = Enumerable.Range(0, count).ToList();
            var source = ImmutableTreeList.CreateRange(expected);
            for (int index = count - 2; index >= start; index -= 8)
            {
                source = source.RemoveAt(index);
                expected.RemoveAt(index);
            }

            source.Validate(ValidationRules.None);
            var sibling = source.SetItem(0, -1);
            int originalLeaves = CountLeaves(source);
            var trimmed = source.TrimExcess();
            trimmed.Validate(ValidationRules.RequirePacked);
            Assert.Equal(expected.Count, trimmed.Count);
            Assert.Equal(expected, trimmed);
            Assert.True(CountLeaves(trimmed) < originalLeaves);
            Assert.Same(trimmed, trimmed.TrimExcess());

            var edited = trimmed.ToBuilder();
            edited[7] = -2;
            edited.Insert(8, -3);
            edited.Validate(ValidationRules.None);
            Assert.Equal(-2, edited[7]);
            Assert.Equal(-3, edited[8]);
            Assert.Equal(expected[8], edited[9]);
            Assert.Equal(expected, trimmed);
            Assert.Equal(expected, source);
            Assert.Equal(originalLeaves, CountLeaves(source));
            Assert.Equal(new[] { -1 }.Concat(expected.Skip(1)), sibling);

            static int CountLeaves(ImmutableTreeList<int> list)
                => Enumerable.Range(0, list.Count).Select(index => GetLeaf(list, index)).Distinct().Count();
        }
    }
}
