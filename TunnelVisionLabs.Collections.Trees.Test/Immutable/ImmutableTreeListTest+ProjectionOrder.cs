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
        [Fact]
        public void TestFilterAndConversionVisitInExistingOrder()
        {
            int[] values = Enumerable.Range(0, 65).ToArray();
            var tree = ImmutableTreeList.CreateRange(values);
            var builder = tree.ToBuilder();
            builder[0] = -1;
            var seen = new List<int>();

            var filtered = tree.FindAll(KeepEven);
            Assert.Equal(values, seen);
            Assert.Equal(values.Where(value => value % 2 == 0), filtered);
            filtered.Validate(ValidationRules.RequirePacked);

            seen.Clear();
            var projected = builder.ConvertAll(Convert);
            values[0] = -1;
            Assert.Equal(Enumerable.Reverse(values), seen);
            Assert.Equal(values.Select(value => value + 100L), projected);

            seen.Clear();
            filtered = builder.FindAll(KeepEven);
            Assert.Equal(values, seen);
            builder[2] = -2;
            Assert.Equal(values.Where(value => value % 2 == 0), filtered);
            Assert.Equal(values.Select(value => value + 100L), projected);

            bool KeepEven(int value)
            {
                seen.Add(value);
                return value % 2 == 0;
            }

            long Convert(int value)
            {
                seen.Add(value);
                return value + 100L;
            }
        }

        [Fact]
        public void TestFilterPreservesPredicateFailureAndBuilderVersionCheck()
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            var builder = tree.ToBuilder();
            var expected = new ArgumentException("Filter failed.");
            Assert.Same(expected, Record.Exception(() => builder.FindAll(_ => throw expected)));
            Assert.Same(tree, builder.ToImmutable());
            Assert.Throws<InvalidOperationException>(() => builder.FindAll(Mutate));

            bool Mutate(int value)
            {
                builder[0] = -1;
                return value == 0;
            }
        }
    }
}
