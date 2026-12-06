// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections;
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(7, 4)]
        [InlineData(64, 8)]
        [InlineData(69, 429)]
        [InlineData(513, 0)]
        public void TestCopyRangeLeavesOtherSlotsUntouched(int index, int count)
        {
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(1, 513));
            var builder = list.ToBuilder();
            int[] expected = new[] { -1 }.Concat(list.Skip(index).Take(count)).Concat(new[] { -2 }).ToArray();
            var array = new int[count + 2];
            array[0] = -1;
            array[count + 1] = -2;
            list.CopyTo(index, array, 1, count);
            Assert.Equal(expected, array);
            Array.Clear(array, 1, count);
            builder.CopyTo(index, array, 1, count);
            Assert.Equal(expected, array);
        }

        [Fact]
        public void TestCopyToCovariantArrayPreservesPartialCopy()
        {
            var list = ImmutableTreeList.CreateRange<object>(Enumerable.Repeat<object>("ok", 9).Concat(new object[] { 42, "never" }));
            var builder = list.ToBuilder();
            var expected = Enumerable.Repeat("untouched", 14).ToArray();
            for (int i = 2; i < 11; i++)
                expected[i] = "ok";

            var array = Enumerable.Repeat("untouched", 14).ToArray();
            Assert.Throws<ArrayTypeMismatchException>(() => list.CopyTo(array, 2));
            Assert.Equal(expected, array);
            array = Enumerable.Repeat("untouched", 14).ToArray();
            Assert.Throws<ArrayTypeMismatchException>(() => builder.CopyTo(array, 2));
            Assert.Equal(expected, array);

            Exception? failure = Record.Exception(() => ((Array)expected).SetValue(42, 11));
            Assert.NotNull(failure);
            foreach (ICollection collection in new ICollection[] { list, builder })
            {
                array = Enumerable.Repeat("untouched", 14).ToArray();
                Assert.IsType(failure!.GetType(), Record.Exception(() => collection.CopyTo(array, 2)));
                Assert.Equal(expected, array);
            }
        }
    }
}
