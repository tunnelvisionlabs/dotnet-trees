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

    /// <summary>
    /// Measures creating lists and inserting ranges from arrays, lists, and iterators.
    /// </summary>
    /// <remarks>
    /// Scenario names identify the operation, source, and number of inserted items. Append starts
    /// with a packed destination. Interior insertion starts with an edited destination. Builder
    /// cases include builder creation and publication of the new snapshot.
    /// </remarks>
    [JsonExporterAttribute.Brief]
    public class SequenceRanges
    {
        private IEnumerable<int> _source = Array.Empty<int>();
        private ImmutableTreeList<int> _tree = ImmutableTreeList<int>.Empty;
        private ImmutableList<int> _list = ImmutableList<int>.Empty;
        private int _index;
        private string _operation = string.Empty;

        /// <summary>
        /// Gets or sets the operation, source shape, and batch size.
        /// </summary>
        /// <value>The hyphen-separated scenario name.</value>
        [Params(
            "Create-Array-4",
            "Create-List-13",
            "Create-Iterator-13",
            "Create-Array-4096",
            "Create-List-4096",
            "Create-Iterator-4096",
            "Append-Array-4",
            "Append-List-13",
            "Append-Iterator-4096",
            "Append-Array-4096",
            "Insert-Array-13",
            "Insert-List-4096",
            "Insert-Iterator-4096",
            "BuilderAppend-List-4096",
            "BuilderInsert-Array-4096",
            "BuilderInsert-Iterator-13")]
        public string Scenario { get; set; } = string.Empty;

        /// <summary>
        /// Prepares identical inputs and verifies the timed operations.
        /// </summary>
        [GlobalSetup]
        public void SetUp()
        {
            PointEditData<int>.ReportAssemblies();
            string[] parts = Scenario.Split('-');
            _operation = parts[0];
            int count = int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
            int[] values = Enumerable.Range(-count, count).ToArray();
            _source = parts[1] switch
            {
                "Array" => values,
                "List" => new List<int>(values),
                _ => Enumerate(values),
            };

            int[] destination = _operation == "Create" ? Array.Empty<int>() : Enumerable.Range(0, 2051).ToArray();
            _tree = ImmutableTreeList.CreateRange(destination);
            _list = ImmutableList.CreateRange(destination);
            if (_operation.IndexOf("Insert", StringComparison.Ordinal) >= 0)
            {
                for (int i = 0; i < 64; i++)
                {
                    int position = 3 * i;
                    _tree = _tree.Insert(position, -1).RemoveAt(position + 1);
                    _list = _list.Insert(position, -1).RemoveAt(position + 1);
                    destination[position] = -1;
                }

                _index = destination.Length / 2;
            }
            else
            {
                _index = destination.Length;
            }

            int[] expected = destination.Take(_index).Concat(values).Concat(destination.Skip(_index)).ToArray();
            JoinOperands.Verify(Reference(), expected, nameof(Reference));
            JoinOperands.Verify(Tree(), expected, nameof(Tree));
        }

        /// <summary>Creates the result with the reference collection.</summary>
        /// <returns>The resulting list.</returns>
        [Benchmark(Baseline = true)]
        public ImmutableList<int> Reference()
        {
            switch (_operation)
            {
            case "Create":
                return ImmutableList.CreateRange(_source);
            case "Append":
                return _list.AddRange(_source);
            case "Insert":
                return _list.InsertRange(_index, _source);
            default:
                var builder = _list.ToBuilder();
                if (_operation == "BuilderAppend")
                    builder.AddRange(_source);
                else
                    builder.InsertRange(_index, _source);

                return builder.ToImmutable();
            }
        }

        /// <summary>Creates the result with the tree collection.</summary>
        /// <returns>The resulting list.</returns>
        [Benchmark]
        public ImmutableTreeList<int> Tree()
        {
            switch (_operation)
            {
            case "Create":
                return ImmutableTreeList.CreateRange(_source);
            case "Append":
                return _tree.AddRange(_source);
            case "Insert":
                return _tree.InsertRange(_index, _source);
            default:
                var builder = _tree.ToBuilder();
                if (_operation == "BuilderAppend")
                    builder.AddRange(_source);
                else
                    builder.InsertRange(_index, _source);

                return builder.ToImmutable();
            }
        }

        private static IEnumerable<int> Enumerate(int[] values)
        {
            foreach (int value in values)
                yield return value;
        }
    }
}
