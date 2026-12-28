// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Runtime.CompilerServices;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>Gets a value indicating whether to limit copies of large elements during removal.</summary>
        /// <value>
        /// <see langword="true"/> if the managed size of <typeparamref name="T"/> exceeds 256 bytes,
        /// or <see langword="false"/> otherwise.
        /// </value>
        private static bool UseWideFilter => Unsafe.SizeOf<T>() > 256;

        /// <summary>Visits consecutive leaves in list order.</summary>
        /// <remarks>
        /// A cursor caches the parent of the current leaf so it can advance to a sibling without
        /// searching from the root. Start each traversal with the default value.
        /// </remarks>
        private struct LeafCursor
        {
            /// <summary>The parent of the current leaf, or <see langword="null"/> if no parent is cached.</summary>
            private IndexNode? _parent;

            /// <summary>The zero-based index of the current leaf in <see cref="_parent"/> when a parent is cached.</summary>
            private short _slot;

            /// <summary>Locates the starting leaf or advances to the next leaf.</summary>
            /// <param name="root">The root of the nonempty tree to traverse.</param>
            /// <param name="index">
            /// The zero-based index of an element in the tree. After the first call, this must be
            /// the index immediately after the last element of the preceding leaf.
            /// </param>
            /// <param name="offset">On return, the zero-based index of the element in the returned leaf.</param>
            /// <returns>The leaf containing the element at <paramref name="index"/>.</returns>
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
            /// <summary>Gets the minimum number of consecutive survivors to append as a subtree.</summary>
            /// <value>The number of elements in a full index node whose children are full leaves.</value>
            private static int MinimumSharedRange => LeafNode.Capacity * LeafNode.Capacity;

            /// <summary>Removes matching elements from a frozen tree with more than one level.</summary>
            /// <param name="root">The frozen index node at the root of the source tree.</param>
            /// <param name="match">The predicate to apply once to each element in list order.</param>
            /// <returns>The root of the resulting tree, or <paramref name="root"/> if no elements match.</returns>
            /// <remarks>
            /// Each batch records runs of consecutive matches using indices in the original tree.
            /// The method removes the runs in reverse order or packs the surviving elements into
            /// leaves, depending on the estimated cost of copying them.
            /// </remarks>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            private static Node RemoveAllFrozen(Node root, in RemovalPredicate match)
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

            /// <summary>Compares the estimated copying costs of packing survivors and removing individual runs.</summary>
            /// <param name="removed">The number of elements removed by earlier batches.</param>
            /// <param name="nextMatch">The source index of the next match, or the source count if no matches remain.</param>
            /// <param name="runs">The runs of matching elements recorded in this batch, in source order.</param>
            /// <param name="lastRun">The final run if it was omitted from <paramref name="runs"/>, or an empty span.</param>
            /// <returns>
            /// <see langword="true"/> if packing is expected to copy fewer elements, or <see langword="false"/> otherwise.
            /// </returns>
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

            /// <summary>Estimates how many elements can be copied for the cost of removing one run.</summary>
            /// <param name="removed">The number of consecutive matches in the run.</param>
            /// <returns>The estimated cost of removing the run, expressed as a number of elements.</returns>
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

            /// <summary>Records a batch of runs of consecutive matches in the frozen source tree.</summary>
            /// <param name="root">The root of the frozen source tree.</param>
            /// <param name="firstMatch">
            /// The zero-based index of a known match that starts the first run, or -1 to start at index zero.
            /// The predicate is not called again for a known match.
            /// </param>
            /// <param name="match">The predicate to apply to each untested element in list order.</param>
            /// <param name="runs">The buffer that receives the source ranges of completed runs.</param>
            /// <param name="lastRun">
            /// On return, the run that reached the end of the tree or would have exceeded the buffer,
            /// or an empty span if all runs fit and the last element did not match.
            /// </param>
            /// <returns>The number of runs written to <paramref name="runs"/>, excluding <paramref name="lastRun"/>.</returns>
            /// <remarks>
            /// If a run ends before the end of the tree, the predicate has already rejected the element
            /// immediately following that run. Returning before packing keeps the two calls to the
            /// predicate from reserving stack space for their arguments at the same time.
            /// </remarks>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ScanRuns(Node root, int firstMatch, in RemovalPredicate match, Span<TreeSpan> runs, out TreeSpan lastRun)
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
                            while (offset < end && !match.Invoke(in leaf.GetItemReference(offset)))
                                offset++;
                            if (offset == end)
                                break;

                            start = leafStart + offset++;
                        }

                        while (offset < end && match.Invoke(in leaf.GetItemReference(offset)))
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

            /// <summary>Finds the first matching element at or after the specified source index.</summary>
            /// <param name="root">The root of the frozen source tree.</param>
            /// <param name="index">The zero-based index at which to start, or the source count for an empty search.</param>
            /// <param name="match">The predicate to apply in list order until an element matches.</param>
            /// <returns>The zero-based index of the first match, or the source count if no elements match.</returns>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            private static int FindNextMatch(Node root, int index, in RemovalPredicate match)
            {
                LeafCursor cursor = default;
                while (index < root.Count)
                {
                    LeafNode leaf = cursor.Next(root, index, out int offset);
                    int end = leaf.Count;
                    for (; offset < end; offset++, index++)
                    {
                        if (match.Invoke(in leaf.GetItemReference(offset)))
                            return index;
                    }
                }

                return index;
            }

            /// <summary>Rebuilds the tree by packing short gaps between matches and sharing longer ranges.</summary>
            /// <param name="root">The frozen source tree whose indices identify the matches.</param>
            /// <param name="edited">The tree after removing matches from earlier batches.</param>
            /// <param name="runs">A nonempty sequence of runs of matching elements in source order.</param>
            /// <param name="lastRun">The final run if it was omitted from <paramref name="runs"/>, or an empty span.</param>
            /// <param name="nextMatch">
            /// On entry, the source index of the first match after this batch. On return, the source index
            /// of the first match still to remove. In either case, the source count indicates no more matches.
            /// </param>
            /// <param name="match">The predicate to apply to untested elements if packing continues beyond this batch.</param>
            /// <returns>
            /// The root of the tree with matches before <paramref name="nextMatch"/> removed and the remaining suffix intact.
            /// </returns>
            /// <remarks>
            /// Only the prefix comes from <paramref name="edited"/>. The remaining ranges use the original
            /// source indices so that removing a run does not change the positions of later runs.
            /// </remarks>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            private static Node PackSurvivors(Node root, Node edited, ReadOnlySpan<TreeSpan> runs, TreeSpan lastRun, ref int nextMatch, in RemovalPredicate match)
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

            /// <summary>Appends surviving elements after a known match until a leaf contributes no further matches.</summary>
            /// <param name="packed">The leaves to which surviving elements are appended in list order.</param>
            /// <param name="root">The root of the frozen source tree.</param>
            /// <param name="index">The zero-based source index immediately after the known match.</param>
            /// <param name="match">The predicate to apply to each element visited.</param>
            /// <param name="budget">
            /// On return, the copy budget for the last run of matches, reduced by the number of elements
            /// already copied after that run. A nonpositive value stops further packing.
            /// </param>
            /// <returns>The index of the first untested element, or the source count if the scan reached the end.</returns>
            /// <remarks>
            /// The scan starts partway through a leaf if the known match was inside that leaf.
            /// If the remaining elements in a leaf contain no matches, the caller can check
            /// whether the suffix is long enough to share.
            /// </remarks>
            /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PackThroughMatchingLeaves(ref LeafNode.PackedLeaves packed, Node root, int index, in RemovalPredicate match, out int budget)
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
                        if (match.Invoke(in item))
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

            /// <summary>Appends a range of surviving elements without testing them again.</summary>
            /// <param name="result">The tree containing the ranges already joined to the result.</param>
            /// <param name="packed">The pending leaves that follow <paramref name="result"/>.</param>
            /// <param name="root">The tree containing the range to append.</param>
            /// <param name="index">The zero-based index of the first element in the range.</param>
            /// <param name="end">The exclusive end of the range. An empty range has the same start and end.</param>
            /// <remarks>
            /// Short ranges accumulate in <paramref name="packed"/>. For a long range, the method joins
            /// the pending leaves to <paramref name="result"/>, clears <paramref name="packed"/>, and
            /// appends a slice of <paramref name="root"/> so that whole subtrees can be shared.
            /// </remarks>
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

            /// <summary>Applies a removal predicate to a frozen tree and checks for changes to the source builder.</summary>
            private readonly struct RemovalPredicate
            {
                /// <summary>The predicate that identifies the elements to remove.</summary>
                private readonly Predicate<T> _match;

                /// <summary>The source builder, or <see langword="null"/> for an immutable list.</summary>
                private readonly Builder? _builder;

                /// <summary>The builder's version before the first call to the predicate.</summary>
                private readonly int _version;

                /// <summary>Initializes a new instance of the <see cref="RemovalPredicate"/> struct.</summary>
                /// <param name="match">The predicate that identifies the elements to remove.</param>
                /// <param name="builder">The source builder, or <see langword="null"/> for an immutable list.</param>
                internal RemovalPredicate(Predicate<T> match, Builder? builder)
                {
                    _match = match;
                    _builder = builder;
                    _version = builder?.Version ?? 0;
                }

                /// <summary>Determines whether to remove the specified element.</summary>
                /// <param name="item">A read-only reference to the element to test.</param>
                /// <returns><see langword="true"/> if the element matches, or <see langword="false"/> otherwise.</returns>
                /// <exception cref="InvalidOperationException">The predicate modified the builder.</exception>
                internal bool Invoke(in T item)
                {
                    bool matches = _match(item);
                    _builder?.ThrowIfModifiedDuringCallback(_version);
                    return matches;
                }
            }
        }
    }
}
