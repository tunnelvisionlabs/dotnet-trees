// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Linq;
#if NET8_0_OR_GREATER
    using System.Runtime.CompilerServices;
#endif
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(0)]
        [InlineData(7)]
        [InlineData(8)]
        [InlineData(63)]
        [InlineData(64)]
        public void TestItemRefReturnsSharedElementAcrossLeafBoundaries(int index)
        {
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(1, 65));
            var builder = list.ToBuilder();
            ref readonly int original = ref list.ItemRef(index);
            ref readonly int current = ref builder.ItemRef(index);
            Assert.Equal(index + 1, original);
            Assert.Equal(list[index], original);
            Assert.Equal(builder[index], current);
#if NET8_0_OR_GREATER
            // The unedited builder shares the snapshot's leaf, so both references must point to the same slot.
            Assert.True(Unsafe.AreSame(in original, in current));
#endif
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(9, -1)]
        [InlineData(9, 9)]
        public void TestItemRefRejectsInvalidIndex(int count, int index)
        {
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(0, count));
            var builder = list.ToBuilder();
            Assert.Throws<ArgumentOutOfRangeException>("index", () => list.ItemRef(index));
            Assert.Throws<ArgumentOutOfRangeException>("index", () => builder.ItemRef(index));
        }

        [Fact]
        public void TestItemRefPreservesSnapshotAndTracksBuilderEdits()
        {
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(0, 17));
            ref readonly int original = ref list.ItemRef(8);
            var edited = list.SetItem(8, -1);
            Assert.Equal(-1, edited.ItemRef(8));
            Assert.Equal(8, original);

            var builder = list.ToBuilder();
            Assert.Equal(8, builder.ItemRef(8));
            builder[8] = -2;
            Assert.Equal(-2, builder.ItemRef(8));
            var snapshot = builder.ToImmutable();
            ref readonly int published = ref snapshot.ItemRef(8);
            Assert.Equal(-2, builder.ItemRef(8));

            builder.RemoveAt(0);
            Assert.Equal(9, builder.ItemRef(8));
            Assert.Equal(-2, published);
            Assert.Equal(8, original);
        }
    }
}
