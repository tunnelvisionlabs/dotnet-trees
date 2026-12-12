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
            private static int MinimumSharedRange => LeafNode.Capacity * LeafNode.Capacity;

            private static Node RemoveAllFrozen(Node root, Predicate<T> match)
            {
                // Scan the frozen source in batches, keeping at most 512 bytes of runs on
                // the stack. Filling the buffer alone says nothing about match density.
                int batchSize = Math.Max(8, root.Count / (LeafNode.Capacity * LeafNode.Capacity));
                Span<TreeSpan> runs = stackalloc TreeSpan[Math.Min(64, batchSize)];
                Node result = root;
                int firstMatch = -1;
                while (true)
                {
                    int runCount = ScanRuns(root, firstMatch, match, runs, out TreeSpan lastRun);
                    ReadOnlySpan<TreeSpan> recorded = runs.Slice(0, runCount);

                    // The first item after an interior lastRun already survived.
                    int nextMatch = !lastRun.IsEmpty && lastRun.EndExclusive < root.Count
                        ? FindNextMatch(root, lastRun.EndExclusive + 1, match)
                        : root.Count;
                    int removed = root.Count - result.Count;
                    if (runCount >= 8 && ShouldPack(removed, nextMatch, recorded, lastRun))
                    {
                        result = PackSurvivors(root, result, recorded, lastRun, ref nextMatch, match);
                    }
                    else
                    {
                        // Earlier batches shortened the prefix. Work backwards within this
                        // batch so the same adjustment applies to all its source indices.
                        if (!lastRun.IsEmpty)
                            result = RemoveRange(result, lastRun.Start - removed, lastRun.Count);
                        for (int i = runCount - 1; i >= 0; i--)
                            result = RemoveRange(result, runs[i].Start - removed, runs[i].Count);
                    }

                    if (nextMatch == root.Count)
                        return result;
                    firstMatch = nextMatch;
                }
            }

            private static bool ShouldPack(int removed, int nextMatch, ReadOnlySpan<TreeSpan> runs, TreeSpan lastRun)
            {
                // AppendSurvivors shares long stretches, including the prefix and suffix.
                // Charge at most one page for each gap. Earlier batches shortened only
                // the prefix, so discount their removals from the first gap.
                int previousEnd = removed;
                int survivors = 0;
                int budget = 0;
                foreach (TreeSpan run in runs)
                {
                    survivors += Math.Min(run.Start - previousEnd, MinimumSharedRange);

                    // Nearby short edits can reuse the same writable leaf. Avoid
                    // counting a full leaf for each match in a small cluster.
                    int cost = CopyBudget(run.Count);
                    budget += run.Count <= LeafNode.Capacity ? Math.Min(cost, run.EndExclusive - previousEnd) : cost;
                    previousEnd = run.EndExclusive;
                }

                if (!lastRun.IsEmpty)
                {
                    survivors += Math.Min(lastRun.Start - previousEnd, MinimumSharedRange);
                    previousEnd = lastRun.EndExclusive;
                }

                survivors += Math.Min(nextMatch - previousEnd, MinimumSharedRange);
                return survivors < budget;
            }

            private static int CopyBudget(int removed)
            {
                // Short ranges reuse a writable path and often copy only one leaf.
                // Longer interior ranges split and rejoin both boundaries, rebuilding
                // index paths as well. Allow up to a page of survivors for that work,
                // or just the two boundary leaves when copying T dominates the cost.
                if (removed <= LeafNode.Capacity)
                    return LeafNode.Capacity;

                return LeafNode.Capacity * (UseWideFilter ? 2 : LeafNode.Capacity);
            }

            // Return from the scan before packing so the two predicate calls never need
            // space for a by-value T argument on the stack at the same time.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ScanRuns(Node root, int firstMatch, Predicate<T> match, Span<TreeSpan> runs, out TreeSpan lastRun)
            {
                int runCount = 0;
                int start = firstMatch;
                int index = firstMatch + 1;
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
                            lastRun = run;
                            return runCount;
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

            private static Node PackSurvivors(Node root, Node edited, ReadOnlySpan<TreeSpan> runs, TreeSpan lastRun, ref int nextMatch, Predicate<T> match)
            {
                LeafNode.PackedLeaves packed = default;
                Node result = Empty;

                // Only the prefix can contain edits from earlier batches.
                AppendSurvivors(ref result, ref packed, edited, 0, runs[0].Start - (root.Count - edited.Count));
                int index = runs[0].EndExclusive;
                for (int i = 1; i < runs.Length; i++)
                {
                    TreeSpan run = runs[i];
                    AppendSurvivors(ref result, ref packed, root, index, run.Start);
                    index = run.EndExclusive;
                }

                if (!lastRun.IsEmpty)
                {
                    AppendSurvivors(ref result, ref packed, root, index, lastRun.Start);
                    index = lastRun.EndExclusive;
                }

                // Reconsider the strategy after a gap. A dense prefix need not force
                // copying the surviving leaves between isolated matches in the suffix.
                int budget = CopyBudget(lastRun.Count);
                while (nextMatch < root.Count && nextMatch - index < budget)
                {
                    AppendSurvivors(ref result, ref packed, root, index, nextMatch);
                    index = PackThroughMatchingLeaves(ref packed, root, nextMatch + 1, match, out budget);
                    nextMatch = FindNextMatch(root, index, match);
                }

                AppendSurvivors(ref result, ref packed, root, index, root.Count);
                return InsertTree(result, result.Count, packed.Build());
            }

            // Stop copying after the first leaf with no matches. The caller scans
            // ahead so a long untouched suffix can stay in its original subtrees.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PackThroughMatchingLeaves(ref LeafNode.PackedLeaves packed, Node root, int index, Predicate<T> match, out int budget)
            {
                LeafCursor cursor = default;
                int runLength = 1;
                int lastMatch = index - 1;
                while (index < root.Count)
                {
                    LeafNode leaf = cursor.Next(root, index, out int offset);
                    int end = leaf.Count;
                    int start = index;
                    for (; offset < end; offset++, index++)
                    {
                        ref readonly T item = ref leaf.GetItemReference(offset);
                        if (match(item))
                        {
                            runLength = lastMatch + 1 == index ? runLength + 1 : 1;
                            lastMatch = index;
                        }
                        else
                        {
                            packed.Add(in item);
                        }
                    }

                    if (lastMatch < start)
                        break;
                }

                // Discount survivors already copied after the final match.
                budget = CopyBudget(runLength) - (index - lastMatch - 1);
                return index;
            }

            private static void AppendSurvivors(ref Node result, ref LeafNode.PackedLeaves packed, Node root, int index, int end)
            {
                // Join long unchanged stretches as subtrees. Copy shorter stretches
                // into the pending leaves to avoid a split and join for every gap.
                if (end - index >= MinimumSharedRange)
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
