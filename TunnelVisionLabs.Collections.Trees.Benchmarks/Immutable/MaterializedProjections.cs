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

    /// <summary>Measures completed filtered lists and lists converted to other element types.</summary>
    [JsonExporterAttribute.Brief]
    public class MaterializedProjections
    {
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;
        private ImmutableTreeList<int>.Builder _treeBuilder = null!;
        private ImmutableList<int>.Builder _listBuilder = null!;
        private Predicate<int> _match = value => true;

        /// <summary>Gets or sets the filter or conversion workload.</summary>
        /// <value>The projection workload to measure.</value>
        [Params(
            "FilterNone",
            "FilterAll",
            "FilterClustered",
            "FilterScattered",
            "BuilderFilterAfterEdit",
            "ConvertSmall",
            "ConvertString",
            "ConvertWide",
            "BuilderConvertPublished",
            "BuilderConvertAfterEdit")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>Builds comparable inputs and records callback order on a small list.</summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            const int largeCount = 4_099;
            int[] values = Enumerable.Range(0, Scenario == "ConvertSmall" ? 8 : largeCount).ToArray();
            _tree = ImmutableTreeList.CreateRange(values);
            _list = ImmutableList.CreateRange(values);
            _treeBuilder = _tree.ToBuilder();
            _listBuilder = _list.ToBuilder();
            _match = Scenario switch
            {
                "FilterNone" => value => value < 0,
                "FilterClustered" => value => value < (largeCount + 3) / 4,
                "FilterScattered" or "BuilderFilterAfterEdit" => value => (value & 3) == 0,
                _ => value => value >= 0,
            };

            if (Tree() != Reference())
                throw new InvalidOperationException("Unexpected projection length.");

            var smallTree = ImmutableTreeList.CreateRange(Enumerable.Range(0, 13));
            var smallList = ImmutableList.CreateRange(Enumerable.Range(0, 13));
            var seen = new List<int>();
            smallTree.FindAll(RecordFilter);
            Console.WriteLine($"FindAll tree callback order {string.Join(",", seen)}");
            seen.Clear();
            smallList.FindAll(RecordFilter);
            Console.WriteLine($"FindAll reference callback order {string.Join(",", seen)}");
            seen.Clear();
            smallTree.ConvertAll(RecordConverter);
            Console.WriteLine($"ConvertAll tree callback order {string.Join(",", seen)}");
            seen.Clear();
            smallList.ConvertAll(RecordConverter);
            Console.WriteLine($"ConvertAll reference callback order {string.Join(",", seen)}");

            bool RecordFilter(int value)
            {
                seen.Add(value);
                return false;
            }

            int RecordConverter(int value)
            {
                seen.Add(value);
                return value;
            }
        }

        /// <summary>Materializes a result from the tree collection.</summary>
        /// <returns>The length of the completed result.</returns>
        [Benchmark]
        public int Tree() => Scenario switch
        {
            "BuilderFilterAfterEdit" => FilterEditedTree(),
            "ConvertSmall" => _tree.ConvertAll(value => value + 1).Count,
            "ConvertString" => _tree.ConvertAll(value => (value & 1) == 0 ? "even" : "odd").Count,
            "ConvertWide" => _tree.ConvertAll(value => ((long)value, value + 1L, value + 2L, value + 3L)).Count,
            "BuilderConvertPublished" => _treeBuilder.ConvertAll(value => value + 1).Count,
            "BuilderConvertAfterEdit" => ConvertEditedTree(),
            _ => _tree.FindAll(_match).Count,
        };

        /// <summary>Materializes a result from the reference collection.</summary>
        /// <returns>The length of the completed result.</returns>
        [Benchmark(Baseline = true)]
        public int Reference() => Scenario switch
        {
            "BuilderFilterAfterEdit" => FilterEditedReference(),
            "ConvertSmall" => _list.ConvertAll(value => value + 1).Count,
            "ConvertString" => _list.ConvertAll(value => (value & 1) == 0 ? "even" : "odd").Count,
            "ConvertWide" => _list.ConvertAll(value => ((long)value, value + 1L, value + 2L, value + 3L)).Count,
            "BuilderConvertPublished" => _listBuilder.ConvertAll(value => value + 1).Count,
            "BuilderConvertAfterEdit" => ConvertEditedReference(),
            _ => _list.FindAll(_match).Count,
        };

        private int FilterEditedTree()
        {
            var builder = _tree.ToBuilder();
            builder[0] = -1;
            return builder.FindAll(_match).Count;
        }

        private int FilterEditedReference()
        {
            var builder = _list.ToBuilder();
            builder[0] = -1;
            return builder.FindAll(_match).Count;
        }

        private int ConvertEditedTree()
        {
            var builder = _tree.ToBuilder();
            builder[0] = -1;
            return builder.ConvertAll(value => value + 1).Count;
        }

        private int ConvertEditedReference()
        {
            var builder = _list.ToBuilder();
            builder[0] = -1;
            return builder.ConvertAll(value => value + 1).Count;
        }
    }
}
