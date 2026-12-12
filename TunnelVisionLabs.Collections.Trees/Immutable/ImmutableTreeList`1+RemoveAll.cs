// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Runtime.CompilerServices;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>Gets a value indicating whether filtering should avoid extra copies of large elements.</summary>
        /// <value>
        /// <see langword="true"/> if the managed size of <typeparamref name="T"/> exceeds 256 bytes,
        /// or <see langword="false"/> otherwise.
        /// </value>
        private static bool UseWideFilter => Unsafe.SizeOf<T>() > 256;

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
                // Keep isolated removals as ranges. The buffer is bounded by the
                // number of full pages of leaves, with at most 512 bytes on the stack.
                int runLimit = Math.Max(8, root.Count / (LeafNode.Capacity * LeafNode.Capacity));
                Span<TreeSpan> runs = stackalloc TreeSpan[Math.Min(64, runLimit)];
                int runCount = ScanRuns(root, match, ref runs, runLimit, out TreeSpan lastRun);
                if (runCount >= 8)
                {
                    ReadOnlySpan<TreeSpan> recorded = runs.Slice(0, runCount);

                    // The first item after an interior lastRun already survived. Look
                    // beyond it before deciding to rebuild a potentially untouched tail.
                    int nextMatch = !lastRun.IsEmpty && lastRun.EndExclusive < root.Count
                        ? FindNextMatch(root, lastRun.EndExclusive + 1, match)
                        : root.Count;
                    if (nextMatch < root.Count || ShouldPack(root.Count, recorded, lastRun))
                        return PackSurvivors(root, recorded, lastRun, nextMatch, match);
                }

                // Remove from right to left so indices remain relative to the original tree.
                if (!lastRun.IsEmpty)
                    root = RemoveRange(root, lastRun.Start, lastRun.Count);
                for (int i = runCount - 1; i >= 0; i--)
                    root = RemoveRange(root, runs[i].Start, runs[i].Count);

                return root;
            }

            private static bool ShouldPack(int count, ReadOnlySpan<TreeSpan> runs, TreeSpan lastRun)
            {
                int survivors = count - lastRun.Count;
                foreach (TreeSpan run in runs)
                    survivors -= run.Count;

                // Prefer ranges on a tie. Pack when there are fewer output leaves
                // than recorded range edits.
                return survivors <= (long)(runs.Length - 1) * LeafNode.Capacity;
            }

            // Return from the scan before packing so the two predicate calls never need
            // space for a by-value T argument on the stack at the same time.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ScanRuns(Node root, Predicate<T> match, ref Span<TreeSpan> runs, int runLimit, out TreeSpan lastRun)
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
                            while (offset < end && !Matches(leaf, offset, match))
                                offset++;
                            if (offset == end)
                                break;

                            start = leafStart + offset++;
                        }

                        while (offset < end && Matches(leaf, offset, match))
                            offset++;
                        if (offset == end)
                            break;

                        int survivor = leafStart + offset++;
                        TreeSpan run = TreeSpan.FromBounds(start, survivor);
                        if (runCount == runs.Length)
                        {
                            if (runCount == runLimit || ShouldPack(survivor - runs[0].Start, runs, run))
                            {
                                lastRun = run;
                                return runCount;
                            }

                            var expanded = new TreeSpan[Math.Min(runCount * 2, runLimit)];
                            runs.CopyTo(expanded);
                            runs = expanded;
                        }

                        runs[runCount++] = run;
                        start = -1;
                    }

                    index = leafStart + end;
                }

                lastRun = start < 0 ? default : TreeSpan.FromBounds(start, root.Count);
                return runCount;
            }

            // Both scan loops share one by-value call site when the JIT leaves them unoptimized.
            private static bool Matches(LeafNode leaf, int offset, Predicate<T> match) => match(leaf.GetItemReference(offset));

            private static int FindNextMatch(Node root, int index, Predicate<T> match)
            {
                LeafCursor cursor = default;
                while (index < root.Count)
                {
                    LeafNode leaf = cursor.Next(root, index, out int offset);
                    int end = leaf.Count;
                    for (; offset < end; offset++, index++)
                    {
                        if (Matches(leaf, offset, match))
                            return index;
                    }
                }

                return index;
            }

            private static Node PackSurvivors(Node root, ReadOnlySpan<TreeSpan> runs, TreeSpan lastRun, int nextMatch, Predicate<T> match)
            {
                LeafNode.PackedLeaves packed = default;
                Node result = Empty;
                int index = 0;
                foreach (TreeSpan run in runs)
                {
                    AppendSurvivors(ref result, ref packed, root, index, run.Start);
                    index = run.EndExclusive;
                }

                if (!lastRun.IsEmpty)
                {
                    AppendSurvivors(ref result, ref packed, root, index, lastRun.Start);
                    index = lastRun.EndExclusive;
                }

                while (nextMatch < root.Count)
                {
                    AppendSurvivors(ref result, ref packed, root, index, nextMatch);
                    index = PackThroughMatchingLeaves(ref packed, root, nextMatch + 1, match);
                    nextMatch = FindNextMatch(root, index, match);
                }

                AppendSurvivors(ref result, ref packed, root, index, root.Count);
                return InsertTree(result, result.Count, packed.Build());
            }

            // Stop copying after the first leaf with no matches. The caller scans
            // ahead so a long untouched suffix can stay in its original subtrees.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PackThroughMatchingLeaves(ref LeafNode.PackedLeaves packed, Node root, int index, Predicate<T> match)
            {
                LeafCursor cursor = default;
                while (index < root.Count)
                {
                    LeafNode leaf = cursor.Next(root, index, out int offset);
                    int end = leaf.Count;
                    index += end - offset;
                    bool anyMatch = false;
                    for (; offset < end; offset++)
                    {
                        ref readonly T item = ref leaf.GetItemReference(offset);
                        if (match(item))
                            anyMatch = true;
                        else
                            packed.Add(in item);
                    }

                    if (!anyMatch)
                        break;
                }

                return index;
            }

            private static void AppendSurvivors(ref Node result, ref LeafNode.PackedLeaves packed, Node root, int index, int end)
            {
                // Join long unchanged stretches as subtrees. Copy shorter stretches
                // into the pending leaves to avoid a split and join for every gap.
                if (end - index >= LeafNode.Capacity * LeafNode.Capacity)
                {
                    result = InsertTree(result, result.Count, packed.Build());
                    packed = default;
                    result = InsertTree(result, result.Count, Slice(root, index, end - index));
                    return;
                }

                LeafCursor cursor = default;
                while (index < end)
                {
                    LeafNode leaf = cursor.Next(root, index, out int offset);
                    int count = Math.Min(end - index, leaf.Count - offset);
                    index += count;
                    for (int i = offset; i < offset + count; i++)
                        packed.Add(in leaf.GetItemReference(i));
                }
            }
        }
    }
}
