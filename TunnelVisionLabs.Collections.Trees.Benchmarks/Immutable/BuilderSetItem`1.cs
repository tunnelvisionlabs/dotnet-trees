// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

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
            /// Edits a builder after it publishes a new snapshot.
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
