// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Benchmarks.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Linq;
    using BenchmarkDotNet.Attributes;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    /// <summary>Compares value and predicate searches, including edit operations that search first.</summary>
    [JsonExporterAttribute.Brief]
    public class LinearSearch
    {
        private const int Count = 4_099;
        private const int Duplicate = -3;
        private const int Missing = int.MinValue;
        private readonly IEqualityComparer<int> _comparer = new IntComparer();
        private readonly Predicate<int> _firstMatch = value => value == 1;
        private readonly Predicate<int> _lateMatch = value => value == Count - 1;
        private readonly Predicate<int> _duplicate = value => value == Duplicate;
        private readonly Predicate<int> _missing = value => value == Missing;
        private readonly Predicate<int> _all = value => value != Missing;
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;
        private ImmutableTreeList<int>.Builder _treeBuilder = null!;
        private ImmutableList<int>.Builder _listBuilder = null!;

        /// <summary>Gets or sets the search operation and input case.</summary>
        /// <value>The case to measure.</value>
        [Params(
            "ContainsMiss",
            "IndexOfBounded",
            "LastIndexOfBounded",
            "LastIndexOfMiss",
            "FindFirst",
            "FindLate",
            "FindLastDuplicate",
            "FindIndexMiss",
            "FindLastIndexBounded",
            "ExistsLate",
            "TrueForAllMatch",
            "EditedBuilderFind",
            "BuilderFindIndexMiss",
            "BuilderFindLastIndexMiss",
            "BuilderFindLastIndexBounded",
            "BuilderIndexOfMiss",
            "BuilderIndexOfBounded",
            "BuilderLastIndexOfMiss",
            "RemoveLate",
            "ReplaceLate")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Builds matched lists and checks each search result.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            int[] values = Enumerable.Range(1, Count).ToArray();
            values[7] = Duplicate;
            values[8] = Duplicate;
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            if (Scenario.StartsWith("Builder", StringComparison.Ordinal))
            {
                // Add individually so the searches traverse writable nodes.
                _treeBuilder = ImmutableTreeList.CreateBuilder<int>();
                _listBuilder = ImmutableList.CreateBuilder<int>();
                foreach (int value in values)
                {
                    _treeBuilder.Add(value);
                    _listBuilder.Add(value);
                }

                _treeBuilder.RemoveAt(0);
                _listBuilder.RemoveAt(0);
            }

            if (Scenario == "EditedBuilderFind" || Scenario == "FindIndexMiss" || Scenario == "LastIndexOfMiss")
            {
                for (int i = 0; i < 128; i++)
                {
                    int position = 9 + (i * 13);
                    _tree = _tree.Insert(position, -4).RemoveAt(position + 1);
                    _list = _list.Insert(position, -4).RemoveAt(position + 1);
                }
            }

            if (Tree() != Reference())
                throw new InvalidOperationException("The search results differ.");
        }

        /// <summary>Runs the search or edit on the tree.</summary>
        /// <returns>The matching index, value, or observable edit result.</returns>
        [Benchmark]
        public int Tree() => Scenario switch
        {
            "ContainsMiss" => _tree.Contains(Missing) ? 1 : 0,
            "IndexOfBounded" => _tree.IndexOf(Duplicate, 5, 8, _comparer),
            "LastIndexOfBounded" => _tree.LastIndexOf(Duplicate, 14, 10, _comparer),
            "LastIndexOfMiss" => _tree.LastIndexOf(Missing, Count - 1, Count, null),
            "FindFirst" => _tree.Find(_firstMatch),
            "FindLate" => _tree.Find(_lateMatch),
            "FindLastDuplicate" => _tree.FindLast(_duplicate),
            "FindIndexMiss" => _tree.FindIndex(_missing),
            "FindLastIndexBounded" => _tree.FindLastIndex(14, 10, _duplicate),
            "ExistsLate" => _tree.Exists(_lateMatch) ? 1 : 0,
            "TrueForAllMatch" => _tree.TrueForAll(_all) ? 1 : 0,
            "EditedBuilderFind" => FindInEditedBuilder(),
            "BuilderFindIndexMiss" => _treeBuilder.FindIndex(_missing),
            "BuilderFindLastIndexMiss" => _treeBuilder.FindLastIndex(_missing),
            "BuilderFindLastIndexBounded" => _treeBuilder.FindLastIndex(14, 10, _duplicate),
            "BuilderIndexOfMiss" => _treeBuilder.IndexOf(Missing, 0, _treeBuilder.Count, _comparer),
            "BuilderIndexOfBounded" => _treeBuilder.IndexOf(Duplicate, 5, 8, _comparer),
            "BuilderLastIndexOfMiss" => _treeBuilder.LastIndexOf(Missing, _treeBuilder.Count - 1, _treeBuilder.Count, _comparer),
            "RemoveLate" => _tree.Remove(Count - 1).Count,
            _ => _tree.Replace(Count - 1, -2)[Count - 2],
        };

        /// <summary>Runs the search or edit on the reference.</summary>
        /// <returns>The matching index, value, or observable edit result.</returns>
        [Benchmark(Baseline = true)]
        public int Reference() => Scenario switch
        {
            "ContainsMiss" => _list.Contains(Missing) ? 1 : 0,
            "IndexOfBounded" => _list.IndexOf(Duplicate, 5, 8, _comparer),
            "LastIndexOfBounded" => _list.LastIndexOf(Duplicate, 14, 10, _comparer),
            "LastIndexOfMiss" => _list.LastIndexOf(Missing, Count - 1, Count, null),
            "FindFirst" => _list.Find(_firstMatch),
            "FindLate" => _list.Find(_lateMatch),
            "FindLastDuplicate" => _list.FindLast(_duplicate),
            "FindIndexMiss" => _list.FindIndex(_missing),
            "FindLastIndexBounded" => _list.FindLastIndex(14, 10, _duplicate),
            "ExistsLate" => _list.Exists(_lateMatch) ? 1 : 0,
            "TrueForAllMatch" => _list.TrueForAll(_all) ? 1 : 0,
            "EditedBuilderFind" => FindInEditedReferenceBuilder(),
            "BuilderFindIndexMiss" => _listBuilder.FindIndex(_missing),
            "BuilderFindLastIndexMiss" => _listBuilder.FindLastIndex(_missing),
            "BuilderFindLastIndexBounded" => _listBuilder.FindLastIndex(14, 10, _duplicate),
            "BuilderIndexOfMiss" => _listBuilder.IndexOf(Missing, 0, _listBuilder.Count, _comparer),
            "BuilderIndexOfBounded" => _listBuilder.IndexOf(Duplicate, 5, 8, _comparer),
            "BuilderLastIndexOfMiss" => _listBuilder.LastIndexOf(Missing, _listBuilder.Count - 1, _listBuilder.Count, _comparer),
            "RemoveLate" => _list.Remove(Count - 1).Count,
            _ => _list.Replace(Count - 1, -2)[Count - 2],
        };

        private int FindInEditedBuilder()
        {
            var builder = _tree.ToBuilder();
            builder[0] = -2;
            return builder.Find(_lateMatch);
        }

        private int FindInEditedReferenceBuilder()
        {
            var builder = _list.ToBuilder();
            builder[0] = -2;
            return builder.Find(_lateMatch);
        }

        private sealed class IntComparer : IEqualityComparer<int>
        {
            public bool Equals(int x, int y) => x == y;

            public int GetHashCode(int value) => value;
        }
    }
}
