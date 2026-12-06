// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Fact]
        public void TestRemoveValuesRemovesFirstRemainingEqualItem()
        {
            var original = ImmutableTreeList.Create("a", "keep", "A", "end");
            IImmutableList<string> source = original;
            var comparer = StringComparer.OrdinalIgnoreCase;
            Assert.Equal(new[] { "keep", "A", "end" }, source.RemoveRange(SingleUse(new[] { "A" }), comparer));
            Assert.Equal(new[] { "keep", "end" }, source.RemoveRange(SingleUse(new[] { "A", "a", "A" }), comparer));
            Assert.Same(source, source.RemoveRange(Enumerable.Empty<string>(), comparer));
            Assert.Same(source, source.RemoveRange(new[] { "missing" }, comparer));
            Assert.Equal(new[] { "a", "keep", "A", "end" }, original);
        }

        [Fact]
        public void TestValueRemovalConsumesRequestsAfterEmptyingTheList()
        {
            var tree = ImmutableTreeList.Create(1, 2);
            var failure = new InvalidOperationException("Request enumeration failed.");
            Assert.Same(failure, Record.Exception(() => tree.RemoveRange(SingleUse(Requests()))));
            Assert.Equal(new[] { 1, 2 }, tree);

            IEnumerable<int> Requests()
            {
                yield return 1;
                yield return 2;
                throw failure;
            }
        }
    }
}
