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
            projected.Validate(ValidationRules.None);
            values[0] = -1;
            Assert.Equal(values, seen);
            Assert.Equal(values.Select(value => value + 100L), projected);

            seen.Clear();
            filtered = builder.FindAll(KeepEven);
            filtered.Validate(ValidationRules.RequirePacked);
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
        [InlineData(false, 3, 2)]
        [InlineData(true, 3, 2)]
        [InlineData(false, 16, 7)]
        [InlineData(true, 16, 7)]
        [InlineData(false, 65, 0)]
        [InlineData(true, 65, 0)]
        public void TestBuilderProjectionStopsAfterGrowth(bool convert, int count, int editAt)
        {
            var builder = CreateWritableRange(0, count);
            int next = 0;
            Assert.Throws<InvalidOperationException>(() => Project(builder, convert, Visit));
            Assert.Equal(editAt + 1, next);
            Assert.Equal(count + 1, builder.Count);
            Assert.Equal(-1, builder[count - 1]);
            Assert.Equal(count, builder[count]);
            builder.Validate(ValidationRules.None);

            void Visit(int value)
            {
                Assert.Equal(next++, value);
                if (value == editAt)
                {
                    builder.Add(count);
                    builder[count - 1] = -1;
                }
            }
        }

        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void TestBuilderProjectionRejectsReplacementOnLastElement(bool convert, bool freeze)
        {
            var builder = CreateWritableRange(0, 65);
            var snapshot = freeze ? builder.ToImmutable() : null;
            Assert.Throws<InvalidOperationException>(() => Project(builder, convert, value =>
            {
                if (value == 64)
                    builder[0] = -1;
            }));

            Assert.Equal(-1, builder[0]);
            if (snapshot != null)
                Assert.Equal(0, snapshot[0]);
            builder.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestBuilderProjectionPreservesCallbackFailureAfterEdit(bool convert)
        {
            var builder = CreateWritableRange(0, 16);
            var failure = new NotSupportedException();
            var actual = Assert.Throws<NotSupportedException>(() => Project(builder, convert, value =>
            {
                builder.Clear();
                throw failure;
            }));

            Assert.Same(failure, actual);
            Assert.Empty(builder);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestBuilderProjectionAllowsSnapshotsAndNestedReads(bool convert)
        {
            var builder = CreateWritableRange(0, 65);
            ImmutableTreeList<int>? snapshot = null;
            var result = Project(builder, convert, value =>
            {
                if (value == 7)
                {
                    snapshot = builder.ToImmutable();
                    Assert.Equal(64, builder.FindIndex(item => item == 64));
                }
            });

            builder[0] = -1;
            Assert.Equal(0, snapshot![0]);
            Assert.Equal(Enumerable.Range(0, 65), result);
            result.Validate(ValidationRules.None);
        }

        [Theory]
        [InlineData(3)]
        [InlineData(16)]
        [InlineData(65)]
        [InlineData(513)]
        public void TestConvertAllPreservesIndicesFromWritableBuilder(int count)
        {
            var builder = CreateWritableRange(0, count);
            var result = builder.ConvertAll(value => value + 100L);
            builder[0] = -1;

            // A writable index node may not have computed its routing shift yet.
            result.Validate(ValidationRules.None);
            Assert.Equal(count, result.Count);
            for (int i = 0; i < count; i++)
                Assert.Equal(100L + i, result[i]);

            var edited = result.ToBuilder();
            edited[count - 1] = 0;
            Assert.Equal(100L + count - 1, result[count - 1]);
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

        private static ImmutableTreeList<int> Project(ImmutableTreeList<int>.Builder builder, bool convert, Action<int> visit)
        {
            if (convert)
            {
                return builder.ConvertAll(value =>
                {
                    visit(value);
                    return value;
                });
            }

            return builder.FindAll(value =>
            {
                visit(value);
                return true;
            });
        }
    }
}
