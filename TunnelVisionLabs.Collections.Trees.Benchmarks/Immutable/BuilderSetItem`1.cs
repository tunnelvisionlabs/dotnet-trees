// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using BenchmarkDotNet.Configs;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Compares the cost of acquiring a builder, making its first replacement, and reusing it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The replacement workloads edit the same interior element in a packed 2,048-element list.
    /// They measure two ways an edit can encounter a shared path and the cost of reusing a writable path.
    /// These paths also occur in larger batches, where the balance depends on how often edits
    /// share a path and how often the application takes an immutable snapshot.
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <c>ToBuilder</c> measures builder creation alone. <c>ToBuilderAndSetItem</c> creates a
    /// fresh builder and replaces an item, which copies the shared path. Their allocation difference
    /// estimates the bytes attributable to the first edit. The timing difference is also an estimate
    /// because the two workloads can be optimized differently by the JIT.
    /// </description></item>
    /// <item><description>
    /// <c>ToImmutableAndSetItem</c> takes an immutable snapshot from an edited builder and then
    /// replaces the item, which copies the path just shared with the snapshot. The new edit leaves
    /// the builder ready for the next invocation. Time and allocation include both calls.
    /// </description></item>
    /// <item><description>
    /// <c>SetItemWritable</c> replaces the same element twice on a path made writable in setup.
    /// The second replacement restores the previous value, so each invocation starts in the same
    /// state. BenchmarkDotNet reports time and allocation per replacement.
    /// </description></item>
    /// </list>
    /// <para>
    /// All setup runs once per benchmark case. The workloads can repeat without rebuilding a pool
    /// of builders between iterations, so BenchmarkDotNet can choose how many invocations to time.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of element in the lists being edited.</typeparam>
    /// <seealso cref="ImmutablePointEdit{T}"/>
    /// <seealso cref="PointEditBatch{T}"/>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByJob)]
    public class BuilderSetItem<T>
    {
        private const int Index = PointEditData<T>.InteriorIndex;

        private ImmutableList<T> _list = ImmutableList<T>.Empty;
        private ImmutableTreeList<T> _tree = ImmutableTreeList<T>.Empty;
        private ImmutableList<T>.Builder _listBuilder = null!;
        private ImmutableTreeList<T>.Builder _treeBuilder = null!;
        private T _previousValue = default!;
        private T _replacement = default!;
        private bool _useReplacement = true;

        /// <summary>
        /// Creates the source lists and checks the initial results of the builder workloads.
        /// </summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            T[] input = PointEditData<T>.CreateValues(PointEditData<T>.MultilevelCount);
            _list = ImmutableList.CreateRange(input);
            _tree = ImmutableTreeList.CreateRange(input);
            _previousValue = PointEditData<T>.CreateValue(-1);
            _replacement = PointEditData<T>.CreateValue(-2);

            PointEditData<T>.Verify(ImmutableListToBuilder(), input);
            PointEditData<T>.Verify(TreeListToBuilder(), input);

            T[] expected = (T[])input.Clone();
            expected[Index] = _replacement;
            PointEditData<T>.Verify(ImmutableListToBuilderAndSetItem(), expected);
            PointEditData<T>.Verify(TreeListToBuilderAndSetItem(), expected);

            _listBuilder = _list.ToBuilder();
            _listBuilder[Index] = _previousValue;
            _treeBuilder = _tree.ToBuilder();
            _treeBuilder[Index] = _previousValue;

            T[] snapshot = (T[])input.Clone();
            snapshot[Index] = _previousValue;
            _useReplacement = true;
            PointEditData<T>.Verify(ImmutableListToImmutableAndSetItem(), snapshot);
            _useReplacement = true;
            PointEditData<T>.Verify(TreeListToImmutableAndSetItem(), snapshot);
            VerifyBuilderValues(_replacement);

            _listBuilder[Index] = _previousValue;
            _treeBuilder[Index] = _previousValue;
            ImmutableListSetItemWritable();
            TreeListSetItemWritable();
            VerifyBuilderValues(_previousValue);
            PointEditData<T>.Verify(_list, input);
            PointEditData<T>.Verify(_tree, input);
            _useReplacement = true;
        }

        /// <summary>
        /// Creates the reference builder without editing it.
        /// </summary>
        /// <returns>The newly created builder.</returns>
        [BenchmarkCategory("ToBuilder")]
        [Benchmark(Baseline = true)]
        public ImmutableList<T>.Builder ImmutableListToBuilder() => _list.ToBuilder();

        /// <summary>
        /// Creates the tree builder without editing it.
        /// </summary>
        /// <returns>The newly created builder.</returns>
        [BenchmarkCategory("ToBuilder")]
        [Benchmark]
        public ImmutableTreeList<T>.Builder TreeListToBuilder() => _tree.ToBuilder();

        /// <summary>
        /// Creates the reference builder and replaces an item.
        /// </summary>
        /// <returns>The builder containing the replacement.</returns>
        [BenchmarkCategory("ToBuilderAndSetItem")]
        [Benchmark(Baseline = true)]
        public ImmutableList<T>.Builder ImmutableListToBuilderAndSetItem()
        {
            var builder = _list.ToBuilder();
            builder[Index] = _replacement;
            return builder;
        }

        /// <summary>
        /// Creates the tree builder and replaces an item.
        /// </summary>
        /// <returns>The builder containing the replacement.</returns>
        [BenchmarkCategory("ToBuilderAndSetItem")]
        [Benchmark]
        public ImmutableTreeList<T>.Builder TreeListToBuilderAndSetItem()
        {
            var builder = _tree.ToBuilder();
            builder[Index] = _replacement;
            return builder;
        }

        /// <summary>
        /// Takes an immutable snapshot of the reference builder and makes its next replacement.
        /// </summary>
        /// <returns>The immutable list before the replacement.</returns>
        [BenchmarkCategory("ToImmutableAndSetItem")]
        [Benchmark(Baseline = true)]
        public ImmutableList<T> ImmutableListToImmutableAndSetItem()
        {
            ImmutableList<T> snapshot = _listBuilder.ToImmutable();
            _listBuilder[Index] = NextReplacement();
            return snapshot;
        }

        /// <summary>
        /// Takes an immutable snapshot of the tree builder and makes its next replacement.
        /// </summary>
        /// <returns>The immutable list before the replacement.</returns>
        [BenchmarkCategory("ToImmutableAndSetItem")]
        [Benchmark]
        public ImmutableTreeList<T> TreeListToImmutableAndSetItem()
        {
            ImmutableTreeList<T> snapshot = _treeBuilder.ToImmutable();
            _treeBuilder[Index] = NextReplacement();
            return snapshot;
        }

        /// <summary>
        /// Replaces an item twice on a writable path in the reference builder.
        /// </summary>
        [BenchmarkCategory("SetItemWritable")]
        [Benchmark(Baseline = true, OperationsPerInvoke = 2)]
        public void ImmutableListSetItemWritable()
        {
            _listBuilder[Index] = _replacement;
            _listBuilder[Index] = _previousValue;
        }

        /// <summary>
        /// Replaces an item twice on a writable path in the tree builder.
        /// </summary>
        [BenchmarkCategory("SetItemWritable")]
        [Benchmark(OperationsPerInvoke = 2)]
        public void TreeListSetItemWritable()
        {
            _treeBuilder[Index] = _replacement;
            _treeBuilder[Index] = _previousValue;
        }

        private T NextReplacement()
        {
            T value = _useReplacement ? _replacement : _previousValue;
            _useReplacement = !_useReplacement;
            return value;
        }

        private void VerifyBuilderValues(T expected)
        {
            // Enumerating the tree builder would freeze the path prepared for the writable workload.
            var comparer = EqualityComparer<T>.Default;
            if (!comparer.Equals(_listBuilder[Index], expected) || !comparer.Equals(_treeBuilder[Index], expected))
                throw new InvalidOperationException("The benchmark builders contain an unexpected replacement.");
        }
    }
}
