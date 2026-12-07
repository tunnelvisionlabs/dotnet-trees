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

            /// <summary>
            /// Inserts the elements of a tree into another tree at the specified index.
            /// </summary>
            /// <param name="root">The destination root, which may belong to a writable builder.</param>
            /// <param name="index">
            /// The zero-based index at which to insert the elements. The index must be between zero and
            /// <c>root.Count</c>, inclusive.
            /// </param>
            /// <param name="source">
            /// The root of a frozen snapshot or a newly constructed tree. It may be the same node as
            /// <paramref name="root"/>.
            /// </param>
            /// <returns>
            /// The root of the combined tree, or <paramref name="root"/> if the source is empty.
            /// If the destination is empty, the result is <paramref name="source"/>.
            /// </returns>
            /// <exception cref="OverflowException">The combined count exceeds <see cref="int.MaxValue"/>.</exception>
            /// <remarks>
            /// The join can reuse complete subtrees without enumerating the source or modifying either input.
            /// The caller must freeze the result before publishing it as an immutable snapshot.
            /// </remarks>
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

            /// <summary>
            /// Gets the height of the specified subtree.
            /// </summary>
            /// <param name="node">The root of the subtree.</param>
            /// <returns>The number of edges to a leaf, or zero for a leaf or the empty node.</returns>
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

            /// <summary>
            /// Concatenates two nonempty trees.
            /// </summary>
            /// <param name="left">The tree whose elements come first.</param>
            /// <param name="leftHeight">The height of <paramref name="left"/>.</param>
            /// <param name="right">The tree whose elements come last.</param>
            /// <param name="rightHeight">The height of <paramref name="right"/>.</param>
            /// <param name="preserveLeaves">
            /// <see langword="true"/> to keep prepared leaves intact, or <see langword="false"/> to allow
            /// adjacent leaves to be combined or balanced. The default is <see langword="false"/>.
            /// </param>
            /// <returns>The root of the concatenated tree.</returns>
            /// <remarks>
            /// If the join produces two nodes, a new root becomes their parent. If it produces a single
            /// node, each index node with only one child at the top of the tree is replaced by its child.
            /// </remarks>
            private static Node JoinRoots(Node left, int leftHeight, Node right, int rightHeight, bool preserveLeaves = false)
            {
                (Node root, Node? sibling) = Join(left, leftHeight, right, rightHeight, preserveLeaves);
                if (sibling != null)
                    return GrowRoot(root, sibling, freeze: false);

                // An input can have more levels than the joined tree needs. For example, SplitAt
                // preserves the original height even when the prefix or suffix fits in a shorter tree.
                // If the join leaves all elements in one child, that child can serve as the root.
                while (root is IndexNode index && index.NodeCount == 1)
                    root = index.FirstChild;

                return root;
            }

            /// <summary>
            /// Concatenates two nonempty subtrees.
            /// </summary>
            /// <param name="left">The subtree whose elements come first.</param>
            /// <param name="leftHeight">The height of <paramref name="left"/>.</param>
            /// <param name="right">The subtree whose elements come last.</param>
            /// <param name="rightHeight">The height of <paramref name="right"/>.</param>
            /// <param name="preserveLeaves">
            /// <see langword="true"/> to keep prepared leaves intact, or <see langword="false"/> to allow
            /// adjacent leaves to be combined or balanced.
            /// </param>
            /// <returns>
            /// A tuple containing the resulting nodes, <c>first</c> and <c>second</c>, in order.
            /// Each node has the height of the taller input. <c>second</c> is <see langword="null"/>
            /// if the result fits in a single node.
            /// </returns>
            /// <remarks>
            /// Only the rightmost node at each level may be less than half full. The join repairs any
            /// underfilled nodes on the right edge of <paramref name="left"/> that become interior nodes.
            /// </remarks>
            protected static (Node first, Node? second) Join(Node left, int leftHeight, Node right, int rightHeight, bool preserveLeaves)
            {
                Debug.Assert(left.Count > 0, "The left subtree must be nonempty.");
                Debug.Assert(right.Count > 0, "The right subtree must be nonempty.");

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

            /// <summary>
            /// Splits a subtree before the element at the specified index.
            /// </summary>
            /// <param name="node">The subtree to split.</param>
            /// <param name="height">The height of <paramref name="node"/>.</param>
            /// <param name="index">
            /// The zero-based index at which to split the subtree. The index must be greater than zero
            /// and less than <c>node.Count</c>.
            /// </param>
            /// <param name="preserveLeaves">
            /// <see langword="true"/> to keep prepared leaves intact, or <see langword="false"/> to allow
            /// adjacent leaves to be combined or balanced. The default is <see langword="false"/>.
            /// </param>
            /// <returns>
            /// A tuple of subtrees at the original height. <c>prefix</c> contains the elements before
            /// <paramref name="index"/> and <c>suffix</c> contains the remaining elements.
            /// </returns>
            /// <remarks>
            /// All children of an index node must have the same height. Preserving the height
            /// of both halves allows each new parent to reuse the unaffected sibling subtrees
            /// on its side of the split.
            /// </remarks>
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
            /// <summary>
            /// Concatenates the elements of two leaves.
            /// </summary>
            /// <param name="left">The leaf whose elements come first.</param>
            /// <param name="right">The leaf whose elements come last.</param>
            /// <returns>
            /// A tuple containing the resulting leaves, <c>first</c> and <c>second</c>, in order.
            /// <c>second</c> is <see langword="null"/> if the elements fit in a single leaf.
            /// Otherwise, <c>first</c> is at least half full.
            /// </returns>
            /// <remarks>
            /// When two leaves are needed, the join reuses both inputs if <paramref name="left"/> is at least
            /// half full. Otherwise, the join chooses a split point that leaves <c>second</c> exactly half
            /// full and <c>first</c> more than half full.
            /// </remarks>
            internal static (Node first, Node? second) JoinLeaves(LeafNode left, LeafNode right)
            {
                int capacity = left._data.Length;
                int total = left._count + right._count;
                if (total > capacity && left._count >= capacity / 2)
                    return (left, right);

                int firstCount = total <= capacity ? total : total - (capacity / 2);
                int transfer = firstCount - left._count;
                LeafNode first = left.GetRange(0, left._count);
                right._data.CopyTo(0, ref first._data, left._count, transfer);
                first._count = firstCount;

                return (first, firstCount == total ? null : right.GetRange(transfer, total - firstCount));
            }

            /// <summary>
            /// Splits this leaf before the element at the specified index.
            /// </summary>
            /// <param name="index">
            /// The zero-based index at which to split the leaf. The index must be greater than zero
            /// and less than <see cref="Count"/>.
            /// </param>
            /// <returns>
            /// A tuple of new leaves. <c>prefix</c> contains the elements before <paramref name="index"/>
            /// and <c>suffix</c> contains the remaining elements.
            /// </returns>
            internal (Node prefix, Node suffix) SplitLeaf(int index)
            {
                return (GetRange(0, index), GetRange(index, _count - index));
            }

            /// <summary>
            /// Creates a shallow copy of a range of elements in this leaf.
            /// </summary>
            /// <param name="index">The zero-based index at which the range starts.</param>
            /// <param name="count">The number of elements in the range. The range must lie within this leaf.</param>
            /// <returns>A new, writable leaf containing the copied elements in their original order.</returns>
            private LeafNode GetRange(int index, int count)
            {
                Debug.Assert(index >= 0 && index <= _count, "The starting index must be between zero and the leaf's count, inclusive.");
                Debug.Assert(count >= 0 && count <= _count - index, "The range must lie within the leaf.");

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

            /// <summary>
            /// Concatenates the elements of two index nodes of equal height.
            /// </summary>
            /// <param name="left">The index node whose elements come first.</param>
            /// <param name="right">The index node whose elements come last.</param>
            /// <param name="height">The height of both index nodes.</param>
            /// <param name="preserveLeaves">
            /// <see langword="true"/> to keep prepared leaves intact, or <see langword="false"/> to allow
            /// adjacent leaves to be combined or balanced.
            /// </param>
            /// <returns>
            /// A tuple containing the resulting index nodes, <c>first</c> and <c>second</c>, in order.
            /// Each node has the same height as the inputs. <c>second</c> is <see langword="null"/>
            /// if the children fit in a single node. Otherwise, <c>first</c> is at least half full.
            /// </returns>
            /// <remarks>
            /// The join combines the last child of <paramref name="left"/> with the first child of
            /// <paramref name="right"/>. If two nodes are still needed, the join reuses both inputs
            /// when those children are unchanged and <paramref name="left"/> is at least half full.
            /// In that case, <paramref name="right"/> may be less than half full. When the join creates
            /// two new nodes, it distributes the children so that both nodes are at least half full.
            /// </remarks>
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

            /// <summary>
            /// Appends a shorter subtree to this index node.
            /// </summary>
            /// <param name="height">The height of this index node.</param>
            /// <param name="right">The nonempty subtree to append.</param>
            /// <param name="rightHeight">
            /// The height of <paramref name="right"/>. This value must be less than <paramref name="height"/>.
            /// </param>
            /// <param name="preserveLeaves">
            /// <see langword="true"/> to keep prepared leaves intact, or <see langword="false"/> to allow
            /// adjacent leaves to be combined or balanced.
            /// </param>
            /// <returns>
            /// A tuple containing the resulting index nodes, <c>first</c> and <c>second</c>, in order.
            /// Each node has the same height as this node. <c>second</c> is <see langword="null"/>
            /// if the children fit in a single node. Otherwise, <c>first</c> is full and <c>second</c>
            /// has exactly one child.
            /// </returns>
            /// <remarks>
            /// The rightmost node at each level may be less than half full. If joining
            /// <paramref name="right"/> to the last child of a full node produces an extra child,
            /// a new rightmost sibling can hold that child without redistributing the other children.
            /// </remarks>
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

            /// <summary>
            /// Prepends a shorter subtree to this index node.
            /// </summary>
            /// <param name="height">The height of this index node.</param>
            /// <param name="left">The nonempty subtree to prepend.</param>
            /// <param name="leftHeight">
            /// The height of <paramref name="left"/>. This value must be less than <paramref name="height"/>.
            /// </param>
            /// <param name="preserveLeaves">
            /// <see langword="true"/> to keep prepared leaves intact, or <see langword="false"/> to allow
            /// adjacent leaves to be combined or balanced.
            /// </param>
            /// <returns>
            /// A tuple containing the resulting index nodes, <c>first</c> and <c>second</c>, in order.
            /// Each node has the same height as this node. <c>second</c> is <see langword="null"/>
            /// if the children fit in a single node. Otherwise, both nodes are at least half full.
            /// </returns>
            /// <remarks>
            /// A node with a sibling to its right must be at least half full. If joining
            /// <paramref name="left"/> to the first child of a full node produces an extra child,
            /// the join redistributes the children so that <c>second</c> is exactly half full.
            /// Prepending changes the positions of the remaining children, so the join recomputes their offsets.
            /// </remarks>
            internal (Node first, Node? second) JoinLeft(int height, Node left, int leftHeight, bool preserveLeaves)
            {
                (Node boundary, Node? extra) = Join(left, leftHeight, _nodes[0], height - 1, preserveLeaves);
                return JoinChildren(null, 0, boundary, extra, this, 1);
            }

            /// <summary>
            /// Splits this index node before the element at the specified index.
            /// </summary>
            /// <param name="height">The height of this index node.</param>
            /// <param name="index">
            /// The zero-based element index at which to split this node. The index must be greater than zero
            /// and less than <see cref="Count"/>.
            /// </param>
            /// <param name="preserveLeaves">
            /// <see langword="true"/> to keep prepared leaves intact, or <see langword="false"/> to allow
            /// adjacent leaves to be combined or balanced.
            /// </param>
            /// <returns>
            /// A tuple of new index nodes at the original height. <c>prefix</c> contains the elements before
            /// <paramref name="index"/> and <c>suffix</c> contains the remaining elements.
            /// </returns>
            /// <remarks>
            /// Only the rightmost node at each level may be less than half full. When the split falls
            /// within a child, the left part can remain underfilled at the end of <c>prefix</c>.
            /// If another child follows, the right part may be too small to precede it in <c>suffix</c>.
            /// Joining the two produces either a single child or two children of which the first is
            /// at least half full. The resulting nodes share all unaffected children with this node.
            /// </remarks>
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

            /// <summary>
            /// Creates one or two index nodes from the joined subtrees and their siblings.
            /// </summary>
            /// <param name="left">
            /// The index node that supplies the preceding children, or <see langword="null"/> if there are none.
            /// </param>
            /// <param name="leftCount">
            /// The number of children to take from the beginning of <paramref name="left"/>. This value
            /// must be between zero and <c>left.NodeCount</c>, inclusive, or zero if <paramref name="left"/>
            /// is <see langword="null"/>.
            /// </param>
            /// <param name="boundary">The first child produced by the join.</param>
            /// <param name="extra">The second child produced by the join, or <see langword="null"/> if there is none.</param>
            /// <param name="right">The index node that supplies the following children.</param>
            /// <param name="rightStart">
            /// The zero-based index of the first child to take from <paramref name="right"/>, or
            /// <c>right.NodeCount</c> if there are no following children.
            /// </param>
            /// <returns>
            /// A tuple containing the new index nodes, <c>first</c> and <c>second</c>, in order.
            /// <c>second</c> is <see langword="null"/> if the children fit in a single node.
            /// Otherwise, both nodes are at least half full.
            /// </returns>
            /// <remarks>
            /// The children must have the same height and fit in at most two index nodes. When two nodes
            /// are needed, the join places as many children as possible in <c>first</c> while leaving
            /// <c>second</c> at least half full.
            /// </remarks>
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

            /// <summary>
            /// Appends a range of children from another index node to this node.
            /// </summary>
            /// <param name="source">The index node that contains the children to append.</param>
            /// <param name="start">
            /// The zero-based child index at which the range starts, or <c>source.NodeCount</c> for an
            /// empty range at the end of <paramref name="source"/>.
            /// </param>
            /// <param name="end">
            /// The zero-based index immediately following the last child to append. This value must be
            /// between <paramref name="start"/> and <c>source.NodeCount</c>, inclusive. If it equals
            /// <paramref name="start"/>, the range is empty.
            /// </param>
            /// <remarks>
            /// This node must be writable and have room for the entire range. The appended children are
            /// shared with <paramref name="source"/> and must have the same height as any existing children.
            /// </remarks>
            private void AppendChildren(IndexNode source, int start, int end)
            {
                for (int i = start; i < end; i++)
                    AppendChild(source._nodes[i]);
            }

            /// <summary>
            /// Appends the specified child to this index node.
            /// </summary>
            /// <param name="child">The subtree to append. It must have the same height as any existing children.</param>
            /// <remarks>
            /// This node must be writable and have room for one more child. The child's offset is the
            /// number of elements that precede it, which is the value of <see cref="Count"/> before the append.
            /// </remarks>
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
