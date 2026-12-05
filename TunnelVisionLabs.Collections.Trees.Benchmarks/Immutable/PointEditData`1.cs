// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Globalization;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.Versioning;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    internal static class PointEditData<T>
    {
        internal const int MultilevelCount = 2_048;
        internal const int InteriorIndex = 1_026;

        internal static T[] CreateValues(int count)
        {
            return Enumerable.Range(0, count).Select(CreateValue).ToArray();
        }

        internal static T CreateValue(int index)
        {
            if (typeof(T) == typeof(int))
                return (T)(object)index;

            if (typeof(T) == typeof(string))
                return (T)(object)index.ToString(CultureInfo.InvariantCulture);

            if (typeof(T) == typeof((long, long, long, long)))
                return (T)(object)((long)index, index + 1L, index + 2L, index + 3L);

            throw new NotSupportedException(typeof(T).FullName);
        }

        internal static void Verify(IEnumerable<T> result, IEnumerable<T> expected)
        {
            if (!result.SequenceEqual(expected))
                throw new InvalidOperationException("The benchmark edit produced unexpected elements.");
        }

        internal static void ReportAssemblies()
        {
            string? treeTarget = typeof(ImmutableTreeList<T>).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
            Version? referenceVersion = typeof(ImmutableList<T>).Assembly.GetName().Version;
            Console.WriteLine($"ImmutableTreeList library target {treeTarget}");
            Console.WriteLine($"ImmutableList assembly version {referenceVersion}");
        }
    }
}
