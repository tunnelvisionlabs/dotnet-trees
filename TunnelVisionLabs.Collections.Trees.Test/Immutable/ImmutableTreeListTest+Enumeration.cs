// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(0, 513)]
        [InlineData(61, 77)]
        [InlineData(64, 4)]
        public void TestCopiedEnumeratorKeepsIndependentLeafPosition(int start, int count)
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513));
            var enumerator = new ImmutableTreeList<int>.Enumerator(tree, new TreeSpan(start, count), builder: null);
            Assert.True(enumerator.MoveNext());
            var copy = enumerator;
            for (int index = start + 1; index < start + count; index++)
            {
                Assert.True(enumerator.MoveNext());
                Assert.Equal(index, enumerator.Current);
            }

            Assert.False(enumerator.MoveNext());
            Assert.False(enumerator.MoveNext());
            Assert.Equal(start + count - 1, enumerator.Current);
            Assert.True(copy.MoveNext());
            Assert.Equal(start + 1, copy.Current);

            enumerator.Reset();
            Assert.True(enumerator.MoveNext());
            Assert.Equal(start, enumerator.Current);
        }

        [Fact]
        public void TestBuilderInvalidatesEnumeratorAtCachedLeafBoundary()
        {
            var builder = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513)).ToBuilder();
            var enumerator = builder.GetEnumerator();
            for (int i = 0; i < 8; i++)
            {
                Assert.True(enumerator.MoveNext());
                Assert.Equal(i, enumerator.Current);
            }

            builder[16] = -1;
            Assert.Throws<InvalidOperationException>(() => enumerator.MoveNext());
            Assert.Throws<InvalidOperationException>(() => enumerator.Reset());
        }
    }
}
