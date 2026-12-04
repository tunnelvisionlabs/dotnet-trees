// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Reflection;
    using System.Runtime.Versioning;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Compares random indexed reads from packed and previously edited immutable integer lists.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The benchmark compares <c>ImmutableTreeList&lt;int&gt;</c> with <c>ImmutableList&lt;int&gt;</c>.
    /// Both cases read the same sequence of 65,536 integers using the same seeded indices.
    /// The list has several index levels, and the reads span many leaves.
    /// Integers keep the cost of using each returned value small.
    /// </para>
    /// <para>
    /// In the packed tree, every index node has the maximum number of children and every leaf
    /// has the maximum number of elements, except that the rightmost node at each level can
    /// have room. In the edited tree, 2,048 random insertion and removal pairs leave index
    /// nodes with different numbers of children and leaves with different numbers of elements.
    /// This models the structure of a list after many edits at different positions. Building
    /// the packed tree from the edited sequence holds the values and their order constant
    /// while the node layout changes.
    /// </para>
    /// <para>
    /// Faster child selection reduces work at each index level. The same routing is used for other
    /// element types, list sizes, and access patterns that cross leaves. Tree depth and locality
    /// affect how much the savings contribute to each read.
    /// </para>
    /// <para>
    /// Setup constructs and edits the lists, generates the indices, and verifies the contents.
    /// Each reported operation is one lookup plus the shared loop and checksum work.
    /// </para>
    /// </remarks>
    public class RandomIndexedRead
    {
        private const int Count = 65_536;
        private readonly int[] _indices = new int[Count];
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;

        [Params(false, true)]
        public bool Edited
        {
            get;
            set;
        }

        [GlobalSetup]
        public void SetUp()
        {
            string? treeTarget = typeof(ImmutableTreeList<int>).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
            Version? referenceVersion = typeof(ImmutableList<int>).Assembly.GetName().Version;
            Console.WriteLine($"ImmutableTreeList library target {treeTarget}");
            Console.WriteLine($"ImmutableList assembly version {referenceVersion}");

            var values = new List<int>(Count + 1);
            var reads = new Random(20261130);
            for (int i = 0; i < Count; i++)
            {
                values.Add(i);
                _indices[i] = reads.Next(Count);
            }

            if (Edited)
            {
                _tree = ImmutableTreeList.CreateRange(values);
                _list = ImmutableList.CreateRange(values);
            }

            var edits = new Random(Count + 107);
            for (int i = 0; i < 2_048; i++)
            {
                int insert = edits.Next(Count);
                int remove = edits.Next(Count + 1);
                int value = -1 - i;
                values.Insert(insert, value);
                values.RemoveAt(remove);
                if (Edited)
                {
                    _tree = _tree.Insert(insert, value).RemoveAt(remove);
                    _list = _list.Insert(insert, value).RemoveAt(remove);
                }
            }

            if (!Edited)
            {
                _tree = ImmutableTreeList.CreateRange(values);
                _list = ImmutableList.CreateRange(values);
            }

            for (int i = 0; i < Count; i++)
            {
                if (_tree[i] != values[i] || _list[i] != values[i])
                    throw new InvalidOperationException($"Unexpected value at index {i}.");
            }
        }

        [Benchmark(Baseline = true, OperationsPerInvoke = Count)]
        public long ReadImmutableList()
        {
            long checksum = 0;
            foreach (int index in _indices)
                checksum += _list[index];

            return checksum;
        }

        [Benchmark(OperationsPerInvoke = Count)]
        public long ReadImmutableTreeList()
        {
            long checksum = 0;
            foreach (int index in _indices)
                checksum += _tree[index];

            return checksum;
        }
    }
}
