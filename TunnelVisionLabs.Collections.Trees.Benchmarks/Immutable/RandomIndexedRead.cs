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

            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            if (Edited)
            {
                var edits = new Random(Count + 107);
                for (int i = 0; i < 2_048; i++)
                {
                    int insert = edits.Next(Count);
                    int remove = edits.Next(Count + 1);
                    int value = -1 - i;
                    values.Insert(insert, value);
                    values.RemoveAt(remove);
                    _tree = _tree.Insert(insert, value).RemoveAt(remove);
                    _list = _list.Insert(insert, value).RemoveAt(remove);
                }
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
