// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System.Collections.Generic;

    public partial class ImmutableTreeList<T>
    {
        private readonly partial struct TreePart
        {
            /// <summary>Packs the parts of a nonempty slice into a tree.</summary>
            /// <param name="root">The root of the source tree.</param>
            /// <param name="height">The height of the source tree, measured from its leaves.</param>
            /// <param name="index">The zero-based start of the slice within the source tree.</param>
            /// <param name="count">The positive number of items to retain.</param>
            /// <returns>The root of the slice, which can share subtrees with the source.</returns>
            internal static Node Slice(Node root, int height, int index, int count)
            {
                var parts = new List<TreePart>();
                AddSlice(parts, root, height, index, count);
                return Finish(parts);
            }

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

                return CollapseRoot(TreePart.Slice(root, GetHeight(root), index, count));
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
