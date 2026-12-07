// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;

    public partial class ImmutableTreeList<T>
    {
        private abstract partial class Node
        {
            internal static (LeafNode? leaf, int offset) GetSequenceInsertionPoint(Node root, int index)
            {
                if (root == Empty)
                    return (null, 0);

                int leafIndex = Math.Min(index, root.Count - 1);
                (LeafNode leaf, int offset) = root.GetLeafNode(leafIndex);
                return (leaf, offset + (index - leafIndex));
            }

            internal static Node InsertSequence(Node root, int index, ref PreparedRange range, LeafNode? destination, int offset)
            {
                // A source callback may have changed the builder's count while reading the range.
                if (index > root.Count)
                    throw new ArgumentOutOfRangeException();
                if (range.Count == 0)
                    return root;

                _ = checked(root.Count + range.Count);
                if (root == Empty)
                    return LeafNode.PrepareSplice(null, 0, ref range, hasSuccessor: false);

                int leafIndex = Math.Min(index, root.Count - 1);
                if (destination == null)
                {
                    (destination, offset) = root.GetLeafNode(leafIndex);
                    offset += index - leafIndex;
                }

                int leafStart = index - offset;
                int leafEnd = leafStart + destination.Count;
                if (range.Count <= LeafNode.Capacity - destination.Count)
                {
                    LeafNode replacement = destination.InsertIntoLeaf(offset, ref range);
                    return root is IndexNode page ? page.ReplaceLeaf(leafIndex, replacement, range.Count) : replacement;
                }

                if (index == root.Count && destination.Count == LeafNode.Capacity)
                {
                    Node source = LeafNode.PrepareSplice(null, 0, ref range, hasSuccessor: false);
                    return JoinPrepared(root, source)!;
                }

                Node prepared = LeafNode.PrepareSplice(destination, offset, ref range, leafEnd < root.Count);
                int height = GetHeight(root);
                Node result = prepared;
                Node afterPrefix = root;
                if (leafStart != 0)
                {
                    (Node prefix, Node remainder) = SplitAt(root, height, leafStart, preserveLeaves: true);
                    afterPrefix = remainder;
                    result = JoinRoots(prefix, height, prepared, GetHeight(prepared), preserveLeaves: true);
                }

                if (leafEnd < root.Count)
                {
                    (_, Node suffix) = SplitAt(afterPrefix, height, destination.Count, preserveLeaves: true);
                    result = JoinRoots(result, GetHeight(result), suffix, height, preserveLeaves: true);
                }

                return result;
            }

            internal static Node? TakeFirstPreparedLeaf(Node root, out LeafNode first)
            {
                first = root.FirstLeaf!;
                if (root == first)
                    return null;

                (_, Node remainder) = SplitAt(root, GetHeight(root), first.Count, preserveLeaves: true);
                return remainder;
            }

            internal static Node? JoinPrepared(Node? left, Node? right)
            {
                if (left == null)
                    return right;
                if (right == null)
                    return left;

                return JoinRoots(left, GetHeight(left), right, GetHeight(right), preserveLeaves: true);
            }

            internal static Node InsertTree(Node root, int index, Builder source)
            {
                // Reject overflow before freezing the source builder to take its snapshot.
                _ = checked(root.Count + source.Count);
                return InsertTree(root, index, source.ToImmutable()._root);
            }

            internal static Node InsertTree(Node root, int index, Node source)
            {
                // The source is either a frozen snapshot or a newly constructed tree.
                if (source == Empty)
                    return root;
                if (root == Empty)
                    return source;

                // Sharing lets the count grow much faster than the number of allocated nodes.
                _ = checked(root.Count + source.Count);

                int rootHeight = GetHeight(root);
                int sourceHeight = GetHeight(source);
                if (index == root.Count)
                    return JoinRoots(root, rootHeight, source, sourceHeight);
                if (index == 0)
                    return JoinRoots(source, sourceHeight, root, rootHeight);

                (Node prefix, Node suffix) = SplitAt(root, rootHeight, index);
                Node combined = JoinRoots(prefix, rootHeight, source, sourceHeight);
                return JoinRoots(combined, GetHeight(combined), suffix, rootHeight);
            }

            private static int GetHeight(Node node)
            {
                int height = 0;
                while (node.FirstChild is Node child)
                {
                    node = child;
                    height++;
                }

                return height;
            }

            private static Node JoinRoots(Node left, int leftHeight, Node right, int rightHeight, bool preserveLeaves = false)
            {
                (Node root, Node? sibling) = Join(left, leftHeight, right, rightHeight, preserveLeaves);
                if (sibling != null)
                    return GrowRoot(root, sibling, freeze: false);

                while (root is IndexNode index && index.NodeCount == 1)
                    root = index.FirstChild;

                return root;
            }

            // Both results have the taller operand's height. Only the rightmost node at each
            // level can be under half full, so joining must repair the old tail of the left tree.
            protected static (Node first, Node? second) Join(Node left, int leftHeight, Node right, int rightHeight, bool preserveLeaves)
            {
                if (leftHeight > rightHeight)
                    return ((IndexNode)left).JoinRight(leftHeight, right, rightHeight, preserveLeaves);
                if (rightHeight > leftHeight)
                    return ((IndexNode)right).JoinLeft(rightHeight, left, leftHeight, preserveLeaves);
                if (leftHeight == 0)
                {
                    Debug.Assert(!preserveLeaves || left.Count >= default(FixedArray8<T>).Length / 2, "The prepared interior leaf meets minimum occupancy.");
                    return preserveLeaves ? (left, right) : LeafNode.JoinLeaves((LeafNode)left, (LeafNode)right);
                }

                return IndexNode.JoinIndexes((IndexNode)left, (IndexNode)right, leftHeight, preserveLeaves);
            }

            // The index is strictly inside the node. Both results retain the original height
            // until they are rejoined, so parent nodes can reuse their complete children.
            protected static (Node prefix, Node suffix) SplitAt(Node node, int height, int index, bool preserveLeaves = false)
            {
                Debug.Assert(index > 0 && index < node.Count, "The split leaves elements on both sides.");
                Debug.Assert(!preserveLeaves || height > 0, "The splice splits only at leaf boundaries.");
                return height == 0
                    ? ((LeafNode)node).SplitLeaf(index)
                    : ((IndexNode)node).SplitIndex(height, index, preserveLeaves);
            }
        }

        private sealed partial class LeafNode
        {
            internal static (Node first, Node? second) JoinLeaves(LeafNode left, LeafNode right)
            {
                int capacity = left._data.Length;
                int total = left._count + right._count;
                if (total > capacity && left._count >= capacity / 2)
                    return (left, right);

                int firstCount = total <= capacity ? total : total - (capacity / 2);
                int transfer = firstCount - left._count;
                LeafNode first = left.CopySegment(0, left._count);
                right._data.CopyTo(0, ref first._data, left._count, transfer);
                first._count = firstCount;

                return (first, firstCount == total ? null : right.CopySegment(transfer, total - firstCount));
            }

            internal (Node prefix, Node suffix) SplitLeaf(int index)
            {
                return (CopySegment(0, index), CopySegment(index, _count - index));
            }

            private LeafNode CopySegment(int index, int count)
            {
                var leaf = new LeafNode { _count = count };
                _data.CopyTo(index, ref leaf._data, 0, count);
                return leaf;
            }
        }

        private sealed partial class IndexNode
        {
            internal IndexNode ReplaceLeaf(int index, LeafNode replacement, int addedCount)
            {
                int childIndex = GetChildIndex(index);
                Node child = _nodes[childIndex];
                IndexNode result = AsMutable();
                result._nodes[childIndex] = child is IndexNode page
                    ? page.ReplaceLeaf(index - GetOffset(childIndex), replacement, addedCount)
                    : replacement;
                result._state.Count += addedCount;
                if (childIndex + 1 < result._state.NodeCount)
                    result.AdjustOffsets(childIndex + 1, addedCount);

                return result;
            }

            internal static (Node first, Node? second) JoinIndexes(IndexNode left, IndexNode right, int height, bool preserveLeaves)
            {
                int leftLast = left.NodeCount - 1;
                Node leftChild = left._nodes[leftLast];
                Node rightChild = right._nodes[0];
                (Node boundary, Node? extra) = Join(leftChild, height - 1, rightChild, height - 1, preserveLeaves);
                if (boundary == leftChild && extra == rightChild && left.NodeCount >= left._nodes.Length / 2
                    && left.NodeCount + right.NodeCount > left._nodes.Length)
                {
                    return (left, right);
                }

                return JoinChildren(left, leftLast, boundary, extra, right, 1);
            }

            internal (Node first, Node? second) JoinRight(int height, Node right, int rightHeight, bool preserveLeaves)
            {
                int last = NodeCount - 1;
                Node child = _nodes[last];
                (Node boundary, Node? extra) = Join(child, height - 1, right, rightHeight, preserveLeaves);
                bool full = NodeCount == _nodes.Length;
                if (extra != null && full && boundary == child)
                    return (this, CreateAppendSibling(extra));

                // The last child's start and all earlier offsets stay the same.
                var result = new IndexNode(this);
                result._nodes[last] = boundary;
                result._state.Count += boundary.Count - child.Count;
                if (extra == null)
                    return (result, null);
                if (full)
                    return (result, CreateAppendSibling(extra));

                result.AppendChild(extra);
                return (result, null);
            }

            internal (Node first, Node? second) JoinLeft(int height, Node left, int leftHeight, bool preserveLeaves)
            {
                (Node boundary, Node? extra) = Join(left, leftHeight, _nodes[0], height - 1, preserveLeaves);
                return JoinChildren(null, 0, boundary, extra, this, 1);
            }

            internal (Node prefix, Node suffix) SplitIndex(int height, int index, bool preserveLeaves)
            {
                int position = GetChildIndex(index);
                int childIndex = index - GetOffset(position);
                var prefix = new IndexNode();
                var suffix = new IndexNode();
                prefix.AppendChildren(this, 0, position);

                if (childIndex == 0)
                {
                    suffix.AppendChildren(this, position, NodeCount);
                    return (prefix, suffix);
                }

                (Node left, Node right) = SplitAt(_nodes[position], height - 1, childIndex, preserveLeaves);
                prefix.AppendChild(left);

                // The suffix of the split child may be underfilled. Repair its boundary with
                // its successor before attaching the remaining siblings unchanged.
                int next = position + 1;
                Node? extra = null;
                if (next < NodeCount)
                {
                    (right, extra) = Join(right, height - 1, _nodes[next], height - 1, preserveLeaves);
                    next++;
                }

                suffix.AppendChild(right);
                if (extra != null)
                    suffix.AppendChild(extra);
                suffix.AppendChildren(this, next, NodeCount);
                return (prefix, suffix);
            }

            private static (Node first, Node? second) JoinChildren(IndexNode? left, int leftCount, Node boundary, Node? extra, IndexNode right, int rightStart)
            {
                int boundaryEnd = leftCount + (extra == null ? 1 : 2);
                int total = boundaryEnd + right.NodeCount - rightStart;
                var first = new IndexNode();
                int capacity = first._nodes.Length;
                IndexNode? second = total > capacity ? new IndexNode() : null;
                int firstCount = second == null ? total : Math.Min(capacity, total - (capacity / 2));

                for (int i = 0; i < total; i++)
                {
                    Node child;
                    if (i < leftCount)
                        child = left!._nodes[i];
                    else if (i == leftCount)
                        child = boundary;
                    else if (i < boundaryEnd)
                        child = extra!;
                    else
                        child = right._nodes[rightStart + i - boundaryEnd];

                    (i < firstCount ? first : second!).AppendChild(child);
                }

                return (first, second);
            }

            private void AppendChildren(IndexNode source, int start, int end)
            {
                for (int i = start; i < end; i++)
                    AppendChild(source._nodes[i]);
            }

            internal void AppendChild(Node child)
            {
                int index = _state.NodeCount;
                SetOffset(index, _state.Count);
                _nodes[index] = child;
                _state.NodeCount++;
                _state.Count += child.Count;
            }
        }
    }
}
