// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;

    public partial class ImmutableTreeList<T>
    {
        private readonly partial struct TreePart
        {
            /// <summary>Removes a nonempty interior range by packing the surviving prefix and suffix together.</summary>
            /// <param name="root">The root of the source tree.</param>
            /// <param name="height">The height of the source tree, measured from its leaves.</param>
            /// <param name="index">The zero-based start of the removal, preceded by at least one retained item.</param>
            /// <param name="count">The positive number of items to remove, leaving at least one item after the range.</param>
            /// <returns>The root of the remaining tree, which can share subtrees with the source.</returns>
            internal static Node RemoveRange(Node root, int height, int index, int count)
            {
                var parts = new List<TreePart>();
                AddSlice(parts, root, height, 0, index);
                AddSlice(parts, root, height, index + count, root.Count - index - count);
                return Finish(parts);
            }
        }

        private abstract partial class Node
        {
            /// <summary>Gets the tree containing the selected range, reusing complete subtrees where possible.</summary>
            /// <param name="root">The root of the source tree.</param>
            /// <param name="index">The zero-based start of the range within the source tree.</param>
            /// <param name="count">The number of items to retain.</param>
            /// <returns>The root of the selected range, or <see cref="Empty"/> for a range of length zero.</returns>
            internal static Node Slice(Node root, int index, int count)
            {
                if (count == 0)
                    return Empty;

                // Descend through children that contain the whole range. There is nothing to
                // copy along this path, and the result has no reference to discarded siblings.
                while (root is IndexNode parent && count != root.Count)
                {
                    Node? child = parent.GetContainingChild(ref index, count);
                    if (child == null)
                        break;

                    root = child;
                }

                if (count == root.Count)
                    return CollapseRoot(root);
                if (root is LeafNode leaf)
                    return leaf.CopySegment(index, count);

                if (count <= LeafNode.Capacity)
                {
                    var result = new LeafNode();
                    while (count > 0)
                    {
                        (LeafNode source, int offset) = root.GetLeafNode(index);
                        int take = Math.Min(source.Count - offset, count);
                        result.AppendSlice(source, offset, take);
                        index += take;
                        count -= take;
                    }

                    return result;
                }

                return CollapseRoot(((IndexNode)root).SliceChildren(GetHeight(root), index, count));
            }

            /// <summary>Skips leading index nodes that have only one child.</summary>
            /// <param name="root">The root to collapse.</param>
            /// <returns>The first node in the root path that is a leaf, empty, or has multiple children.</returns>
            private static Node CollapseRoot(Node root)
            {
                while (root is IndexNode index && index.NodeCount == 1)
                    root = index.FirstChild;

                return root;
            }
        }

        private sealed partial class IndexNode
        {
            /// <summary>Copies the two boundaries of a slice, preserving the height of this index.</summary>
            /// <param name="height">The height of this index, with leaves at height zero.</param>
            /// <param name="index">The zero-based start of the range in this index.</param>
            /// <param name="count">The positive number of items to retain.</param>
            /// <returns>An index containing the range and sharing its complete children.</returns>
            internal IndexNode SliceChildren(int height, int index, int count)
            {
                int end = index + count;
                int last = end == Count ? NodeCount - 1 : GetChildIndex(end - 1);
                Node lastChild = _nodes[last];
                int lastCount = end - GetOffset(last);
                var result = new IndexNode();

                if (index == 0)
                {
                    // Every retained child keeps its offset, including the trimmed last child.
                    _nodes.CopyTo(ref result._nodes, last);
                    result._nodes[last] = SliceChild(lastChild, height - 1, 0, lastCount);
                    result._offsets = _offsets;
                    result._state.NodeCount = last + 1;
                    result._state.Count = count;
                    return result;
                }

                int first = GetChildIndex(index);
                int offset = index - GetOffset(first);
                if (first == last)
                {
                    result.AppendChild(SliceChild(lastChild, height - 1, offset, count));
                    return result;
                }

                lastChild = SliceChild(lastChild, height - 1, 0, lastCount);
                if (offset > 0)
                {
                    Node child = _nodes[first++];
                    child = SliceChild(child, height - 1, offset, child.Count - offset);
                    int slots = child is IndexNode page ? page.NodeCount : child.Count;
                    if (slots < LeafNode.Capacity / 2)
                    {
                        // The cropped left edge will have a successor. Restore its minimum
                        // occupancy before attaching the remaining siblings at their original height.
                        Node next = first == last ? lastChild : _nodes[first];
                        (Node merged, Node? extra) = Join(child, height - 1, next, height - 1);
                        result.AppendChild(merged);
                        if (extra != null)
                            result.AppendChild(extra);
                        first++;
                    }
                    else
                    {
                        result.AppendChild(child);
                    }
                }

                result.AppendChildren(this, first, last);
                if (first <= last)
                    result.AppendChild(lastChild);

                return result;
            }

            /// <summary>Retains a range from a child while preserving its height.</summary>
            /// <param name="child">The source child.</param>
            /// <param name="height">The height of the child, with leaves at height zero.</param>
            /// <param name="index">The start of the range within the child.</param>
            /// <param name="count">The positive number of items to retain.</param>
            /// <returns>The complete child or a copy of its retained range.</returns>
            private static Node SliceChild(Node child, int height, int index, int count)
            {
                if (count == child.Count)
                    return child;
                if (child is LeafNode leaf)
                    return leaf.CopySegment(index, count);

                return ((IndexNode)child).SliceChildren(height, index, count);
            }

            /// <summary>Finds the child that contains the entire nonempty range.</summary>
            /// <param name="index">
            /// The zero-based start within this node. If a child contains the range, receives the start within that child.
            /// </param>
            /// <param name="count">The positive number of items in the range.</param>
            /// <returns>The containing child, or <see langword="null"/> if the range spans multiple children.</returns>
            internal Node? GetContainingChild(ref int index, int count)
            {
                int childIndex = GetChildIndex(index);
                Node child = _nodes[childIndex];
                int localIndex = index - GetOffset(childIndex);
                if (localIndex > child.Count - count)
                    return null;

                index = localIndex;
                return child;
            }
        }
    }
}
