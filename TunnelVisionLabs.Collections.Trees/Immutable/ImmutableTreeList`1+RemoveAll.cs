// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;

    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
            private static Node RemoveAllFrozen(Node root, Predicate<T> match)
            {
                int first = root.FindIndex(root.Span, match, builder: null);
                if (first < 0)
                    return root;

                var source = new ImmutableTreeList<T>(root);
                var rest = new TreeSpan(first + 1, root.Count - first - 1);
                using var enumerator = new Enumerator(source, rest, builder: null);
                FixedArray8<TreeSpan> runs = default;
                int runCount = 0;
                int start = first;
                int index = first;
                while (enumerator.MoveNext())
                {
                    index++;
                    if (match(enumerator.Current))
                    {
                        if (start < 0)
                            start = index;

                        continue;
                    }

                    if (start < 0)
                        continue;

                    if (runCount == runs.Length)
                    {
                        // A fragmented result is cheaper to pack than to repeatedly split
                        // and join. Replay the recorded decisions without calling match again.
                        return PackSurvivors(source, runs, start, enumerator, match);
                    }

                    runs[runCount++] = new TreeSpan(start, index - start);
                    start = -1;
                }

                if (start >= 0)
                    root = RemoveRange(root, start, root.Count - start);

                // Remove from right to left so indices remain relative to the original tree.
                for (int i = runCount - 1; i >= 0; i--)
                    root = RemoveRange(root, runs[i].Start, runs[i].Count);

                return root;
            }

            private static Node PackSurvivors(ImmutableTreeList<T> source, FixedArray8<TreeSpan> removed, int prefix, Enumerator following, Predicate<T> match)
            {
                LeafNode.PackedLeaves survivors = default;
                using var previous = new Enumerator(source, new TreeSpan(0, prefix), builder: null);
                int index = 0;
                int run = 0;
                while (previous.MoveNext())
                {
                    if (run < removed.Length && index == removed[run].EndExclusive)
                        run++;
                    if (run == removed.Length || index < removed[run].Start)
                        survivors.Add(previous.Current);

                    index++;
                }

                // The element currently under the cursor ended the last removed run.
                survivors.Add(following.Current);
                while (following.MoveNext())
                {
                    T item = following.Current;
                    if (!match(item))
                        survivors.Add(item);
                }

                return survivors.Build();
            }
        }
    }
}
