// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Linq;
    using System.Runtime.CompilerServices;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(0, 0)]
        [InlineData(513, 0)]
        [InlineData(0, 513)]
        [InlineData(0, 512)]
        [InlineData(1, 512)]
        [InlineData(63, 2)]
        [InlineData(64, 64)]
        [InlineData(65, 73)]
        [InlineData(7, 497)]
        [InlineData(501, 12)]
        public void TestSliceAndRemoveAcrossSubtrees(int index, int count)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513));
            var expected = Enumerable.Range(0, original.Count).ToArray();
            var slice = original.GetRange(index, count);
            var remainder = original.RemoveRange(index, count);
            slice.Validate(ValidationRules.None);
            remainder.Validate(ValidationRules.None);
            Assert.Equal(expected.Skip(index).Take(count), slice);
            Assert.Equal(expected.Take(index).Concat(expected.Skip(index + count)), remainder);

            var builder = original.ToBuilder();
            builder[0] = -1;
            var snapshot = builder.GetRange(index, count);
            expected[0] = -1;
            builder[0] = -2;
            snapshot.Validate(ValidationRules.None);
            Assert.Equal(expected.Skip(index).Take(count), snapshot);
            Assert.Equal(Enumerable.Range(0, 513), original);
        }

        [Theory]
        [InlineData(0, 509)]
        [InlineData(7, 1018)]
        [InlineData(63, 962)]
        [InlineData(511, 514)]
        [InlineData(511, 10)]
        [InlineData(509, 65)]
        public void TestSliceWithShortBoundaryPages(int index, int count)
        {
            var expected = Enumerable.Range(0, 1025).ToList();
            var packed = ImmutableTreeList.CreateRange(expected);
            CheckSlice(packed);

            // Change the child boundaries to exercise the same cuts in an irregular tree.
            var edited = packed.Insert(257, -1).RemoveAt(642);
            expected.Insert(257, -1);
            expected.RemoveAt(642);
            CheckSlice(edited);

            void CheckSlice(ImmutableTreeList<int> source)
            {
                var slice = source.GetRange(index, count);
                slice.Validate(ValidationRules.None);
                Assert.Equal(expected.GetRange(index, count), slice);
                Assert.Equal(expected[index], slice[0]);
                Assert.Equal(expected[index + count - 1], slice[count - 1]);
            }
        }

        [Fact]
        public void TestSmallSliceDoesNotRetainDiscardedSubtrees()
        {
            (ImmutableTreeList<object> slice, WeakReference discarded) = TakeSmallSlice();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            Assert.False(discarded.IsAlive);
            Assert.Equal(5, slice.Count);
            GC.KeepAlive(slice);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static (ImmutableTreeList<object> slice, WeakReference discarded) TakeSmallSlice()
        {
            object[] values = Enumerable.Range(0, 513).Select(_ => new object()).ToArray();
            var discarded = new WeakReference(values[0]);
            var source = ImmutableTreeList.CreateRange(values);
            return (source.GetRange(63, 5), discarded);
        }
    }
}
