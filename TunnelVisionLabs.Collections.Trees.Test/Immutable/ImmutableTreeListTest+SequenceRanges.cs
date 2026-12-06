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

        [Theory]
        [InlineData(3)]
        [InlineData(33)]
        [InlineData(65)]
        public void TestInsertSequenceIntoExistingTree(int index)
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            int[] values = Enumerable.Range(100, 513).ToArray();
            var expected = original.Take(index).Concat(values).Concat(original.Skip(index)).ToArray();
            var inserted = original.InsertRange(index, SingleUse(values));
            var builder = original.ToBuilder();
            builder.InsertRange(index, values);
            var snapshot = builder.ToImmutable();
            Array.Clear(values, 0, values.Length);

            inserted.Validate(ValidationRules.None);
            snapshot.Validate(ValidationRules.None);
            Assert.Equal(expected, inserted);
            Assert.Equal(expected, snapshot);
            Assert.Equal(Enumerable.Range(0, 65), original);
            if (index == original.Count)
                snapshot.Validate(ValidationRules.RequirePacked);
        }

        [Fact]
        public void TestFailingSequenceLeavesFrozenBuilderSnapshotIntact()
        {
            var original = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            var builder = original.ToBuilder();
            Assert.Throws<InvalidOperationException>(() => builder.InsertRange(31, FailAfterValues()));
            Assert.Throws<InvalidOperationException>(() => builder.AddRange(FailAfterValues()));
            Assert.Same(original, builder.ToImmutable());

            builder[0] = -1;
            builder.InsertRange(1, SingleUse(Enumerable.Range(100, 65)));
            builder.Validate(ValidationRules.None);
            Assert.Equal(new[] { -1 }.Concat(Enumerable.Range(100, 65)).Concat(original.Skip(1)), builder);

            static IEnumerable<int> FailAfterValues()
            {
                for (int i = 0; i < 65; i++)
                    yield return i;

                throw new InvalidOperationException("The source could not finish enumeration.");
            }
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
