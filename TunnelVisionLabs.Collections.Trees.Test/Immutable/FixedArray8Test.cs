// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.Versioning;
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public class FixedArray8Test
    {
        [Fact]
        public void TestBoundsCheck()
        {
            FixedArray8<int> array = default;
            int negativeIndex = -1;
            Assert.Throws<IndexOutOfRangeException>(() => array[negativeIndex]);
            Assert.Throws<IndexOutOfRangeException>(() => array[negativeIndex] = 0);
            Assert.Throws<IndexOutOfRangeException>(() => array[array.Length]);
            Assert.Throws<IndexOutOfRangeException>(() => array[array.Length] = 0);
        }

        [Fact]
        public void TestMarkAsUnusedRetainsInt()
        {
            FixedArray8<int> array = default;
            array[0] = 42;

            array.MarkAsUnused(0, 1);

            Assert.Equal(42, array[0]);
        }

        [Fact]
        public void TestMarkAsUnusedDouble()
        {
            FixedArray8<double> array = default;
            array[0] = 42.0;

            array.MarkAsUnused(0, 1);

            // The validator also loads older library builds into modern test hosts.
            string framework = typeof(FixedArray8<>).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;
            bool retainsDouble = framework == ".NETStandard,Version=v2.1"
                || framework.StartsWith(".NETCoreApp,", StringComparison.Ordinal);
            Assert.Equal(retainsDouble ? 42.0 : 0.0, array[0]);
        }

        [Fact]
        public void TestMarkAsUnusedClearsReferences()
        {
            FixedArray8<string?> array = default;
            array[0] = "sample";

            array.MarkAsUnused(0, 1);

            Assert.Null(array[0]);
        }

        [Fact]
        public void TestSortSmallRange()
        {
            FixedArray8<int> array = default;
            array.Sort(0, 0, Comparer<int>.Default);
            array.Sort(1, 1, Comparer<int>.Default);
            for (int i = 0; i < array.Length; i++)
            {
                Assert.Equal(0, array[i]);
            }
        }
    }
}
