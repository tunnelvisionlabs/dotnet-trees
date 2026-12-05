// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Compares the time and allocation to make one edit to an immutable list.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each invocation starts with the same snapshot and runs one edit. The multilevel fixtures
    /// start from 2,048 elements and adjust the input in setup to exercise specific leaf
    /// occupancies. The one-leaf fixtures start with eight elements.
    /// </para>
    /// <para>
    /// Replacement in a single leaf establishes the cost of copying and changing a leaf without
    /// copying ancestors. Replacement in packed and previously edited multilevel lists adds
    /// ancestor copying and exercises routing through both regular and irregular subtrees.
    /// </para>
    /// <para>
    /// Appending where the tail has room measures a common path for growing lists. A full tail
    /// exercises allocating a new leaf and propagating a split through full ancestors. Appending
    /// to a full one-leaf list also exercises the transition from a leaf root to an index root
    /// in a small list.
    /// </para>
    /// <para>
    /// Front insertion shifts entries at the start of packed nodes. The interior fixtures
    /// exercise shifting within a leaf with room and propagating a split from a full leaf.
    /// Removing the last element exercises the tail path. Interior removal exercises shifting and
    /// offset updates, including borrowing from a successor or merging with it when a leaf
    /// falls below its minimum occupancy.
    /// </para>
    /// <para>
    /// These cases expose work that other positions and list sizes share. A cheaper node copy
    /// helps each copied ancestor, and a cheaper shift or split helps whenever an edit reaches a
    /// node in that state. The frequency of each path depends on edit positions, list depth,
    /// and node occupancy.
    /// </para>
    /// <para>
    /// The generic point-edit suites compare <see cref="ImmutableTreeList{T}"/> with
    /// <see cref="ImmutableList{T}"/>. An integer exercises small value copies, a string exercises
    /// managed reference copies, and a tuple of four longs exercises 32-byte value copies.
    /// The report's <c>Mean</c> and <c>Allocated</c> columns show time and managed bytes per edit.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The type of element in the lists being edited.</typeparam>
    /// <seealso cref="PointEditBatch{T}"/>
    /// <seealso cref="BuilderSetItem{T}"/>
    /// <seealso cref="ImmutablePointEditBySize"/>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    public class ImmutablePointEdit<T>
    {
        private ImmutableTreeList<T> _tree = ImmutableTreeList<T>.Empty;
        private ImmutableList<T> _list = ImmutableList<T>.Empty;
        private T _value = default!;
        private PointEditOperation _operation;
        private int _index;

        public enum EditScenario
        {
            /// <summary>
            /// Replaces an item in a one-leaf list.
            /// </summary>
            SetItemSingleLeaf,

            /// <summary>
            /// Replaces an item in a packed multilevel list.
            /// </summary>
            SetItemPacked,

            /// <summary>
            /// Replaces an item after prior insertions and removals.
            /// </summary>
            SetItemEdited,

            /// <summary>
            /// Appends to a rightmost leaf with room.
            /// </summary>
            AppendPartialTail,

            /// <summary>
            /// Appends to a multilevel list whose rightmost leaf is full.
            /// </summary>
            AppendFullTail,

            /// <summary>
            /// Appends to a full one-leaf list.
            /// </summary>
            AppendGrowRoot,

            /// <summary>
            /// Inserts before the first element of a packed list.
            /// </summary>
            InsertFront,

            /// <summary>
            /// Inserts into an interior leaf with a free slot.
            /// </summary>
            InsertInteriorWithRoom,

            /// <summary>
            /// Inserts into a full interior leaf.
            /// </summary>
            InsertInteriorSplit,

            /// <summary>
            /// Removes the final element of a packed list.
            /// </summary>
            RemoveLast,

            /// <summary>
            /// Removes from a packed interior leaf.
            /// </summary>
            RemoveInterior,

            /// <summary>
            /// Removes from an interior leaf that borrows from its successor.
            /// </summary>
            RemoveInteriorRebalance,

            /// <summary>
            /// Removes from an interior leaf that merges with its successor.
            /// </summary>
            RemoveInteriorMerge,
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
            int count = Scenario switch
            {
                EditScenario.SetItemSingleLeaf or EditScenario.AppendGrowRoot => 8,
                EditScenario.AppendPartialTail => PointEditData<T>.MultilevelCount - 1,
                _ => PointEditData<T>.MultilevelCount,
            };

            T[] values = PointEditData<T>.CreateValues(count);
            var expected = new List<T>(values);
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);

            _index = Scenario switch
            {
                EditScenario.SetItemSingleLeaf => 3,
                EditScenario.InsertFront => 0,
                EditScenario.RemoveLast => count - 1,
                _ => PointEditData<T>.InteriorIndex,
            };
            _value = PointEditData<T>.CreateValue(-1);
            _operation = Scenario switch
            {
                EditScenario.SetItemSingleLeaf or EditScenario.SetItemPacked or EditScenario.SetItemEdited => PointEditOperation.SetItem,
                EditScenario.AppendPartialTail or EditScenario.AppendFullTail or EditScenario.AppendGrowRoot => PointEditOperation.Add,
                EditScenario.InsertFront or EditScenario.InsertInteriorWithRoom or EditScenario.InsertInteriorSplit => PointEditOperation.Insert,
                _ => PointEditOperation.RemoveAt,
            };

            switch (Scenario)
            {
            case EditScenario.SetItemEdited:
                var edits = new Random(108);
                for (int i = 0; i < 64; i++)
                {
                    int insert = edits.Next(count);
                    T value = PointEditData<T>.CreateValue(-2 - i);
                    expected.Insert(insert, value);
                    _tree = _tree.Insert(insert, value);
                    _list = _list.Insert(insert, value);
                    RemoveFromFixture(expected, edits.Next(count + 1), 1);
                }

                break;

            case EditScenario.InsertInteriorWithRoom:
                RemoveFromFixture(expected, _index, 1);
                break;

            case EditScenario.RemoveInteriorRebalance:
                RemoveFromFixture(expected, _index, 4);
                break;

            case EditScenario.RemoveInteriorMerge:
                RemoveFromFixture(expected, _index, 4);

                // The successor starts two positions past the removal index after shrinking the first leaf.
                RemoveFromFixture(expected, _index + 2, 4);
                break;
            }

            var input = expected.ToArray();
            switch (_operation)
            {
            case PointEditOperation.SetItem:
                expected[_index] = _value;
                break;
            case PointEditOperation.Add:
                expected.Add(_value);
                break;
            case PointEditOperation.Insert:
                expected.Insert(_index, _value);
                break;
            case PointEditOperation.RemoveAt:
                expected.RemoveAt(_index);
                break;
            }

            PointEditData<T>.Verify(EditImmutableList(), expected);
            PointEditData<T>.Verify(EditTreeList(), expected);
            PointEditData<T>.Verify(_list, input);
            PointEditData<T>.Verify(_tree, input);
        }

        [Benchmark(Baseline = true)]
        public ImmutableList<T> EditImmutableList()
        {
            return _operation switch
            {
                PointEditOperation.SetItem => _list.SetItem(_index, _value),
                PointEditOperation.Add => _list.Add(_value),
                PointEditOperation.Insert => _list.Insert(_index, _value),
                _ => _list.RemoveAt(_index),
            };
        }

        [Benchmark]
        public ImmutableTreeList<T> EditTreeList()
        {
            return _operation switch
            {
                PointEditOperation.SetItem => _tree.SetItem(_index, _value),
                PointEditOperation.Add => _tree.Add(_value),
                PointEditOperation.Insert => _tree.Insert(_index, _value),
                _ => _tree.RemoveAt(_index),
            };
        }

        private void RemoveFromFixture(List<T> expected, int index, int count)
        {
            for (int i = 0; i < count; i++)
            {
                expected.RemoveAt(index);
                _tree = _tree.RemoveAt(index);
                _list = _list.RemoveAt(index);
            }
        }
    }
}
