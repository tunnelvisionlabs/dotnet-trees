// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Compares the cost of replacement on a frozen or writable builder path.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Before each iteration, setup creates 4,096 builders from the same packed 2,048-element
    /// list. The timed loop writes to the same interior index once per builder. Each write
    /// therefore starts with a builder in the state prepared for that case.
    /// </para>
    /// <para>
    /// Setup leaves the builders in one of three states.
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <see cref="BuilderPhase.AfterToBuilder"/> creates the builder. The timed write must copy
    /// the path shared with the original immutable list.
    /// </description></item>
    /// <item><description>
    /// <see cref="BuilderPhase.AfterToImmutable"/> replaces an element and calls <c>ToImmutable()</c>.
    /// The timed write must copy the path shared with the resulting immutable list.
    /// </description></item>
    /// <item><description>
    /// <see cref="BuilderPhase.Writable"/> replaces an element and leaves the edited path writable.
    /// The timed write can reuse that path.
    /// </description></item>
    /// </list>
    /// <para>
    /// Applications that create builders on demand or take periodic snapshots encounter the same
    /// transition back to copying shared nodes. Applications that make several nearby changes
    /// can reuse writable nodes on all or part of a path. The fixed index controls which path is
    /// affected while comparing those states. <see cref="PointEditBatch{T}"/> measures the
    /// combined cost of editing and getting an immutable result with different access patterns.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of element in the lists being edited.</typeparam>
    /// <seealso cref="ImmutablePointEdit{T}"/>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    public class BuilderSetItem<T>
    {
        private const int Operations = 4_096;
        private const int Index = PointEditData<T>.InteriorIndex;
        private readonly ImmutableList<T>.Builder[] _listBuilders = new ImmutableList<T>.Builder[Operations];
        private readonly ImmutableTreeList<T>.Builder[] _treeBuilders = new ImmutableTreeList<T>.Builder[Operations];
        private ImmutableTreeList<T> _tree = ImmutableTreeList<T>.Empty;
        private ImmutableList<T> _list = ImmutableList<T>.Empty;
        private T _previousValue = default!;
        private T _replacement = default!;

        public enum BuilderPhase
        {
            /// <summary>
            /// Edits a builder created from a frozen list.
            /// </summary>
            AfterToBuilder,

            /// <summary>
            /// Edits a builder after an earlier edit and a call to <c>ToImmutable()</c>.
            /// </summary>
            AfterToImmutable,

            /// <summary>
            /// Edits a path made writable by an earlier replacement at the same index.
            /// </summary>
            Writable,
        }

        [ParamsAllValues]
        public BuilderPhase Phase
        {
            get;
            set;
        }

        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            T[] input = PointEditData<T>.CreateValues(PointEditData<T>.MultilevelCount);
            _tree = ImmutableTreeList.CreateRange(input);
            _list = ImmutableList.CreateRange(input);
            _previousValue = PointEditData<T>.CreateValue(-1);
            _replacement = PointEditData<T>.CreateValue(-2);
        }

        [IterationSetup(Target = nameof(EditImmutableListBuilder))]
        public void PrepareImmutableListBuilders()
        {
            for (int i = 0; i < _listBuilders.Length; i++)
            {
                var builder = _list.ToBuilder();
                if (Phase != BuilderPhase.AfterToBuilder)
                {
                    builder[Index] = _previousValue;
                    if (Phase == BuilderPhase.AfterToImmutable)
                        builder.ToImmutable();
                }

                _listBuilders[i] = builder;
            }
        }

        [IterationSetup(Target = nameof(EditTreeListBuilder))]
        public void PrepareTreeListBuilders()
        {
            for (int i = 0; i < _treeBuilders.Length; i++)
            {
                var builder = _tree.ToBuilder();
                if (Phase != BuilderPhase.AfterToBuilder)
                {
                    builder[Index] = _previousValue;
                    if (Phase == BuilderPhase.AfterToImmutable)
                        builder.ToImmutable();
                }

                _treeBuilders[i] = builder;
            }
        }

        [Benchmark(Baseline = true, OperationsPerInvoke = Operations)]
        public void EditImmutableListBuilder()
        {
            foreach (var builder in _listBuilders)
                builder[Index] = _replacement;
        }

        [Benchmark(OperationsPerInvoke = Operations)]
        public void EditTreeListBuilder()
        {
            foreach (var builder in _treeBuilders)
                builder[Index] = _replacement;
        }
    }
}
