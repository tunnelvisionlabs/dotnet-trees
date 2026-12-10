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
        public void TestFilterAndConversionVisitInListOrder()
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
            Assert.Equal(values, seen);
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

        [Theory]
        [InlineData(3, 2)]
        [InlineData(16, 7)]
        [InlineData(65, 0)]
        public void TestConvertAllReadsOriginalBuilderWhenConverterEdits(int count, int editAt)
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            for (int i = 0; i < count; i++)
                builder.Add(i);

            int next = 0;
            var result = builder.ConvertAll(value =>
            {
                Assert.Equal(next++, value);
                if (value == editAt)
                {
                    builder.Add(count);
                    builder[count - 1] = -1;
                }

                return value + 100;
            });

            Assert.Equal(count, next);
            Assert.Equal(count + 1, builder.Count);
            Assert.Equal(-1, builder[count - 1]);
            Assert.Equal(count, builder[count]);
            builder.Validate(ValidationRules.None);
            result.Validate(ValidationRules.None);
            Assert.Equal(Enumerable.Range(100, count), result);
            var edited = result.ToBuilder();
            edited[count - 1] = 0;
            Assert.Equal(100 + count - 1, result[count - 1]);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public void TestConvertAllRejectsNullConverter(int count)
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, count));
            Assert.Throws<ArgumentNullException>("converter", () => tree.ConvertAll<int>(null!));
            Assert.Throws<ArgumentNullException>("converter", () => tree.ToBuilder().ConvertAll<int>(null!));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestConvertAllStopsAtFirstConverterFailure(bool useBuilder)
        {
            var tree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            var builder = tree.ToBuilder();
            var expected = new ArgumentException("Conversion failed.");
            int next = 0;
            Assert.Same(expected, Record.Exception(() => useBuilder ? builder.ConvertAll(Convert) : tree.ConvertAll(Convert)));
            Assert.Equal(10, next);

            int Convert(int value)
            {
                Assert.Equal(next++, value);
                return value == 9 ? throw expected : value;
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
