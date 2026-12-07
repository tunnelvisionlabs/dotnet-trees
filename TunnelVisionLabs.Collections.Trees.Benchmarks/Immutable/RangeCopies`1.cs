// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Measures whole-list and ranged copies into preallocated arrays.</summary>
    /// <typeparam name="T">The element type of both collections and the destination.</typeparam>
    [GenericTypeArguments(typeof(int))]
    [GenericTypeArguments(typeof(string))]
    [GenericTypeArguments(typeof(ValueTuple<long, long, long, long>))]
    [JsonExporterAttribute.Brief]
    public class RangeCopies<T>
    {
        private ImmutableTreeList<T> _tree = ImmutableTreeList<T>.Empty;
        private ImmutableList<T> _list = ImmutableList<T>.Empty;
        private ImmutableTreeList<T>.Builder _treeBuilder = null!;
        private ImmutableList<T>.Builder _listBuilder = null!;
        private T[] _destination = Array.Empty<T>();
        private int _start;
        private int _count;

        /// <summary>Gets or sets the range and collection entry point.</summary>
        /// <value>The scenario to measure.</value>
        [Params("ShortUnaligned", "AlignedBuilder", "WholePacked", "LongEditedBuilder", "NonGeneric")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Creates identical inputs and verifies the output of each operation.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<T>.ReportAssemblies();
            T[] values = PointEditData<T>.CreateValues(4_099);
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            if (Scenario == "LongEditedBuilder")
            {
                T replacement = PointEditData<T>.CreateValue(-1);
                for (int i = 0; i < 128; i++)
                {
                    int position = (29 * i) % values.Length;
                    _tree = _tree.Insert(position, replacement).RemoveAt(position + 1);
                    _list = _list.Insert(position, replacement).RemoveAt(position + 1);
                    values[position] = replacement;
                }
            }

            _treeBuilder = _tree.ToBuilder();
            _listBuilder = _list.ToBuilder();
            (_start, _count) = Scenario switch
            {
                "ShortUnaligned" => (7, 4),
                "AlignedBuilder" => (64, 8),
                "LongEditedBuilder" => (3, values.Length - 20),
                _ => (0, values.Length),
            };
            _destination = new T[_count + 4];
            var expected = values.Skip(_start).Take(_count).ToArray();
            Tree();
            JoinOperands.Verify(_destination.Skip(2).Take(_count), expected, nameof(Tree));
            Array.Clear(_destination, 0, _destination.Length);
            Reference();
            JoinOperands.Verify(_destination.Skip(2).Take(_count), expected, nameof(Reference));
        }

        /// <summary>Copies the selected range from the tree.</summary>
        [Benchmark]
        public void Tree()
        {
            switch (Scenario)
            {
            case "AlignedBuilder":
            case "LongEditedBuilder":
                _treeBuilder.CopyTo(_start, _destination, 2, _count);
                break;
            case "NonGeneric":
                ((ICollection)_tree).CopyTo(_destination, 2);
                break;
            default:
                _tree.CopyTo(_start, _destination, 2, _count);
                break;
            }
        }

        /// <summary>Copies the selected range from the reference.</summary>
        [Benchmark(Baseline = true)]
        public void Reference()
        {
            switch (Scenario)
            {
            case "AlignedBuilder":
            case "LongEditedBuilder":
                _listBuilder.CopyTo(_start, _destination, 2, _count);
                break;
            case "NonGeneric":
                ((ICollection)_list).CopyTo(_destination, 2);
                break;
            default:
                _list.CopyTo(_start, _destination, 2, _count);
                break;
            }
        }
    }
}
