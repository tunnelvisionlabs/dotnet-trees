// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Measures typed copies within a leaf and across a leaf-parent boundary.</summary>
    /// <typeparam name="T">The type of element to copy.</typeparam>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [JsonExporterAttribute.Brief]
    public class ShortRangeCopies<T>
    {
        private ImmutableTreeList<T> _packed = ImmutableTreeList<T>.Empty;
        private ImmutableTreeList<T> _singleLeaf = ImmutableTreeList<T>.Empty;
        private T[] _destination = null!;

        /// <summary>Gets or sets the number of elements to copy.</summary>
        /// <value>The length of the source range and destination array.</value>
        [Params(1, 2, 4, 8)]
        public int Count { get; set; }

        /// <summary>Creates the source lists and preallocates the destination array.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            _packed = ImmutableTreeList.CreateRange(PointEditData<T>.CreateValues(4_099));
            _singleLeaf = ImmutableTreeList.CreateRange(PointEditData<T>.CreateValues(Count));
            _destination = new T[Count];
        }

        /// <summary>Copies a range starting at the first slot of an interior leaf.</summary>
        [Benchmark]
        public void WithinLeaf() => _packed.CopyTo(248, _destination, 0, Count);

        /// <summary>Copies a range starting at the last slot under a leaf parent.</summary>
        [Benchmark]
        public void AtParentBoundary() => _packed.CopyTo(255, _destination, 0, Count);

        /// <summary>Copies an entire list stored in one leaf.</summary>
        [Benchmark]
        public void WholeLeaf() => _singleLeaf.CopyTo(_destination);
    }
}
