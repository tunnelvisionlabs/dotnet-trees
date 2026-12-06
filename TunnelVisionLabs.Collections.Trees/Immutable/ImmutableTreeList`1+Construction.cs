// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;

    public partial class ImmutableTreeList<T>
    {
        private sealed partial class LeafNode
        {
            internal static Node ReadPacked(IEnumerable<T> source)
            {
                if (source is T[] array)
                    return ReadPackedArray(array);

                using IEnumerator<T> enumerator = source.GetEnumerator();
                if (!enumerator.MoveNext())
                    return Empty;

                var leaf = new LeafNode();
                List<Node>? completeLeaves = null;
                do
                {
                    if (leaf._count == leaf._data.Length)
                    {
                        (completeLeaves ??= new List<Node>()).Add(leaf);
                        leaf = new LeafNode();
                    }

                    leaf._data[leaf._count++] = enumerator.Current;
                }
                while (enumerator.MoveNext());

                if (completeLeaves == null)
                    return leaf;

                completeLeaves.Add(leaf);
                return IndexNode.Pack(completeLeaves);
            }

            private static Node ReadPackedArray(T[] array)
            {
                if (array.Length == 0)
                    return Empty;

                var first = new LeafNode();
                int capacity = first._data.Length;
                first.AppendArray(array, 0, Math.Min(capacity, array.Length));
                if (array.Length <= capacity)
                    return first;

                var leaves = new List<Node>(1 + ((array.Length - 1) / capacity)) { first };
                int index = capacity;
                while (index < array.Length)
                {
                    var leaf = new LeafNode();
                    int count = Math.Min(capacity, array.Length - index);
                    leaf.AppendArray(array, index, count);
                    leaves.Add(leaf);
                    index += count;
                }

                return IndexNode.Pack(leaves);
            }

            private void AppendArray(T[] array, int start, int count)
            {
#if NET8_0_OR_GREATER
                ReadOnlySpan<T> source = new ReadOnlySpan<T>(array, start, count);
                Span<T> destination = _data;
                source.CopyTo(destination.Slice(_count, count));
#else
                for (int i = 0; i < count; i++)
                    _data[_count + i] = array[start + i];
#endif
                _count += count;
            }

            private ImmutableTreeList<Node>.Node AppendRange(IEnumerable<T> source)
            {
                LeafNode leaf = AsMutable();
                ImmutableTreeList<Node>.Node leaves = ImmutableTreeList<Node>.Node.Add(ImmutableTreeList<Node>.Node.Empty, leaf);
                int capacity = leaf._data.Length;
                if (source is T[] array)
                {
                    int start = 0;
                    while (start < array.Length)
                    {
                        if (leaf._count == capacity)
                        {
                            leaf = new LeafNode();
                            leaves = ImmutableTreeList<Node>.Node.Add(leaves, leaf);
                        }

                        int count = Math.Min(capacity - leaf._count, array.Length - start);
                        leaf.AppendArray(array, start, count);
                        start += count;
                    }
                }
                else
                {
                    foreach (T value in source)
                    {
                        if (leaf._count == capacity)
                        {
                            leaf = new LeafNode();
                            leaves = ImmutableTreeList<Node>.Node.Add(leaves, leaf);
                        }

                        leaf._data[leaf._count++] = value;
                    }
                }

                return leaves;
            }
        }

        private sealed partial class IndexNode
        {
            internal static Node Pack(List<Node> level)
            {
                int capacity = default(FixedArray8<Node>).Length;
                while (level.Count > 1)
                {
                    int write = 0;
                    int read = 0;
                    while (read < level.Count)
                    {
                        var parent = new IndexNode();
                        int count = Math.Min(capacity, level.Count - read);
                        for (int i = 0; i < count; i++)
                            parent.AppendChild(level[read++]);

                        level[write++] = parent;
                    }

                    level.RemoveRange(write, level.Count - write);
                }

                return level[0];
            }
        }
    }
}
