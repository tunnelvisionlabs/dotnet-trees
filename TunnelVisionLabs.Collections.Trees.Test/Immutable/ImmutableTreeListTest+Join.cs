// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.Versioning;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Fact]
        public void TestWideRangeEditsOnWorkerThreads()
        {
            var start = new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory!, "WideRangeSplice.exe"))
            {
                Arguments = typeof(ImmutableTreeList<>).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            using var process = Process.Start(start);
            string error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            Assert.True(process.ExitCode == 0, $"Wide range checks exited with code {process.ExitCode}. {error}");
        }

        [Theory]
        [InlineData(3, 2, false)]
        [InlineData(3, 8, false)]
        [InlineData(7, 6, false)]
        [InlineData(8, 8, false)]
        [InlineData(65, 3, false)]
        [InlineData(3, 65, false)]
        [InlineData(513, 65, false)]
        [InlineData(33, 4_099, false)]
        [InlineData(96, 96, false)]
        [InlineData(512, 512, false)]
        [InlineData(512, 4_096, false)]
        [InlineData(4_099, 4_099, false)]
        [InlineData(513, 65, true)]
        [InlineData(65, 513, true)]
        [InlineData(4_099, 4_099, true)]
        public void TestInsertImmutableRange(int leftCount, int rightCount, bool edited)
        {
            var left = CreateJoinOperand(leftCount, 0, edited, 112);
            var right = CreateJoinOperand(rightCount, -rightCount, edited, 113);
            int[] leftValues = left.ToArray();
            int[] rightValues = right.ToArray();
            int[] positions = { 0, 1, leftCount / 2, Math.Min(8, leftCount), Math.Min(64, leftCount), leftCount - 1, leftCount };
            foreach (int index in positions.Distinct())
            {
                var expected = new List<int>(leftValues);
                expected.InsertRange(index, rightValues);

                var result = Assert.IsType<ImmutableTreeList<int>>(((IImmutableList<int>)left).InsertRange(index, right));
                result.Validate(ValidationRules.None);
                Assert.Equal(expected, result);
                if (index == leftCount)
                {
                    var appended = left.AddRange(right);
                    appended.Validate(ValidationRules.None);
                    Assert.Equal(expected, appended);
                }

                var builder = left.ToBuilder();
                builder[leftCount - 1] = int.MinValue;
                expected[index == leftCount ? leftCount - 1 : leftCount + rightCount - 1] = int.MinValue;
                builder.InsertRange(index, right);
                builder.Validate(ValidationRules.None);
                var snapshot = builder.ToImmutable();
                Assert.Equal(expected, snapshot);

                builder.Insert(index, int.MaxValue);
                builder.RemoveAt(index + 1);
                builder.Validate(ValidationRules.None);
                Assert.Equal(expected, snapshot);
                expected[index] = int.MaxValue;
                Assert.Equal(expected, builder);
            }

            Assert.Equal(leftValues, left);
            Assert.Equal(rightValues, right);
        }

        [Fact]
        public void TestJoinEmptyOperandsAndBuilderVersion()
        {
            var empty = ImmutableTreeList<int>.Empty;
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(0, 65));
            Assert.Same(empty, empty.AddRange(empty));
            Assert.Same(list, empty.AddRange(list));
            Assert.Same(list, empty.InsertRange(0, list));
            Assert.Same(list, list.AddRange(empty));
            Assert.Same(list, list.InsertRange(1, empty));
            Assert.Throws<ArgumentOutOfRangeException>("index", () => list.InsertRange(-1, empty));
            Assert.Throws<ArgumentOutOfRangeException>(null, () => list.InsertRange(list.Count + 1, empty));

            var builder = list.ToBuilder();
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.AddRange(empty));
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.AddRange(empty.ToBuilder()));
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.InsertRange(1, empty));
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.InsertRange(builder.Count, empty));
            Assert.Same(list, builder.ToImmutable());
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.AddRange(list));
            Assert.Equal(list.Concat(list), builder);

            builder.Clear();
            builder.AddRange(list);
            builder[0] = -1;
            Assert.Equal(0, list[0]);
            builder.Validate(ValidationRules.None);
        }

        [Fact]
        public void TestJoinSnapshotWithItselfAndEditEachCopy()
        {
            var left = ImmutableTreeList.CreateRange(Enumerable.Range(0, 519).Select(i => ((object?)(i % 3 == 0 ? null : new object()), i)));
            var values = left.ToArray();

            var appended = left.AddRange(left);
            appended.Validate(ValidationRules.None);
            Assert.Equal(values.Concat(values), appended);

            var builder = left.ToBuilder();
            builder.AddRange(left);
            builder[1] = (null, -1);
            builder[left.Count + 2] = (null, -2);
            builder.Validate(ValidationRules.None);
            Assert.Equal(values[1], builder[left.Count + 1]);
            Assert.Equal(values[2], builder[2]);
            Assert.Equal(values, left);
            Assert.Equal(values.Concat(values), appended);

            var inserted = left.InsertRange(7, left);
            inserted.Validate(ValidationRules.None);
            Assert.Equal(values.Take(7).Concat(values).Concat(values.Skip(7)), inserted);
        }

        [Fact]
        public void TestAddRangeToFullRightEdgeStaysPacked()
        {
            var left = ImmutableTreeList.CreateRange(Enumerable.Range(0, 512));
            var right = ImmutableTreeList.CreateRange(Enumerable.Range(512, 7));
            var result = left.AddRange(right);
            result.Validate(ValidationRules.RequirePacked);
            Assert.Equal(Enumerable.Range(0, 519), result);
        }

        [Fact]
        public void TestJoinSharesFullSubtreeAndChecksCountOverflow()
        {
            var left = ImmutableTreeList.CreateRange(Enumerable.Range(0, 64));
            var right = ImmutableTreeList.CreateRange(Enumerable.Range(64, 64));
            var joined = left.AddRange(right);
            joined.Validate(ValidationRules.RequirePacked);

            // A full index and its full leaves can become the first subtree without copying.
            FieldInfo rootField = typeof(ImmutableTreeList<int>).GetField("_root", BindingFlags.Instance | BindingFlags.NonPublic)!;
            object joinedRoot = rootField.GetValue(joined)!;
            PropertyInfo firstChild = joinedRoot.GetType().GetProperty("FirstChild", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert.Same(rootField.GetValue(left), firstChild.GetValue(joinedRoot));

            var sequenceBuilder = left.ToBuilder();
            sequenceBuilder.AddRange(Enumerable.Range(64, 64));
            var sequenceJoin = sequenceBuilder.ToImmutable();
            sequenceJoin.Validate(ValidationRules.RequirePacked);
            Assert.Equal(Enumerable.Range(0, 128), sequenceJoin);
            Assert.Same(rootField.GetValue(left), firstChild.GetValue(rootField.GetValue(sequenceJoin)));

            // Full subtrees let the logical count grow without materializing a billion items.
            for (int exponent = 8; exponent <= 30; exponent++)
            {
                joined = joined.AddRange(joined);
                Assert.Equal(1 << exponent, joined.Count);
            }

            Assert.Equal(1 << 30, joined.Count);
            Assert.Equal(127, joined[joined.Count - 1]);
            Assert.Throws<OverflowException>(() => joined.AddRange(joined));
            var builder = joined.ToBuilder();
            Assert.Throws<OverflowException>(() => builder.AddRange(joined));
            Assert.Throws<OverflowException>(() => builder.InsertRange(1, joined));
            Assert.Same(joined, builder.ToImmutable());
        }

        [Fact]
        public void TestGrowthRejectsCountOverflowBeforeEditing()
        {
            var half = ImmutableTreeList.Create(1);
            for (int i = 0; i < 30; i++)
                half = half.AddRange(half);

            var full = half.AddRange(half.RemoveAt(half.Count - 1));
            Assert.Equal(int.MaxValue, full.Count);
            Assert.Throws<OverflowException>(() => full.Add(2));
            Assert.Throws<OverflowException>(() => full.Insert(0, 2));
            Assert.Throws<OverflowException>(() => full.AddRange(new[] { 2 }));
            Assert.Throws<OverflowException>(() => full.InsertRange(0, GetItems()));
            Assert.Same(full, full.AddRange(Enumerable.Empty<int>()));

            var builder = full.ToBuilder();
            builder[0] = 3;
            Assert.Throws<OverflowException>(() => builder.Add(2));
            Assert.Throws<OverflowException>(() => builder.Insert(0, 2));
            Assert.Throws<OverflowException>(() => builder.AddRange(new[] { 2 }));
            Assert.Throws<OverflowException>(() => builder.AddRange(new List<int> { 2 }));
            Assert.Throws<OverflowException>(() => builder.InsertRange(0, GetItems()));
            Assert.Throws<OverflowException>(() => builder.AddRange(half.ToBuilder()));
            Assert.Throws<OverflowException>(() => builder.InsertRange(0, builder));
            builder.AddRange(Enumerable.Empty<int>());
            Assert.Equal(int.MaxValue, builder.Count);
            Assert.Equal(3, builder[0]);
            Assert.Equal(1, builder[builder.Count - 1]);
            Assert.Equal(1, full[0]);

            // One free slot is enough for a singleton. Reject a longer input before committing its prefix.
            builder.RemoveAt(builder.Count - 1);
            Assert.Throws<OverflowException>(() => builder.AddRange(GetItems()));
            Assert.Equal(int.MaxValue - 1, builder.Count);
            Assert.Equal(1, builder[builder.Count - 1]);
            builder.AddRange(new[] { 2 });
            Assert.Equal(int.MaxValue, builder.Count);
            Assert.Equal(2, builder[builder.Count - 1]);

            // The source fits within the original limit, so the builder checks for changes after enumeration.
            builder.RemoveAt(builder.Count - 1);
            Assert.Throws<InvalidOperationException>(() => builder.AddRange(GrowBuilderAndYield()));
            Assert.Equal(int.MaxValue, builder.Count);
            Assert.Equal(5, builder[builder.Count - 1]);

            // The builder starts full. Removing an element during enumeration cannot raise the limit.
            bool disposed = false;
            Assert.Throws<OverflowException>(() => builder.AddRange(FreeSlotAndYield()));
            Assert.True(disposed);
            Assert.Equal(int.MaxValue - 1, builder.Count);
            Assert.Equal(1, builder[builder.Count - 1]);

            IEnumerable<int> FreeSlotAndYield()
            {
                try
                {
                    builder.RemoveAt(builder.Count - 1);
                    yield return 6;
                    throw new InvalidOperationException("Enumeration continued past the first excess element.");
                }
                finally
                {
                    disposed = true;
                }
            }

            IEnumerable<int> GrowBuilderAndYield()
            {
                builder.Add(5);
                yield return 2;
            }

            static IEnumerable<int> GetItems()
            {
                yield return 2;
                yield return 4;
                throw new InvalidOperationException("Enumeration continued past the available capacity.");
            }
        }

        [Fact]
        public void TestSpliceLargeSharedSourceWithShortRightEdge()
        {
            var source = ImmutableTreeList.CreateRange(Enumerable.Range(0, 64));
            while (source.Count < (1 << 28))
                source = source.AddRange(source);

            source = source.Add(-1);
            var destination = ImmutableTreeList.CreateRange(Enumerable.Range(100, 8));
            var builder = destination.ToBuilder();
            builder.InsertRange(3, source);

            var result = builder.ToImmutable();
            Assert.Equal(source.Count + 8, result.Count);
            Assert.Equal(102, result[2]);
            Assert.Equal(0, result[3]);
            Assert.Equal(63, result[3 + (1 << 27) - 1]);
            Assert.Equal(-1, result[source.Count + 2]);
            Assert.Equal(103, result[source.Count + 3]);
            builder[source.Count + 2] = 42;
            Assert.Equal(-1, source[source.Count - 1]);
            Assert.Equal(-1, result[source.Count + 2]);
            Assert.Equal(Enumerable.Range(100, 8), destination);
        }

        [Fact]
        public void TestInsertEnumerableAfterJoiningTrees()
        {
            var left = ImmutableTreeList.CreateRange(Enumerable.Range(0, 513));
            var right = ImmutableTreeList.CreateRange(Enumerable.Range(513, 65));
            var builder = left.AddRange(right).ToBuilder();
            builder.InsertRange(512, right.Where(value => value % 2 == 0));
            builder.Validate(ValidationRules.None);
            Assert.Equal(left.Take(512).Concat(right.Where(value => value % 2 == 0)).Concat(left.Skip(512)).Concat(right), builder);
        }

        private static ImmutableTreeList<int> CreateJoinOperand(int count, int firstValue, bool edited, int seed)
        {
            var result = ImmutableTreeList.CreateRange(Enumerable.Range(firstValue, count));
            if (!edited)
                return result;

            var random = new Random(seed);
            var builder = result.ToBuilder();
            for (int i = 0; i < count / 4; i++)
            {
                builder.Insert(random.Next(count + 1), firstValue - i);
                builder.RemoveAt(random.Next(count + 1));
            }

            builder.Validate(ValidationRules.None);
            return builder.ToImmutable();
        }
    }
}
