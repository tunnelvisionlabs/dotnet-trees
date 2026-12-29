// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Linq.Expressions;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    /// <summary>
    /// Contains tests for the <see cref="ImmutableTreeList"/> factory class.
    /// </summary>
    public class ImmutableTreeListFactoryTest
    {
        [Fact]
        public void TestCreateEmpty()
        {
            Assert.NotNull(ImmutableTreeList.Create<int>());
            Assert.Empty(ImmutableTreeList.Create<int>());
            Assert.Same(ImmutableTreeList.Create<int>(), ImmutableTreeList.Create<int>());
            Assert.NotSame(ImmutableTreeList.Create<string>(), ImmutableTreeList.Create<object>());
        }

        [Fact]
        public void TestCreateSingle()
        {
            Assert.NotNull(ImmutableTreeList.Create(1));
            Assert.Single(ImmutableTreeList.Create(1));
            Assert.NotSame(ImmutableTreeList.Create(1), ImmutableTreeList.Create(2));
            Assert.Equal(1, ImmutableTreeList.Create(1)[0]);
        }

        [Fact]
        public void TestCreateMany()
        {
            Assert.NotNull(ImmutableTreeList.Create(1, 5, 4));
            Assert.Equal(3, ImmutableTreeList.Create(1, 5, 4).Count);
            Assert.Equal(new[] { 1, 5, 4 }, ImmutableTreeList.Create(1, 5, 4));
        }

        [Fact]
        public void TestCreateFromArrayPreservesNullValidation()
        {
            int[] items = { 1, 5, 4 };
            ImmutableTreeList<int> list = ImmutableTreeList.Create(items);
            Assert.Equal(items, list);
            Assert.Throws<ArgumentNullException>("collection", () => ImmutableTreeList.Create<int>(null!));
            Assert.Throws<ArgumentNullException>("collection", () => ImmutableTreeList.Create<object>((string[])null!));
        }

        [Fact]
        public void TestExpandedCreateArgumentsStillBindToArrayInExpressionTrees()
        {
            Expression<Func<ImmutableTreeList<int>>> create = () => ImmutableTreeList.Create(1, 5, 4);
            var call = Assert.IsAssignableFrom<MethodCallExpression>(create.Body);
            Assert.Equal(typeof(int[]), Assert.Single(call.Arguments).Type);
        }

        [Fact]
        public void TestCreateFromSpanCopiesOnlyTheSlice()
        {
            Assert.Same(ImmutableTreeList<int>.Empty, ImmutableTreeList.Create(default(ReadOnlySpan<int>)));

            int[] items = { -1, 1, 2, 3, 4, 5, 6, 7, 8, 8, 9, -2 };
            var slice = new ReadOnlySpan<int>(items, 1, 10);
            var list = ImmutableTreeList.Create(slice);
            Array.Clear(items, 0, items.Length);
            list.Validate(ValidationRules.RequirePacked);
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8, 8, 9 }, list);
        }

        [Fact]
        public void TestCollectionExpressionsPreserveOrderAndCopySpreadElements()
        {
            int[] middle = { 2, 3 };
            ImmutableTreeList<int> empty =
                [];
            ImmutableTreeList<int> populated =
                [1, 2, 2];
            ImmutableTreeList<int> spread =
                [1, ..middle, 4];

            middle[0] = -1;
            Assert.Same(ImmutableTreeList<int>.Empty, empty);
            Assert.Equal(new[] { 1, 2, 2 }, populated);
            Assert.Equal(new[] { 1, 2, 3, 4 }, spread);
        }

        [Fact]
        public void TestCreateBuilder()
        {
            Assert.NotNull(ImmutableTreeList.CreateBuilder<int>());
            Assert.Empty(ImmutableTreeList.CreateBuilder<int>());
            Assert.NotSame(ImmutableTreeList.CreateBuilder<int>(), ImmutableTreeList.CreateBuilder<int>());

            var builder1 = ImmutableTreeList.CreateBuilder<int>();
            var builder2 = ImmutableTreeList.CreateBuilder<int>();
            Assert.Empty(builder1);
            builder1.Add(1);
            Assert.Single(builder1);
            Assert.Empty(builder2);
        }

        [Fact]
        public void TestCreateRange()
        {
            Assert.NotNull(ImmutableTreeList.CreateRange(new[] { 1, 5, 4 }));
            Assert.Equal(3, ImmutableTreeList.CreateRange(new[] { 1, 5, 4 }).Count);
            Assert.Equal(new[] { 1, 5, 4 }, ImmutableTreeList.CreateRange(new[] { 1, 5, 4 }));
        }

        [Fact]
        public void TestToImmutableTreeList()
        {
            Assert.NotNull(new[] { 1, 5, 4 }.ToImmutableTreeList());
            Assert.Equal(3, new[] { 1, 5, 4 }.ToImmutableTreeList().Count);
            Assert.Equal(new[] { 1, 5, 4 }, new[] { 1, 5, 4 }.ToImmutableTreeList());

            // If the source is already an immutable tree list, the method simply returns the same instance
            IEnumerable<int> source = ImmutableTreeList.Create(1, 5, 4);
            Assert.Same(source, source.ToImmutableTreeList());
        }

        [Fact]
        public void TestToImmutableTreeListReusesBuilderSnapshotUntilEdited()
        {
            var builder = ImmutableTreeList.CreateBuilder<int>();
            Assert.Same(builder.ToImmutable(), builder.ToImmutableTreeList());

            builder.AddRange(new[] { 1, 5, 4 });
            var original = builder.ToImmutableTreeList();
            Assert.Same(builder.ToImmutable(), original);
            Assert.Same(original, ImmutableTreeList.ToImmutableTreeList(builder));

            builder.Insert(1, 4);
            var edited = ImmutableTreeList.ToImmutableTreeList(builder);
            Assert.Same(builder.ToImmutable(), edited);
            Assert.Same(edited, builder.ToImmutableTreeList());
            Assert.Equal(new[] { 1, 4, 5, 4 }, edited);
            Assert.Equal(new[] { 1, 5, 4 }, original);

            IEnumerable<int> source = builder;
            Assert.Equal(new[] { 1, 4, 5, 4 }, source.ToImmutableTreeList());
        }

        [Fact]
        public void TestToImmutableTreeListRejectsNullBuilder()
        {
            ImmutableTreeList<int>.Builder builder = null!;
            Assert.Throws<ArgumentNullException>("builder", () => builder.ToImmutableTreeList());
            Assert.Throws<ArgumentNullException>("builder", () => ImmutableTreeList.ToImmutableTreeList(builder));
        }
    }
}
