// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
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

            private static Node CollapseRoot(Node root)
            {
                while (root is IndexNode index && index.NodeCount == 1)
                    root = index.FirstChild;

                return root;
            }
        }

        private sealed partial class IndexNode
        {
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
