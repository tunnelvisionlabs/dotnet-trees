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
    /// Compares edits that each return an immutable list with a builder batch that returns one immutable list.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each case applies the same 32 edits to an initial 2,048-element immutable list.
    /// One case passes the immutable result of each edit to the next edit. The other makes
    /// all edits on one builder. Its timing includes creating the builder with <c>ToBuilder()</c>
    /// and converting the final contents to an immutable list with <c>ToImmutable()</c>.
    /// BenchmarkDotNet reports time and allocation per edit, with those costs spread across the batch.
    /// </para>
    /// <para>
    /// Alternating replacements between two positions in one leaf exercises reuse of a path
    /// already made writable. Scattered replacements use seeded positions across the list,
    /// where the builder can reuse shared ancestors and may still need to copy other paths.
    /// Appends follow the rightmost path across leaf boundaries. Scattered insertions and
    /// removals exercise both path reuse and structural changes. Their indices are chosen
    /// across the list as its count changes.
    /// </para>
    /// <para>
    /// An application may need an immutable snapshot after every update or only after a group of
    /// changes. Cheaper path copying helps whenever an edit encounters a frozen node, even in
    /// batches of other sizes. Faster edits to writable nodes help when paths are reused.
    /// The balance depends on where edits land and how often the application needs a snapshot.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of element in the lists being edited.</typeparam>
    /// <seealso cref="ImmutablePointEdit{T}"/>
    /// <seealso cref="BuilderSetItem{T}"/>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    [GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory, BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByJob)]
    public class PointEditBatch<T>
    {
        private const int EditCount = 32;
        private readonly int[] _indices = new int[EditCount];
        private readonly T[] _values = new T[EditCount];
        private ImmutableTreeList<T> _tree = ImmutableTreeList<T>.Empty;
        private ImmutableList<T> _list = ImmutableList<T>.Empty;
        private PointEditOperation _operation;

        public enum EditScenario
        {
            /// <summary>
            /// Replaces items at two adjacent indices in one leaf.
            /// </summary>
            SetItemNearby,

            /// <summary>
            /// Replaces items at independently chosen indices.
            /// </summary>
            SetItemScattered,

            /// <summary>
            /// Appends each item at the current end of the list.
            /// </summary>
            Append,

            /// <summary>
            /// Inserts items at independently chosen indices.
            /// </summary>
            InsertScattered,

            /// <summary>
            /// Removes items at independently chosen indices.
            /// </summary>
            RemoveScattered,
        }

        [ParamsAllValues]
        public EditScenario Scenario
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
            _operation = Scenario switch
            {
                EditScenario.SetItemNearby or EditScenario.SetItemScattered => PointEditOperation.SetItem,
                EditScenario.Append => PointEditOperation.Add,
                EditScenario.InsertScattered => PointEditOperation.Insert,
                _ => PointEditOperation.RemoveAt,
            };

            var expected = new List<T>(input);
            var random = new Random(108);
            for (int i = 0; i < EditCount; i++)
            {
                T value = PointEditData<T>.CreateValue(-1 - i);
                int index = Scenario switch
                {
                    EditScenario.SetItemNearby => PointEditData<T>.InteriorIndex + (i % 2),
                    EditScenario.Append => expected.Count,
                    _ => random.Next(expected.Count),
                };

                _indices[i] = index;
                _values[i] = value;
                switch (_operation)
                {
                case PointEditOperation.SetItem:
                    expected[index] = value;
                    break;
                case PointEditOperation.Add:
                    expected.Add(value);
                    break;
                case PointEditOperation.Insert:
                    expected.Insert(index, value);
                    break;
                case PointEditOperation.RemoveAt:
                    expected.RemoveAt(index);
                    break;
                }
            }

            PointEditData<T>.Verify(ImmutableListPublishEach(), expected);
            PointEditData<T>.Verify(TreeListPublishEach(), expected);
            PointEditData<T>.Verify(ImmutableListBuilderBatch(), expected);
            PointEditData<T>.Verify(TreeListBuilderBatch(), expected);
            PointEditData<T>.Verify(_list, input);
            PointEditData<T>.Verify(_tree, input);
        }

        [BenchmarkCategory("PublishEach")]
        [Benchmark(Baseline = true, OperationsPerInvoke = EditCount)]
        public ImmutableList<T> ImmutableListPublishEach()
        {
            ImmutableList<T> list = _list;
            switch (_operation)
            {
            case PointEditOperation.SetItem:
                for (int i = 0; i < EditCount; i++)
                    list = list.SetItem(_indices[i], _values[i]);

                break;
            case PointEditOperation.Add:
                foreach (T value in _values)
                    list = list.Add(value);

                break;
            case PointEditOperation.Insert:
                for (int i = 0; i < EditCount; i++)
                    list = list.Insert(_indices[i], _values[i]);

                break;
            case PointEditOperation.RemoveAt:
                foreach (int index in _indices)
                    list = list.RemoveAt(index);

                break;
            }

            return list;
        }

        [BenchmarkCategory("PublishEach")]
        [Benchmark(OperationsPerInvoke = EditCount)]
        public ImmutableTreeList<T> TreeListPublishEach()
        {
            ImmutableTreeList<T> list = _tree;
            switch (_operation)
            {
            case PointEditOperation.SetItem:
                for (int i = 0; i < EditCount; i++)
                    list = list.SetItem(_indices[i], _values[i]);

                break;
            case PointEditOperation.Add:
                foreach (T value in _values)
                    list = list.Add(value);

                break;
            case PointEditOperation.Insert:
                for (int i = 0; i < EditCount; i++)
                    list = list.Insert(_indices[i], _values[i]);

                break;
            case PointEditOperation.RemoveAt:
                foreach (int index in _indices)
                    list = list.RemoveAt(index);

                break;
            }

            return list;
        }

        [BenchmarkCategory("BuilderBatch")]
        [Benchmark(Baseline = true, OperationsPerInvoke = EditCount)]
        public ImmutableList<T> ImmutableListBuilderBatch()
        {
            var builder = _list.ToBuilder();
            switch (_operation)
            {
            case PointEditOperation.SetItem:
                for (int i = 0; i < EditCount; i++)
                    builder[_indices[i]] = _values[i];

                break;
            case PointEditOperation.Add:
                foreach (T value in _values)
                    builder.Add(value);

                break;
            case PointEditOperation.Insert:
                for (int i = 0; i < EditCount; i++)
                    builder.Insert(_indices[i], _values[i]);

                break;
            case PointEditOperation.RemoveAt:
                foreach (int index in _indices)
                    builder.RemoveAt(index);

                break;
            }

            return builder.ToImmutable();
        }

        [BenchmarkCategory("BuilderBatch")]
        [Benchmark(OperationsPerInvoke = EditCount)]
        public ImmutableTreeList<T> TreeListBuilderBatch()
        {
            var builder = _tree.ToBuilder();
            switch (_operation)
            {
            case PointEditOperation.SetItem:
                for (int i = 0; i < EditCount; i++)
                    builder[_indices[i]] = _values[i];

                break;
            case PointEditOperation.Add:
                foreach (T value in _values)
                    builder.Add(value);

                break;
            case PointEditOperation.Insert:
                for (int i = 0; i < EditCount; i++)
                    builder.Insert(_indices[i], _values[i]);

                break;
            case PointEditOperation.RemoveAt:
                foreach (int index in _indices)
                    builder.RemoveAt(index);

                break;
            }

            return builder.ToImmutable();
        }
    }
}
