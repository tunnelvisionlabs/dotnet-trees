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
        [InlineData(0)]
        [InlineData(8)]
        [InlineData(9)]
        [InlineData(64)]
        [InlineData(65)]
        [InlineData(513)]
        public void TestCreatePackedFromArrayAndOnePassSequence(int count)
        {
            int[] input = Enumerable.Range(1, count).ToArray();
            var fromArray = ImmutableTreeList.Create<int>(input);
            var fromIterator = SingleUse(input).ToImmutableTreeList();
            var builder = ImmutableTreeList.CreateBuilder<int>();
            builder.AddRange(SingleUse(input));
            var fromBuilder = builder.ToImmutable();
            Assert.Same(fromArray, fromArray.ToImmutableTreeList());

            Array.Clear(input, 0, input.Length);
            foreach (var result in new[] { fromArray, fromIterator, fromBuilder })
            {
                result.Validate(ValidationRules.RequirePacked);
                Assert.Equal(Enumerable.Range(1, count), result);
                if (count == 0)
                    Assert.Same(ImmutableTreeList<int>.Empty, result);
            }
        }

        [Fact]
        public void TestCreateFromCovariantArrayCopiesReferences()
        {
            var array = Enumerable.Range(0, 17).Select(i => i.ToString()).ToArray();
            var result = ImmutableTreeList.CreateRange<object>(array);
            var expected = array.ToArray();
            array[0] = "changed";
            Assert.Equal(expected, result.Cast<string>());
        }

        private static IEnumerable<T> SingleUse<T>(IEnumerable<T> source)
        {
            bool used = false;
            return Enumerate();

            IEnumerable<T> Enumerate()
            {
                if (used)
                    throw new InvalidOperationException("The source was enumerated twice.");

                used = true;
                foreach (T value in source)
                    yield return value;
            }
        }
    }
}
