// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
#if NET8_0_OR_GREATER
    using System.Collections.Immutable;
#endif
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListBuilderTest
    {
        [Fact]
        public void TestRemoveWithComparerRemovesFirstMatch()
        {
            var snapshot = ImmutableTreeList.Create("a", "keep", "A", "a");
            var builder = snapshot.ToBuilder();
            CollectionAssert.EnumeratorInvalidated(builder, () => Assert.True(builder.Remove("A", StringComparer.OrdinalIgnoreCase)));
            Assert.Equal(new[] { "keep", "A", "a" }, builder);
            Assert.True(builder.Remove("A", equalityComparer: null));
            CollectionAssert.EnumeratorNotInvalidated(builder, () => Assert.False(builder.Remove("A", equalityComparer: null)));
            Assert.Equal(new[] { "keep", "a" }, builder);
            Assert.Equal(new[] { "a", "keep", "A", "a" }, snapshot);
        }

        [Fact]
        public void TestRemoveRangeAcrossLeavesPreservesSurvivorOrder()
        {
            var snapshot = ImmutableTreeList.CreateRange(Enumerable.Range(0, 25));
            var builder = snapshot.ToBuilder();
            CollectionAssert.EnumeratorNotInvalidated(builder, () => builder.RemoveRange(builder.Count, 0));
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.RemoveRange(7, 11));
            builder.Validate(ValidationRules.None);
            Assert.Equal(Enumerable.Range(0, 7).Concat(Enumerable.Range(18, 7)), builder);
            CollectionAssert.EnumeratorInvalidated(builder, () => builder.RemoveRange(0, builder.Count));
            Assert.Empty(builder);
            Assert.Equal(Enumerable.Range(0, 25), snapshot);
        }

        [Theory]
        [InlineData(-1, 0, "index")]
        [InlineData(4, 0, "index")]
        [InlineData(4, -1, "index")]
        [InlineData(0, -1, "count")]
        [InlineData(3, 1, "count")]
        [InlineData(1, 3, "count")]
        [InlineData(1, int.MaxValue, "count")]
        public void TestRemoveRangeValidatesBeforeRemoving(int index, int count, string parameter)
        {
            var builder = ImmutableTreeList.Create(1, 2, 3).ToBuilder();
            CollectionAssert.EnumeratorNotInvalidated(builder, () =>
                Assert.Throws<ArgumentOutOfRangeException>(parameter, () => builder.RemoveRange(index, count)));
            Assert.Equal(new[] { 1, 2, 3 }, builder);
        }

        [Fact]
        public void TestRemoveRangeRemovesFirstRemainingMatchPerRequest()
        {
            var snapshot = ImmutableTreeList.Create("a", "keep", "A", "a", "A", "end");
            var builder = snapshot.ToBuilder();
            Assert.Throws<ArgumentNullException>("items", () => builder.RemoveRange(null!));
            Assert.Throws<ArgumentNullException>("items", () => builder.RemoveRange(null!, StringComparer.OrdinalIgnoreCase));
            builder.RemoveRange(new[] { "A", "missing", "A" }, StringComparer.OrdinalIgnoreCase);
            Assert.Equal(new[] { "keep", "a", "A", "end" }, builder);
            builder.RemoveRange(new[] { "A" }, equalityComparer: null);
            Assert.Equal(new[] { "keep", "a", "end" }, builder);
            builder.RemoveRange(new[] { "a" });
            Assert.Equal(new[] { "keep", "end" }, builder);
            Assert.Equal(new[] { "a", "keep", "A", "a", "A", "end" }, snapshot);
        }

        [Fact]
        public void TestRemoveRangeRetainsCompletedRemovalsWhenEnumerationFails()
        {
            var snapshot = ImmutableTreeList.Create(1, 2, 3);
            var builder = snapshot.ToBuilder();
            Check(builder, builder.RemoveRange);
            builder.Validate(ValidationRules.None);
            Assert.Equal(new[] { 1, 2, 3 }, snapshot);
#if NET8_0_OR_GREATER
            var reference = ImmutableList.Create(1, 2, 3).ToBuilder();
            Check(reference, reference.RemoveRange);
#endif

            static void Check(IEnumerable<int> source, Action<IEnumerable<int>> remove)
            {
                CollectionAssert.EnumeratorNotInvalidated(source, () => remove(Enumerable.Empty<int>()));
                CollectionAssert.EnumeratorNotInvalidated(source, () => remove(new[] { 42 }));
                var failure = new ApplicationException();
                CollectionAssert.EnumeratorInvalidated(source, () =>
                    Assert.Same(failure, Assert.Throws<ApplicationException>(() => remove(Requests()))));
                Assert.Equal(new[] { 1, 3 }, source);

                // Removing the first request invalidates the source enumerator when the builder is its own input.
                Assert.Throws<InvalidOperationException>(() => remove(source));
                Assert.Equal(new[] { 3 }, source);

                IEnumerable<int> Requests()
                {
                    yield return 2;
                    throw failure;
                }
            }
        }
    }
}
