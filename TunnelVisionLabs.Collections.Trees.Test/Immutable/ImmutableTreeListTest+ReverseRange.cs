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
        [InlineData(0, 0)]
        [InlineData(3, 1)]
        [InlineData(7, 3)]
        [InlineData(7, 16)]
        [InlineData(0, 1_025)]
        [InlineData(37, 984)]
        public void TestReverseKeepsElementsOutsideTheRange(int index, int count)
        {
            int[] original = Enumerable.Range(0, 1_025).ToArray();
            var list = ImmutableTreeList.CreateRange(original);
            var expected = (int[])original.Clone();
            Array.Reverse(expected, index, count);
            var result = list.Reverse(index, count);
            result.Validate(ValidationRules.RequirePacked);
            Assert.Equal(expected, result);
            Assert.Equal(original, list);

            var builder = list.ToBuilder();
            builder[0] = -1;
            original[0] = -1;
            Array.Reverse(original, index, count);
            builder.Reverse(index, count);
            Assert.Equal(original, builder);
            builder.Validate(ValidationRules.RequirePacked);
            Assert.Equal(Enumerable.Range(0, 1_025), list);
        }

        [Fact]
        public void TestReversingBlocksKeepsBuilderEnumeratorContract()
        {
            var builder = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513)).ToBuilder();
            var snapshot = builder.ToImmutable();
            CollectionAssert.EnumeratorNotInvalidated(builder, () => builder.Reverse(511, 0));
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.Reverse(511, 1));
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.Reverse());
            Assert.Equal(Enumerable.Range(0, 513), snapshot);
        }
    }
}
