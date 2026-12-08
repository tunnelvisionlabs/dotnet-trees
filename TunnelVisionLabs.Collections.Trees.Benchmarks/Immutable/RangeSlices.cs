// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>
    /// Compares dropping and retaining contiguous ranges on multilevel trees.
    /// </summary>
    [JsonExporterAttribute.Brief]
    public class RangeSlices
    {
        private const int Count = 4_099;
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;
        private ImmutableTreeList<int>.Builder _treeBuilder = null!;
        private ImmutableList<int>.Builder _listBuilder = null!;
        private int _start;
        private int _length;

        /// <summary>
        /// Identifies the range and the operation applied to it.
        /// </summary>
        public enum RangeCase
        {
            /// <summary>Drops the first eight items.</summary>
            DropPrefix,

            /// <summary>Drops most of the list between two partial leaves.</summary>
            DropMiddle,

            /// <summary>Drops two adjacent items from the interior.</summary>
            DropMiddleTwo,

            /// <summary>Drops eight adjacent items from the interior.</summary>
            DropMiddleEight,

            /// <summary>Drops the last eight items.</summary>
            DropSuffix,

            /// <summary>Retains most of the list starting at the first item.</summary>
            TakePrefix,

            /// <summary>Retains a small interior range crossing a leaf boundary.</summary>
            TakeMiddle,

            /// <summary>Retains most of the list ending at the last item.</summary>
            TakeSuffix,

            /// <summary>Takes an interior slice from a published builder.</summary>
            PublishedBuilder,

            /// <summary>Edits a fresh builder and takes an interior slice.</summary>
            EditedBuilder,
        }

        /// <summary>Gets or sets the operation and range.</summary>
        /// <value>The range case to measure.</value>
        [ParamsAllValues]
        public RangeCase Scenario { get; set; }

        /// <summary>Gets or sets a value indicating whether the inputs have prior edits.</summary>
        /// <value>Whether the operands were edited after construction.</value>
        [Params(false, true)]
        public bool Edited { get; set; }

        /// <summary>Prepares matched inputs and checks the measured output.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            int[] values = Enumerable.Range(0, Count).ToArray();
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            if (Edited)
            {
                for (int i = 0; i < 128; i++)
                {
                    int position = (i * 29) % Count;
                    _tree = _tree.Insert(position, -1).RemoveAt(position + 1);
                    _list = _list.Insert(position, -1).RemoveAt(position + 1);
                    values[position] = -1;
                }
            }

            (_start, _length) = Scenario switch
            {
                RangeCase.DropPrefix => (0, 8),
                RangeCase.DropMiddle => (13, Count - 31),
                RangeCase.DropMiddleTwo => (2_100, 2),
                RangeCase.DropMiddleEight => (2_100, 8),
                RangeCase.DropSuffix => (Count - 8, 8),
                RangeCase.TakePrefix => (0, Count - 25),
                RangeCase.TakeSuffix => (25, Count - 25),
                _ => (2_045, 8),
            };

            _treeBuilder = _tree.ToBuilder();
            _listBuilder = _list.ToBuilder();
            var expected = Scenario <= RangeCase.DropSuffix
                ? values.Take(_start).Concat(values.Skip(_start + _length))
                : values.Skip(_start).Take(_length);
            JoinOperands.Verify(Tree(), expected, nameof(Tree));
            JoinOperands.Verify(Reference(), expected, nameof(Reference));
        }

        /// <summary>Applies the scenario to the tree list.</summary>
        /// <returns>The resulting list.</returns>
        [Benchmark]
        public ImmutableTreeList<int> Tree()
        {
            switch (Scenario)
            {
            case RangeCase.DropPrefix:
            case RangeCase.DropMiddle:
            case RangeCase.DropMiddleTwo:
            case RangeCase.DropMiddleEight:
            case RangeCase.DropSuffix:
                return _tree.RemoveRange(_start, _length);
            case RangeCase.PublishedBuilder:
                return _treeBuilder.GetRange(_start, _length);
            case RangeCase.EditedBuilder:
                var builder = _tree.ToBuilder();
                builder[0] = -2;
                return builder.GetRange(_start, _length);
            default:
                return _tree.GetRange(_start, _length);
            }
        }

        /// <summary>Applies the scenario to the reference list.</summary>
        /// <returns>The resulting list.</returns>
        [Benchmark(Baseline = true)]
        public ImmutableList<int> Reference()
        {
            switch (Scenario)
            {
            case RangeCase.DropPrefix:
            case RangeCase.DropMiddle:
            case RangeCase.DropMiddleTwo:
            case RangeCase.DropMiddleEight:
            case RangeCase.DropSuffix:
                return _list.RemoveRange(_start, _length);
            case RangeCase.PublishedBuilder:
                return _listBuilder.GetRange(_start, _length);
            case RangeCase.EditedBuilder:
                var builder = _list.ToBuilder();
                builder[0] = -2;
                return builder.GetRange(_start, _length);
            default:
                return _list.GetRange(_start, _length);
            }
        }
    }
}
