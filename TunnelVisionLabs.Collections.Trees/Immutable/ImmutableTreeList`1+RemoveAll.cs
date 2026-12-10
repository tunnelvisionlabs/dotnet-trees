// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>Traverses consecutive leaves, retaining their parent for sibling lookups.</summary>
        private struct LeafCursor
        {
            private IndexNode? _parent;
            private short _slot;

            /// <summary>Locates the starting leaf or advances to its successor.</summary>
            /// <param name="root">The current root. Reset the cursor after a builder edit.</param>
            /// <param name="index">The initial item index, then the first index after each visited leaf.</param>
            /// <param name="offset">The offset of the item within the returned leaf.</param>
            /// <returns>The leaf containing the item.</returns>
            internal LeafNode Next(Node root, int index, out int offset)
            {
                if (_parent?.NextLeaf(ref _slot) is LeafNode sibling)
                {
                    offset = 0;
                    return sibling;
                }

                if (root is IndexNode page)
                {
                    LeafNode leaf = page.LocateLeaf(index, out offset, out _parent, out int slot);
                    _slot = (short)slot;
                    return leaf;
                }

                offset = index;
                return (LeafNode)root;
            }
        }

        private abstract partial class Node
        {
            private static Node RemoveAllFrozen(Node root, Predicate<T> match)
            {
                // Keep sharing subtrees while there are fewer runs than full pages of
                // leaves. Limit stack storage to 512 bytes, even for very large lists.
                int runLimit = Math.Max(8, root.Count / (LeafNode.Capacity * LeafNode.Capacity));
                Span<TreeSpan> runs = stackalloc TreeSpan[Math.Min(64, runLimit)];
                return RemoveRuns(root, match, runs, runLimit);
            }

            private static Node RemoveRuns(Node root, Predicate<T> match, Span<TreeSpan> runs, int runLimit)
            {
                int runCount = 0;
                int start = -1;
                int index = 0;
                LeafCursor cursor = default;
                while (index < root.Count)
                {
                    LeafNode leaf = cursor.Next(root, index, out int offset);
                    int leafStart = index - offset;
                    int end = leaf.Count;
                    while (offset < end)
                    {
                        if (start < 0)
                        {
                            while (offset < end && !match(leaf.GetItemReference(offset)))
                                offset++;
                            if (offset == end)
                                break;

                            start = leafStart + offset++;
                        }

                        while (offset < end && match(leaf.GetItemReference(offset)))
                            offset++;
                        if (offset == end)
                            break;

                        int survivor = leafStart + offset++;
                        if (runCount == runs.Length)
                        {
                            if (runCount == runLimit)
                                return PackSurvivors(root, runs, start, survivor, match);

                            var expanded = new TreeSpan[Math.Min(runCount * 2, runLimit)];
                            runs.CopyTo(expanded);
                            runs = expanded;
                        }

                        runs[runCount++] = TreeSpan.FromBounds(start, survivor);
                        start = -1;
                    }

                    index = leafStart + end;
                }

                if (start >= 0)
                    root = RemoveRange(root, start, root.Count - start);

                // Remove from right to left so indices remain relative to the original tree.
                for (int i = runCount - 1; i >= 0; i--)
                    root = RemoveRange(root, runs[i].Start, runs[i].Count);

                return root;
            }

            private static Node PackSurvivors(Node root, ReadOnlySpan<TreeSpan> removed, int lastRunStart, int firstSurvivor, Predicate<T> match)
            {
                // Copy the survivors already visited. Resume the predicate after the item
                // that ended the last run so every original item is tested exactly once.
                LeafNode.PackedLeaves survivors = default;
                int index = 0;
                foreach (TreeSpan run in removed)
                {
                    AppendSurvivors(ref survivors, root, index, run.Start, null);
                    index = run.EndExclusive;
                }

                AppendSurvivors(ref survivors, root, index, lastRunStart, null);
                AppendSurvivors(ref survivors, root, firstSurvivor, firstSurvivor + 1, null);
                AppendSurvivors(ref survivors, root, firstSurvivor + 1, root.Count, match);
                return survivors.Build();
            }

            private static void AppendSurvivors(ref LeafNode.PackedLeaves survivors, Node root, int index, int end, Predicate<T>? match)
            {
                LeafCursor cursor = default;
                while (index < end)
                {
                    LeafNode leaf = cursor.Next(root, index, out int offset);
                    int count = Math.Min(end - index, leaf.Count - offset);
                    index += count;
                    for (int i = offset; i < offset + count; i++)
                    {
                        ref readonly T item = ref leaf.GetItemReference(i);
                        if (match == null || !match(item))
                            survivors.Add(item);
                    }
                }
            }
        }
    }
}
