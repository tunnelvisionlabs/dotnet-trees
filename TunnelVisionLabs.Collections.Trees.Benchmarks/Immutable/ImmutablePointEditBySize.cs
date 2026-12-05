// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using BenchmarkDotNet.Engines;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Measures how the average cost of a single immutable edit changes with list length.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Each point compares a packed tree, a tree shaped by previous random edits, and
    /// <see cref="ImmutableList{T}"/>. The packed tree fills every leaf and index node except
    /// possibly the rightmost node at each level. Setup builds the edited tree with one random
    /// insertion and removal pair per starting item, keeping the count constant. All three lists
    /// contain integer zeros. Each operation selects its position by index or appends, and each
    /// replacement writes a different value. The input holds the contents constant while the
    /// tree shape changes.
    /// </para>
    /// <para>
    /// For a random edit, all inputs have the nominal count. Setup shuffles every legal index
    /// once, and successive timed batches continue through that order, wrapping at the end.
    /// Each complete pass therefore gives every index the same weight. Timing can start or end
    /// partway through a pass. This measures one edited shape at each size. The average may
    /// vary with the edit history. Random insertion includes the slot after the last element.
    /// <see cref="EditScenario.InsertLast"/> inserts before the last element, exercising
    /// insertion within the tail leaf. <see cref="EditScenario.Add"/> appends after the last element.
    /// </para>
    /// <para>
    /// For a fixed position, the same index in two trees of similar lengths can take different
    /// paths. An append, for example, may use a free slot, start a new leaf, or also split an
    /// index node. The benchmark covers consecutive lengths around the nominal count. It starts
    /// half a window below that count. With eight entries per node, 512 consecutive lengths
    /// cover complete cycles of the packed append boundaries that recur every 8, 64, and
    /// 512 elements. The window shrinks for smaller lists. Its width is a power of two so a
    /// timed batch repeats each length equally often. This corresponds to one edit at each
    /// length in a list that grows or shrinks one item at a time. Replacement uses the same
    /// weights to describe the cost when those input lengths are equally common.
    /// </para>
    /// <para>
    /// The fixed-position cases use four independently seeded edit histories at every length.
    /// Within each history, the packed and reference lists start with range construction and
    /// grow by appending. The edited list grows by inserting at a random position so that growing
    /// the fixture does not itself repack the tail. Every pair of length and history contributes
    /// equally to the reported average. For example, a packed append that splits at only one of
    /// 512 lengths contributes one edit out of 512. Splits and merges whose frequencies depend on
    /// longer ranges can be more or less common elsewhere. Each point is a local average of
    /// these inputs. The timing error describes how consistently the same inputs were measured.
    /// </para>
    /// <para>
    /// Every timed edit starts from a prepared immutable list. Its result is consumed and the
    /// next edit has its own input. BenchmarkDotNet divides the batch time and managed allocations
    /// by the number of edits. The time includes the shared loop, input lookup, and result
    /// consumption. Setup and the earlier edits used to construct the inputs are outside the
    /// measurement. The JSON report records the nominal count, scenario, implementation, time,
    /// and managed bytes per edit for plotting.
    /// </para>
    /// </remarks>
    /// <seealso cref="ImmutablePointEdit{T}"/>
    [JsonExporterAttribute.Brief]
    public class ImmutablePointEditBySize
    {
        private const int SizeWindowLimit = 512;
        private const int EditHistories = 4;
        private const int EditsPerInvoke = SizeWindowLimit * EditHistories;
        private const int Replacement = -1;

        private readonly Consumer _consumer = new Consumer();
        private readonly ImmutableTreeList<int>[] _packedInputs = new ImmutableTreeList<int>[EditsPerInvoke];
        private readonly ImmutableTreeList<int>[] _editedInputs = new ImmutableTreeList<int>[EditsPerInvoke];
        private readonly ImmutableList<int>[] _referenceInputs = new ImmutableList<int>[EditsPerInvoke];
        private int[] _indices = Array.Empty<int>();
        private PointEditOperation _operation;
        private int _indexPeriod = 1;
        private int _nextIndex;

        /// <summary>
        /// Identifies the operation and how its index is selected.
        /// </summary>
        public enum EditScenario
        {
            /// <summary>Replaces an item at a randomly ordered index.</summary>
            SetItemRandom,

            /// <summary>Replaces the first item.</summary>
            SetItemFirst,

            /// <summary>Replaces the last item.</summary>
            SetItemLast,

            /// <summary>Inserts an item at a randomly ordered index.</summary>
            InsertRandom,

            /// <summary>Inserts an item before the first item.</summary>
            InsertFirst,

            /// <summary>Inserts an item before the last item.</summary>
            InsertLast,

            /// <summary>Appends an item after the last item.</summary>
            Add,

            /// <summary>Removes an item at a randomly ordered index.</summary>
            RemoveAtRandom,

            /// <summary>Removes the first item.</summary>
            RemoveAtFirst,

            /// <summary>Removes the last item.</summary>
            RemoveAtLast,
        }

        /// <summary>
        /// Gets or sets the operation and index selection used for this case.
        /// </summary>
        /// <value>The operation and the policy for choosing its index.</value>
        [ParamsAllValues]
        public EditScenario Scenario
        {
            get;
            set;
        }

        /// <summary>
        /// Gets or sets the exact length for random edits or the center of the length window for fixed positions.
        /// </summary>
        /// <value>The positive number of elements at the plotted point.</value>
        /// <remarks>
        /// Powers of eight expose changes in tree depth. Intermediate sizes show how costs change
        /// as trees fill between those boundaries.
        /// </remarks>
        [Params(8, 32, 64, 256, 512, 2_048, 4_096, 16_384, 32_768, 131_072)]
        public int NominalCount
        {
            get;
            set;
        }

        /// <summary>
        /// Prepares the source lists and index order shared by the three implementations.
        /// </summary>
        [GlobalSetup]
        public void SetUp()
        {
            if (NominalCount <= 0)
                throw new InvalidOperationException("The size sweep requires a positive nominal count.");

            PointEditData<int>.ReportAssemblies();
            _operation = Scenario switch
            {
                EditScenario.SetItemRandom or EditScenario.SetItemFirst or EditScenario.SetItemLast => PointEditOperation.SetItem,
                EditScenario.InsertRandom or EditScenario.InsertFirst or EditScenario.InsertLast => PointEditOperation.Insert,
                EditScenario.Add => PointEditOperation.Add,
                _ => PointEditOperation.RemoveAt,
            };

            var random = new Random(NominalCount + 108);
            _nextIndex = 0;
            if (Scenario is EditScenario.SetItemRandom or EditScenario.InsertRandom or EditScenario.RemoveAtRandom)
                PrepareRandomIndices(random);
            else
                PrepareFixedIndices(random);
        }

        /// <summary>
        /// Applies the scheduled edits to the reference lists.
        /// </summary>
        [Benchmark(Baseline = true, OperationsPerInvoke = EditsPerInvoke)]
        public void EditImmutableList()
        {
            int start = NextIndexStart();
            switch (_operation)
            {
            case PointEditOperation.SetItem:
                for (int i = 0; i < _referenceInputs.Length; i++)
                    _consumer.Consume(_referenceInputs[i].SetItem(_indices[start + i], Replacement));

                break;
            case PointEditOperation.Insert:
                for (int i = 0; i < _referenceInputs.Length; i++)
                    _consumer.Consume(_referenceInputs[i].Insert(_indices[start + i], Replacement));

                break;
            case PointEditOperation.Add:
                foreach (var input in _referenceInputs)
                    _consumer.Consume(input.Add(Replacement));

                break;
            case PointEditOperation.RemoveAt:
                for (int i = 0; i < _referenceInputs.Length; i++)
                    _consumer.Consume(_referenceInputs[i].RemoveAt(_indices[start + i]));

                break;
            }
        }

        /// <summary>
        /// Applies the scheduled edits to the packed trees.
        /// </summary>
        [Benchmark(OperationsPerInvoke = EditsPerInvoke)]
        public void EditPackedTreeList() => EditTreeLists(_packedInputs);

        /// <summary>
        /// Applies the scheduled edits to the previously edited trees.
        /// </summary>
        [Benchmark(OperationsPerInvoke = EditsPerInvoke)]
        public void EditPreviouslyEditedTreeList() => EditTreeLists(_editedInputs);

        private static ImmutableTreeList<int> CreateEditedTree(ImmutableTreeList<int> packed, Random random)
        {
            var builder = packed.ToBuilder();
            int count = builder.Count;
            for (int i = 0; i < count; i++)
            {
                builder.Insert(random.Next(count + 1), 0);
                builder.RemoveAt(random.Next(count + 1));
            }

            return builder.ToImmutable();
        }

        private static void Shuffle<T>(T[] items, Random random)
        {
            for (int i = items.Length - 1; i > 0; i--)
            {
                int other = random.Next(i + 1);
                (items[i], items[other]) = (items[other], items[i]);
            }
        }

        private void PrepareRandomIndices(Random random)
        {
            var values = new int[NominalCount];
            var packed = ImmutableTreeList.CreateRange(values);
            var reference = ImmutableList.CreateRange(values);
            var edited = CreateEditedTree(packed, random);
            for (int i = 0; i < EditsPerInvoke; i++)
            {
                _packedInputs[i] = packed;
                _editedInputs[i] = edited;
                _referenceInputs[i] = reference;
            }

            _indexPeriod = _operation == PointEditOperation.Insert ? NominalCount + 1 : NominalCount;
            int[] order = Enumerable.Range(0, _indexPeriod).ToArray();
            Shuffle(order, random);

            // Duplicate enough of the order to read a whole batch contiguously across the wrap.
            _indices = new int[_indexPeriod + EditsPerInvoke - 1];
            for (int i = 0; i < _indices.Length; i++)
                _indices[i] = order[i % order.Length];
        }

        private void PrepareFixedIndices(Random random)
        {
            int sizeCount = SizeWindowLimit;
            while (sizeCount > NominalCount)
                sizeCount /= 2;

            int firstCount = NominalCount - (sizeCount / 2);
            var values = new int[firstCount];
            var samples = new (ImmutableTreeList<int> packed, ImmutableTreeList<int> edited, ImmutableList<int> reference, int index)[sizeCount * EditHistories];
            bool useLast = Scenario is EditScenario.SetItemLast or EditScenario.InsertLast or EditScenario.RemoveAtLast;

            for (int history = 0; history < EditHistories; history++)
            {
                var edits = new Random(random.Next());
                var packed = ImmutableTreeList.CreateRange(values);
                var reference = ImmutableList.CreateRange(values);
                var edited = CreateEditedTree(ImmutableTreeList.CreateRange(values), edits);

                for (int offset = 0; offset < sizeCount; offset++)
                {
                    int index = useLast ? packed.Count - 1 : 0;
                    samples[(history * sizeCount) + offset] = (packed, edited, reference, index);
                    if (offset + 1 < sizeCount)
                    {
                        packed = packed.Add(0);
                        reference = reference.Add(0);
                        edited = edited.Insert(edits.Next(edited.Count + 1), 0);
                    }
                }
            }

            Shuffle(samples, random);
            _indexPeriod = 1;
            _indices = new int[EditsPerInvoke];
            for (int i = 0; i < EditsPerInvoke; i++)
            {
                var sample = samples[i % samples.Length];
                _packedInputs[i] = sample.packed;
                _editedInputs[i] = sample.edited;
                _referenceInputs[i] = sample.reference;
                _indices[i] = sample.index;
            }
        }

        private int NextIndexStart()
        {
            int start = _nextIndex;
            _nextIndex = (start + EditsPerInvoke) % _indexPeriod;
            return start;
        }

        private void EditTreeLists(ImmutableTreeList<int>[] inputs)
        {
            int start = NextIndexStart();
            switch (_operation)
            {
            case PointEditOperation.SetItem:
                for (int i = 0; i < inputs.Length; i++)
                    _consumer.Consume(inputs[i].SetItem(_indices[start + i], Replacement));

                break;
            case PointEditOperation.Insert:
                for (int i = 0; i < inputs.Length; i++)
                    _consumer.Consume(inputs[i].Insert(_indices[start + i], Replacement));

                break;
            case PointEditOperation.Add:
                foreach (var input in inputs)
                    _consumer.Consume(input.Add(Replacement));

                break;
            case PointEditOperation.RemoveAt:
                for (int i = 0; i < inputs.Length; i++)
                    _consumer.Consume(inputs[i].RemoveAt(_indices[start + i]));

                break;
            }
        }
    }
}
