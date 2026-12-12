// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Immutable;
    using System.Linq;
    using System.Runtime.InteropServices;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Measures predicate removal with different match patterns and node ownership.</summary>
    [JsonExporterAttribute.Brief]
    public class PredicateRemoval
    {
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;
        private Predicate<int> _match = value => false;
        private ImmutableTreeList<WideValue> _wideTree = ImmutableTreeList<WideValue>.Empty;
        private ImmutableList<WideValue> _wideList = ImmutableList<WideValue>.Empty;
        private Predicate<WideValue>? _wideMatch;
        private bool _writable;

        /// <summary>Gets or sets the match pattern and collection shape.</summary>
        /// <value>The removal case to measure.</value>
        [Params(
            "None",
            "Sparse",
            "NineSparse",
            "ClusteredPrefix",
            "DensePrefix65",
            "DensePrefix66",
            "SparseSurvivors",
            "KeepSeven",
            "KeepEight",
            "WideEvery63",
            "WideEvery64",
            "Run",
            "Alternating",
            "All",
            "Small",
            "TwoLeafFirst",
            "WritableSmall",
            "WritableNone",
            "WritableRun",
            "WritableAlternating",
            "EditedSparse")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Builds the matched collections and checks the survivor count.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            if (Scenario is "WideEvery63" or "WideEvery64")
            {
                SetUpWide();
                return;
            }

            int count = Scenario switch
            {
                "Small" => 7,
                "TwoLeafFirst" => 9,
                "WritableSmall" => 16,
                "ClusteredPrefix" => 4_096,
                "NineSparse" or "DensePrefix65" or "DensePrefix66" or "SparseSurvivors" or "KeepSeven" or "KeepEight" => 65_536,
                _ => 4_099,
            };
            int[] values = Enumerable.Range(0, count).ToArray();
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            if (Scenario == "EditedSparse")
            {
                for (int i = 0; i < 64; i++)
                {
                    int index = i * 13;
                    _tree = _tree.Insert(index, values[index]).RemoveAt(index + 1);
                    _list = _list.Insert(index, values[index]).RemoveAt(index + 1);
                }
            }

            _writable = Scenario.StartsWith("Writable", StringComparison.Ordinal);
            _match = Scenario switch
            {
                "Sparse" or "EditedSparse" => value => value == 63 || value == 2_051 || value == 4_096,
                "NineSparse" => value => value % 1_024 == 0 && value / 1_024 < 9,
                "ClusteredPrefix" => value => value < 130 && (value & 1) == 0,
                "DensePrefix65" => value => value < 65 * 32 && value % 32 < 31,
                "DensePrefix66" => value => value < 66 * 32 && value % 32 < 31,
                "SparseSurvivors" => value => (value & 63) != 63,
                "KeepSeven" => value => value % 64 < 57,
                "KeepEight" => value => value % 64 < 56,
                "TwoLeafFirst" => value => value == 0,
                "Run" or "WritableRun" => value => value >= 63 && value < 3_999,
                "Alternating" or "WritableAlternating" or "Small" or "WritableSmall" => value => (value & 1) == 0,
                "All" => value => true,
                _ => value => false,
            };
            if (_writable)
                values[0] = -1;

            var expected = values.Where(value => !_match(value));
            if (Tree() != expected.Count() || Reference() != expected.Count())
                throw new InvalidOperationException("Unexpected survivor count.");

            if (!_writable)
                JoinOperands.Verify(_tree.RemoveAll(_match), expected, nameof(Tree));
        }

        /// <summary>Removes matching items from the tree.</summary>
        /// <returns>The number of survivors.</returns>
        [Benchmark]
        public int Tree()
        {
            if (_wideMatch != null)
                return _wideTree.RemoveAll(_wideMatch).Count;

            if (!_writable)
                return _tree.RemoveAll(_match).Count;

            var builder = _tree.ToBuilder();
            builder[0] = -1;
            builder.RemoveAll(_match);
            return builder.Count;
        }

        /// <summary>Removes matching items from the reference.</summary>
        /// <returns>The number of survivors.</returns>
        [Benchmark(Baseline = true)]
        public int Reference()
        {
            if (_wideMatch != null)
                return _wideList.RemoveAll(_wideMatch).Count;

            if (!_writable)
                return _list.RemoveAll(_match).Count;

            var builder = _list.ToBuilder();
            builder[0] = -1;
            builder.RemoveAll(_match);
            return builder.Count;
        }

        private void SetUpWide()
        {
            var values = new WideValue[4_096];
            for (int i = 0; i < values.Length; i++)
                values[i].Tag = i;

            _wideTree = ImmutableTreeList.CreateRange(values);
            _wideList = ImmutableList.CreateRange(values);
            _wideMatch = Scenario == "WideEvery63" ? value => value.Tag % 63 == 0 : value => value.Tag % 64 == 0;

            int spacing = Scenario == "WideEvery63" ? 63 : 64;
            var expected = Enumerable.Range(0, values.Length).Where(i => i % spacing != 0);
            JoinOperands.Verify(_wideTree.RemoveAll(_wideMatch).Select(value => value.Tag), expected, nameof(Tree));
            JoinOperands.Verify(_wideList.RemoveAll(_wideMatch).Select(value => value.Tag), expected, nameof(Reference));
        }

        [StructLayout(LayoutKind.Sequential, Size = 4 * 1_024)]
        private struct WideValue
        {
            internal int Tag;
        }
    }
}
