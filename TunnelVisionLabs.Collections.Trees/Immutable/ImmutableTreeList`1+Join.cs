// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>Represents a complete subtree or a range of elements in a leaf.</summary>
        private readonly struct TreePart
        {
            /// <summary>The root of the subtree or the leaf containing the selected elements.</summary>
            internal readonly Node Root;
            private readonly int _height;

            // Only leaves carry an item slice. Both bounds fit in a byte for every supported T.
            private readonly byte _start;
            private readonly byte _length;

            /// <summary>Initializes a new instance of the <see cref="TreePart"/> struct for a complete subtree.</summary>
            /// <param name="root">The root of the nonempty subtree.</param>
            /// <param name="height">The height of <paramref name="root"/>, or zero for a leaf.</param>
            internal TreePart(Node root, int height)
                : this(root, height, 0, root.Count)
            {
            }

            /// <summary>Initializes a new instance of the <see cref="TreePart"/> struct for a range of elements.</summary>
            /// <param name="root">The root of the subtree containing the range.</param>
            /// <param name="height">The height of <paramref name="root"/>, or zero for a leaf.</param>
            /// <param name="start">The zero-based index at which the range starts.</param>
            /// <param name="length">The number of elements in the nonempty range.</param>
            /// <remarks>
            /// Only a leaf can represent a partial range. For an index node, the range must cover
            /// the entire subtree, so the bounds need only be stored for leaves.
            /// </remarks>
            private TreePart(Node root, int height, int start, int length)
            {
                Root = root;
                _height = height;
                _start = (byte)start;
                _length = height == 0 ? (byte)length : (byte)0;
            }

            /// <summary>Inserts the elements of a nonempty tree between two elements of another tree.</summary>
            /// <param name="root">The root of the destination tree.</param>
            /// <param name="height">The height of <paramref name="root"/>.</param>
            /// <param name="index">
            /// The zero-based index at which to insert the elements. The index must be greater than zero
            /// and less than <c>root.Count</c>.
            /// </param>
            /// <param name="source">The root of the tree to insert.</param>
            /// <param name="sourceHeight">The height of <paramref name="source"/>.</param>
            /// <returns>The root of the combined tree, which can share subtrees with both inputs.</returns>
            /// <remarks>
            /// The caller checks the combined element count before insertion. If the source cannot be
            /// inserted directly between two children, the splice assembles the destination prefix,
            /// source, and destination suffix in order. It combines leaf slices before building their
            /// parents so that unaffected subtrees can be reused.
            /// </remarks>
            internal static Node Splice(Node root, int height, int index, Node source, int sourceHeight)
            {
                if (height == sourceHeight && root is IndexNode page
                    && page.TrySpliceAtChildBoundary(index, (IndexNode)source, height) is IndexNode aligned)
                {
                    return aligned;
                }

                // Reserve one page of siblings per level for the destination path and the source edge.
                var parts = new List<TreePart>((height + sourceHeight + 1) * LeafNode.Capacity);
                AddSlice(parts, root, height, 0, index);
                AddInteriorTree(parts, source, sourceHeight);
                AddSlice(parts, root, height, index, root.Count - index);
                return Finish(parts);
            }

            internal static Node Slice(Node root, int height, int index, int count)
            {
                var parts = new List<TreePart>();
                AddSlice(parts, root, height, index, count);
                return Finish(parts);
            }

            internal static Node RemoveRange(Node root, int height, int index, int count)
            {
                var parts = new List<TreePart>();
                AddSlice(parts, root, height, 0, index);
                AddSlice(parts, root, height, index + count, root.Count - index - count);
                return Finish(parts);
            }

            private static Node Finish(List<TreePart> parts)
            {
                // No index allocated below is opened later. At each height, only taller input
                // subtrees may be opened to supply neighbors for an underfilled interior page.
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i]._height == 0)
                        FinishLeaf(parts, i);
                }

                // At the start of a pass all parts have at least this height. A run can borrow
                // from the next taller part until its last interior page can be at least half full.
                for (int level = 0; parts.Count > 1; level++)
                    PackLevel(parts, level);

                return parts[0].Root;
            }

            /// <summary>Appends a range of elements as complete subtrees and leaf slices in sequence order.</summary>
            /// <param name="parts">The list to which the parts of the range are appended.</param>
            /// <param name="node">The subtree containing the range.</param>
            /// <param name="height">The height of <paramref name="node"/>, or zero for a leaf.</param>
            /// <param name="start">The zero-based index at which the range starts in <paramref name="node"/>.</param>
            /// <param name="length">
            /// The number of elements in the nonempty range. The range must lie within <paramref name="node"/>.
            /// </param>
            /// <remarks>
            /// A subtree that lies entirely within the range contributes a single part. Only a subtree
            /// that crosses a boundary of the range needs to be divided into smaller parts.
            /// </remarks>
            private static void AddSlice(List<TreePart> parts, Node node, int height, int start, int length)
            {
                if (length == node.Count || height == 0)
                {
                    parts.Add(new TreePart(node, height, start, length));
                    return;
                }

                var page = (IndexNode)node;
                for (int i = 0; length > 0; i++)
                {
                    Node child = page.ChildAt(i);
                    if (start >= child.Count)
                    {
                        start -= child.Count;
                        continue;
                    }

                    int take = Math.Min(length, child.Count - start);
                    AddSlice(parts, child, height - 1, start, take);
                    length -= take;
                    start = 0;
                }
            }

            /// <summary>Appends a subtree as a sequence of parts that will precede other elements.</summary>
            /// <param name="parts">The list to which the parts of the subtree are appended.</param>
            /// <param name="node">The nonempty subtree to append.</param>
            /// <param name="height">The height of <paramref name="node"/>, or zero for a leaf.</param>
            /// <remarks>
            /// Only nodes on the right edge of the subtree can be less than half full. The subtree
            /// remains a single part if every node on that edge is at least half full. Otherwise,
            /// the parts expose the children of underfilled index nodes and leave any underfilled
            /// leaf for <see cref="FinishLeaf"/> to combine with its neighbor.
            /// </remarks>
            private static void AddInteriorTree(List<TreePart> parts, Node node, int height)
            {
                int keepHeight = Math.Max(0, GetInteriorHeight(node, height));
                while (height > keepHeight)
                {
                    var page = (IndexNode)node;
                    height--;
                    for (int i = 0; i < page.NodeCount - 1; i++)
                        parts.Add(new TreePart(page.ChildAt(i), height));

                    node = page.ChildAt(page.NodeCount - 1);
                }

                parts.Add(new TreePart(node, height));
            }

            /// <summary>Finds the tallest subtree on the right edge that can precede another subtree unchanged.</summary>
            /// <param name="node">The root of the nonempty subtree to examine.</param>
            /// <param name="height">The height of <paramref name="node"/>, or zero for a leaf.</param>
            /// <returns>
            /// The height of the tallest such subtree, or <c>-1</c> if the rightmost leaf is less than
            /// half full. A result of <paramref name="height"/> means the entire subtree can be reused.
            /// </returns>
            /// <remarks>
            /// If the subtree is reused intact, every node on its right edge must be at least half full.
            /// An underfilled index node rules out reusing that node and any of its ancestors intact.
            /// </remarks>
            internal static int GetInteriorHeight(Node node, int height)
            {
                int keepHeight = height;
                Node edge = node;
                for (int level = height; edge is IndexNode page; level--)
                {
                    if (page.NodeCount < LeafNode.Capacity / 2)
                        keepHeight = level - 1;

                    edge = page.ChildAt(page.NodeCount - 1);
                }

                return edge.Count < LeafNode.Capacity / 2 ? -1 : keepHeight;
            }

            /// <summary>Replaces an index node in the list of parts with its children in order.</summary>
            /// <param name="parts">The list of parts to update.</param>
            /// <param name="index">The zero-based index of the part whose root is an index node.</param>
            private static void Open(List<TreePart> parts, int index)
            {
                TreePart part = parts[index];
                var page = (IndexNode)part.Root;
                parts[index] = new TreePart(page.ChildAt(0), part._height - 1);
                for (int i = 1; i < page.NodeCount; i++)
                    parts.Insert(index + i, new TreePart(page.ChildAt(i), part._height - 1));
            }

            /// <summary>Completes a leaf by combining adjacent slices as needed.</summary>
            /// <param name="parts">The list of parts to update in place.</param>
            /// <param name="index">The zero-based index of the leaf or leaf slice to complete.</param>
            /// <remarks>
            /// Only the last leaf may be less than half full. An underfilled leaf takes elements from
            /// the next part, exposing that part's first leaf if necessary. If only some elements are
            /// taken, the remaining slice is exactly half a leaf. A complete leaf that needs no elements
            /// from its neighbor can be reused.
            /// </remarks>
            private static void FinishLeaf(List<TreePart> parts, int index)
            {
                TreePart first = parts[index];
                int count = first._length;
                bool whole = count == first.Root.Count;
                if (whole && !NeedsNeighbor(parts, index, count, whole))
                    return;

                var leaf = new LeafNode();
                leaf.AppendSlice((LeafNode)first.Root, first._start, count);
                while (NeedsNeighbor(parts, index, count, whole))
                {
                    while (parts[index + 1]._height > 0)
                        Open(parts, index + 1);

                    TreePart next = parts[index + 1];
                    int take = count + next._length <= LeafNode.Capacity ? next._length : next._length - (LeafNode.Capacity / 2);
                    leaf.AppendSlice((LeafNode)next.Root, next._start, take);
                    count += take;
                    whole = false;
                    if (take < next._length)
                    {
                        parts[index + 1] = new TreePart(next.Root, 0, next._start + take, next._length - take);
                        break;
                    }

                    parts.RemoveAt(index + 1);
                }

                parts[index] = new TreePart(leaf, 0);
            }

            /// <summary>Determines whether to take elements from the next part to complete a leaf.</summary>
            /// <param name="parts">The parts being assembled in sequence order.</param>
            /// <param name="index">The zero-based index of the part being completed.</param>
            /// <param name="count">The number of elements accumulated for the leaf so far.</param>
            /// <param name="whole">
            /// <see langword="true"/> if the accumulated elements still represent a single complete leaf,
            /// or <see langword="false"/> if they include a slice or elements from multiple leaves.
            /// </param>
            /// <returns>
            /// <see langword="true"/> if a following part exists and the leaf is less than half full,
            /// or if two adjacent leaf parts fit together and at least one is partial or underfilled.
            /// Otherwise, <see langword="false"/>.
            /// </returns>
            private static bool NeedsNeighbor(List<TreePart> parts, int index, int count, bool whole)
            {
                if (index + 1 == parts.Count)
                    return false;
                if (count < LeafNode.Capacity / 2)
                    return true;

                TreePart next = parts[index + 1];
                return next._height == 0 && count + next._length <= LeafNode.Capacity
                    && (!whole || next._length != next.Root.Count || next._length < LeafNode.Capacity / 2);
            }

            /// <summary>Groups consecutive subtrees of the specified height under new parents.</summary>
            /// <param name="parts">
            /// The list of complete subtrees to update in place. Each subtree must have a height of
            /// at least <paramref name="height"/>. On return, each has a height greater than <paramref name="height"/>.
            /// </param>
            /// <param name="height">The height of the subtrees to group, or zero to group leaves.</param>
            /// <remarks>
            /// A parent followed by another node at its level must be at least half full. If a run is
            /// too short to fill that many child slots, the next taller subtree supplies more children.
            /// Taller subtrees that are not needed for this purpose remain intact.
            /// </remarks>
            private static void PackLevel(List<TreePart> parts, int height)
            {
                for (int start = 0; start < parts.Count;)
                {
                    if (parts[start]._height != height)
                    {
                        start++;
                        continue;
                    }

                    int end = start + 1;
                    while (end < parts.Count)
                    {
                        if (parts[end]._height == height)
                            end++;
                        else if (end - start < LeafNode.Capacity / 2)
                            Open(parts, end);
                        else
                            break;
                    }

                    bool hasSuccessor = end < parts.Count;
                    int write = start;
                    for (int read = start; read < end;)
                    {
                        int count = NodeRun.NextSize(end - read, hasSuccessor);
                        var parent = IndexNode.FromParts(parts, read, count);
                        parts[write++] = new TreePart(parent, height + 1);
                        read += count;
                    }

                    parts.RemoveRange(write, end - write);
                    start = write;
                }
            }
        }

        private abstract partial class Node
        {
            /// <summary>Locates the leaf and offset at which to insert a sequence.</summary>
            /// <param name="root">The root of the destination tree.</param>
            /// <param name="index">
            /// The zero-based index at which to insert the elements. The index must be between zero and
            /// <c>root.Count</c>, inclusive.
            /// </param>
            /// <returns>
            /// A tuple containing the insertion <c>leaf</c> and the zero-based <c>offset</c> within it.
            /// At a boundary between leaves, the result is the following leaf and zero. At the end of
            /// a nonempty tree, the result is the last leaf and its element count. For an empty tree,
            /// the result is <see langword="null"/> and zero.
            /// </returns>
            private static (LeafNode? leaf, int offset) GetSequenceInsertionPoint(Node root, int index)
            {
                if (root == Empty)
                    return (null, 0);

                int leafIndex = Math.Min(index, root.Count - 1);
                (LeafNode leaf, int offset) = root.GetLeafNode(leafIndex);
                return (leaf, offset + (index - leafIndex));
            }

            /// <summary>Inserts a prepared range into the destination tree at the specified index.</summary>
            /// <typeparam name="TBuffer">The type of storage for the elements at each end of the range.</typeparam>
            /// <param name="root">The root of the destination tree.</param>
            /// <param name="index">
            /// The zero-based index at which to insert the elements. The index must be between zero and
            /// <c>root.Count</c>, inclusive.
            /// </param>
            /// <param name="range">
            /// The prepared elements in source order. The insertion may reuse the range's leaves and
            /// overwrite its list of nodes.
            /// </param>
            /// <param name="destination">
            /// The insertion leaf, or <see langword="null"/> if the tree is empty.
            /// </param>
            /// <param name="offset">
            /// The zero-based insertion index in <paramref name="destination"/>, or zero if the tree is empty.
            /// </param>
            /// <returns>The root of the resulting tree, or <paramref name="root"/> if the range is empty.</returns>
            /// <remarks>
            /// The caller must ensure that the combined element count does not exceed <see cref="int.MaxValue"/>
            /// and that the insertion point is still valid after reading the source.
            /// </remarks>
            private static Node InsertSequence<TBuffer>(Node root, int index, ref PreparedRange<TBuffer> range, LeafNode? destination, int offset)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                Debug.Assert(index >= 0 && index <= root.Count, "The insertion index must be within the tree or at its end.");
                Debug.Assert(range.Count <= int.MaxValue - root.Count, "The combined element count must not exceed Int32.MaxValue.");
                if (range.Count == 0)
                    return root;

                if (destination == null)
                {
                    Debug.Assert(root == Empty && offset == 0, "An empty tree has no insertion leaf and a zero insertion offset.");
                    return LeafNode.FinishPacked(ref range);
                }

                int leafIndex = Math.Min(index, root.Count - 1);
                int leafEnd = index - offset + destination.Count;
                if (range.Count <= LeafNode.Capacity - destination.Count)
                {
                    LeafNode replacement = destination.InsertIntoLeaf(offset, ref range);
                    return root is IndexNode page ? page.ReplaceLeaf(leafIndex, replacement, range.Count) : replacement;
                }

                LeafNode.PrepareSplice(destination, offset, ref range, leafEnd < root.Count, out NodeRun leaves);
                if (root is IndexNode ancestor)
                    ancestor.SpliceLeaf(leafIndex, ref leaves, range.Count, hasSuccessor: false);

                return IndexNode.BuildRoot(ref leaves);
            }

            /// <summary>Inserts a snapshot of a builder's elements into a tree at the specified index.</summary>
            /// <param name="root">The destination root, which may belong to <paramref name="source"/>.</param>
            /// <param name="index">
            /// The zero-based index at which to insert the elements. The index must be between zero and
            /// <c>root.Count</c>, inclusive.
            /// </param>
            /// <param name="source">The builder whose elements to insert.</param>
            /// <returns>
            /// The root of the combined tree, or <paramref name="root"/> if the builder is empty.
            /// If the destination is empty, the result is the root of the snapshot.
            /// </returns>
            /// <exception cref="OverflowException">The combined count exceeds <see cref="int.MaxValue"/>.</exception>
            /// <remarks>
            /// Taking a snapshot can freeze writable nodes in <paramref name="source"/>. The combined
            /// count is checked first so that an overflow leaves those nodes writable.
            /// </remarks>
            private static Node InsertTree(Node root, int index, Builder source)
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
            private static Node InsertTree(Node root, int index, Node source)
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

                return TreePart.Splice(root, rootHeight, index, source, sourceHeight);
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
            /// <returns>The root of the concatenated tree.</returns>
            /// <remarks>
            /// If the join produces two nodes, a new root becomes their parent.
            /// </remarks>
            private static Node JoinRoots(Node left, int leftHeight, Node right, int rightHeight)
            {
                (Node root, Node? sibling) = Join(left, leftHeight, right, rightHeight);
                return sibling == null ? root : GrowRoot(root, sibling, freeze: false);
            }

            /// <summary>
            /// Concatenates two nonempty subtrees.
            /// </summary>
            /// <param name="left">The subtree whose elements come first.</param>
            /// <param name="leftHeight">The height of <paramref name="left"/>.</param>
            /// <param name="right">The subtree whose elements come last.</param>
            /// <param name="rightHeight">The height of <paramref name="right"/>.</param>
            /// <returns>
            /// A tuple containing the resulting nodes, <c>first</c> and <c>second</c>, in order.
            /// Each node has the height of the taller input. <c>second</c> is <see langword="null"/>
            /// if the result fits in a single node.
            /// </returns>
            /// <remarks>
            /// Only the rightmost node at each level may be less than half full. The join repairs any
            /// underfilled nodes on the right edge of <paramref name="left"/> that become interior nodes.
            /// </remarks>
            protected static (Node first, Node? second) Join(Node left, int leftHeight, Node right, int rightHeight)
            {
                Debug.Assert(left.Count > 0, "The left subtree must be nonempty.");
                Debug.Assert(right.Count > 0, "The right subtree must be nonempty.");

                if (leftHeight > rightHeight)
                    return ((IndexNode)left).JoinRight(leftHeight, right, rightHeight);
                if (rightHeight > leftHeight)
                    return ((IndexNode)right).JoinLeft(rightHeight, left, leftHeight);
                if (leftHeight == 0)
                    return LeafNode.JoinLeaves((LeafNode)left, (LeafNode)right);

                return IndexNode.JoinIndexes((IndexNode)left, (IndexNode)right, leftHeight);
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

            /// <summary>Appends a range of elements from the specified leaf to this leaf.</summary>
            /// <param name="source">The leaf containing the elements to copy.</param>
            /// <param name="start">The zero-based index at which the range starts in <paramref name="source"/>.</param>
            /// <param name="count">The number of elements to copy. The range must lie within <paramref name="source"/>.</param>
            /// <remarks>This leaf must be writable and have room for the entire range.</remarks>
            internal void AppendSlice(LeafNode source, int start, int count)
            {
                source._data.CopyTo(start, ref _data, _count, count);
                _count += count;
            }

            /// <summary>
            /// Creates a shallow copy of a range of elements in this leaf.
            /// </summary>
            /// <param name="index">The zero-based index at which the range starts.</param>
            /// <param name="count">The number of elements in the range. The range must lie within this leaf.</param>
            /// <returns>A new, writable leaf containing the copied elements in their original order.</returns>
            internal LeafNode GetRange(int index, int count)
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
            /// <summary>Attempts to insert a tree of the same height between two children of this node.</summary>
            /// <param name="index">
            /// The zero-based element index at which to insert the tree. The index must be greater than
            /// zero and less than <see cref="Count"/>.
            /// </param>
            /// <param name="source">The root of the tree to insert.</param>
            /// <param name="height">The height of both index nodes.</param>
            /// <returns>
            /// The root of the combined tree, or <see langword="null"/> if the insertion point falls
            /// within a child or the insertion would leave an interior node less than half full.
            /// Neither input is modified.
            /// </returns>
            /// <remarks>
            /// If all children fit in one node, the new root can contain the children of both inputs.
            /// Otherwise, a new root must hold the destination prefix, the entire source, and the
            /// destination suffix. In that case, both the prefix and the source root must be at least
            /// half full because each has a sibling to its right.
            /// </remarks>
            internal IndexNode? TrySpliceAtChildBoundary(int index, IndexNode source, int height)
            {
                int position = GetChildIndex(index);
                if (index != GetOffset(position))
                    return null;

                bool fitsInRoot = NodeCount + source.NodeCount <= _nodes.Length;
                int minimum = _nodes.Length / 2;
                if (!fitsInRoot && (position < minimum || source.NodeCount < minimum))
                    return null;

                // A splice within the root can expose the source's children. When the source
                // stays whole, its root must also meet the minimum interior occupancy.
                if (TreePart.GetInteriorHeight(source, height) < (fitsInRoot ? height - 1 : height))
                    return null;

                if (fitsInRoot)
                {
                    var result = new IndexNode();
                    result.AppendChildren(this, 0, position);
                    result.AppendChildren(source, 0, source.NodeCount);
                    result.AppendChildren(this, position, NodeCount);
                    return result;
                }

                // The prefix and source become interior pages. The suffix is still rightmost.
                var prefix = new IndexNode();
                prefix.AppendChildren(this, 0, position);
                var suffix = new IndexNode();
                suffix.AppendChildren(this, position, NodeCount);
                var root = new IndexNode(prefix, source);
                root.AppendChild(suffix);
                return root;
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

            /// <summary>Replaces the leaf containing the specified element with a sequence of leaves.</summary>
            /// <param name="index">
            /// The zero-based index of an element in the original leaf, relative to this subtree.
            /// For an append, this is the index of the last element before insertion.
            /// </param>
            /// <param name="run">
            /// On entry, the replacement leaves in order. On return, the nodes at this node's height
            /// that replace this subtree, including its unaffected elements.
            /// </param>
            /// <param name="addedCount">The number of elements added to the original leaf's contents.</param>
            /// <param name="hasSuccessor">
            /// <see langword="true"/> if another node follows this node at the same height, or
            /// <see langword="false"/> if this node is on the right edge of the tree.
            /// </param>
            /// <remarks>
            /// At each level, the replacement nodes take the place of one child. A single replacement
            /// requires only an update to that child and the affected counts and offsets. Multiple
            /// replacements are grouped with the unaffected siblings to form the next level.
            /// </remarks>
            internal void SpliceLeaf(int index, ref NodeRun run, int addedCount, bool hasSuccessor)
            {
                int position = GetChildIndex(index);
                if (_nodes[position] is IndexNode child)
                    child.SpliceLeaf(index - GetOffset(position), ref run, addedCount, hasSuccessor || position + 1 < NodeCount);

                if (run.Count == 1)
                    run.Set(0, ReplaceChild(position, run[0], addedCount));
                else
                    PackLevel(position, ref run, hasSuccessor);
            }

            /// <summary>Builds a tree from a nonempty sequence of nodes of equal height.</summary>
            /// <param name="run">
            /// The nodes in sequence order. As each level is built, its parents may overwrite the
            /// entries for their children.
            /// </param>
            /// <returns>
            /// The root of the resulting tree, or the original node if <paramref name="run"/> contains
            /// only one node on entry.
            /// </returns>
            /// <remarks>
            /// The run spans the entire level, so the last parent at each new level may be less than
            /// half full. All preceding parents are filled to capacity.
            /// </remarks>
            internal static Node BuildRoot(ref NodeRun run)
            {
                // Parents overwrite children already consumed. This also reuses the array of
                // references reserved for large inputs instead of allocating one for every level.
                while (run.Count > 1)
                {
                    if (run.Count == 2)
                        return new IndexNode(run[0], run[1]);

                    int write = 0;
                    for (int read = 0; read < run.Count;)
                    {
                        var parent = new IndexNode();
                        int count = Math.Min(LeafNode.Capacity, run.Count - read);
                        for (int i = 0; i < count; i++)
                            parent.AppendChild(run[read++]);

                        run.Set(write++, parent);
                    }

                    run.Truncate(write);
                }

                return run[0];
            }

            /// <summary>Groups replacement children and their unaffected siblings into index nodes.</summary>
            /// <param name="position">The zero-based index of the child to replace in this node.</param>
            /// <param name="run">
            /// On entry, the replacement nodes, each the same height as the original child. On return,
            /// the new sequence of parents. Each is at least half full, except that the last may be
            /// smaller if <paramref name="hasSuccessor"/> is <see langword="false"/>.
            /// </param>
            /// <param name="hasSuccessor">
            /// <see langword="true"/> if another node follows this node at the same height, or
            /// <see langword="false"/> if this node is on the right edge of the tree.
            /// </param>
            /// <remarks>
            /// A writable node can become the first parent. A frozen node can be reused only when
            /// its children are unchanged and in the same order.
            /// </remarks>
            private void PackLevel(int position, ref NodeRun run, bool hasSuccessor)
            {
                FixedArray8<Node> siblings = _nodes;
                int total = run.Count + NodeCount - 1;
                NodeRun parents = default;
                parents.Reserve(((total - 1) / siblings.Length) + 1);
                for (int start = 0; start < total;)
                {
                    int count = NodeRun.NextSize(total - start, hasSuccessor);
                    FixedArray8<Node> children = default;
                    bool unchanged = IsFrozen && NodeCount == count;
                    for (int i = 0; i < count; i++)
                    {
                        int slot = start + i;
                        Node child = slot < position ? siblings[slot]
                            : slot - position < run.Count ? run[slot - position]
                            : siblings[slot - run.Count + 1];
                        children[i] = child;
                        unchanged &= siblings[i] == child;
                    }

                    if (unchanged)
                    {
                        parents.Add(this);
                    }
                    else
                    {
                        IndexNode parent;
                        if (start == 0 && !IsFrozen)
                        {
                            parent = this;
                            parent._nodes = default;
                            parent._offsets = default;
                            parent._state = default;
                        }
                        else
                        {
                            parent = new IndexNode();
                        }

                        for (int i = 0; i < count; i++)
                            parent.AppendChild(children[i]);

                        parents.Add(parent);
                    }

                    start += count;
                }

                run = parents;
            }

            /// <summary>Replaces a single leaf and updates the counts and offsets along the path to it.</summary>
            /// <param name="index">
            /// The zero-based index of an element in the original leaf, relative to this subtree.
            /// For an append, this is the index of the last element before insertion.
            /// </param>
            /// <param name="replacement">The leaf containing the original elements and the inserted range.</param>
            /// <param name="addedCount">The number of elements inserted into the leaf.</param>
            /// <returns>The updated subtree root, which is this node if it is writable or a copy if it is frozen.</returns>
            internal IndexNode ReplaceLeaf(int index, LeafNode replacement, int addedCount)
            {
                int childIndex = GetChildIndex(index);
                Node child = _nodes[childIndex];
                Node updated = child is IndexNode page
                    ? page.ReplaceLeaf(index - GetOffset(childIndex), replacement, addedCount)
                    : replacement;
                return ReplaceChild(childIndex, updated, addedCount);
            }

            /// <summary>Replaces a child and adjusts the offsets of all subsequent children.</summary>
            /// <param name="childIndex">The zero-based index of the child to replace.</param>
            /// <param name="updated">The updated subtree, which must have the same height as the original child.</param>
            /// <param name="addedCount">The number of elements added to the subtree.</param>
            /// <returns>The updated subtree root, which is this node if it is writable or a copy if it is frozen.</returns>
            /// <remarks>
            /// A writable child may already contain the new elements. The caller supplies the increase
            /// in its count so the parent can be updated even when the child was modified in place.
            /// </remarks>
            private IndexNode ReplaceChild(int childIndex, Node updated, int addedCount)
            {
                IndexNode result = AsMutable();
                result._nodes[childIndex] = updated;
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
            internal static (Node first, Node? second) JoinIndexes(IndexNode left, IndexNode right, int height)
            {
                int leftLast = left.NodeCount - 1;
                Node leftChild = left._nodes[leftLast];
                Node rightChild = right._nodes[0];
                (Node boundary, Node? extra) = Join(leftChild, height - 1, rightChild, height - 1);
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
            internal (Node first, Node? second) JoinRight(int height, Node right, int rightHeight)
            {
                int last = NodeCount - 1;
                Node child = _nodes[last];
                (Node boundary, Node? extra) = Join(child, height - 1, right, rightHeight);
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
            internal (Node first, Node? second) JoinLeft(int height, Node left, int leftHeight)
            {
                (Node boundary, Node? extra) = Join(left, leftHeight, _nodes[0], height - 1);
                return JoinChildren(null, 0, boundary, extra, this, 1);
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

            /// <summary>Gets the child at the specified index.</summary>
            /// <param name="index">The zero-based child index, which must be less than <see cref="NodeCount"/>.</param>
            /// <returns>The child at <paramref name="index"/>.</returns>
            internal Node ChildAt(int index) => _nodes[index];

            /// <summary>Creates an index node whose children are the roots of consecutive tree parts.</summary>
            /// <param name="parts">The parts containing the complete subtrees to use as children.</param>
            /// <param name="start">The zero-based index of the first part to include.</param>
            /// <param name="count">The number of consecutive parts to include, from one through the node capacity.</param>
            /// <returns>A new, writable index node containing the selected children in order.</returns>
            /// <remarks>
            /// Each part must represent a complete subtree of the same height. Leaf slices must be
            /// assembled into complete leaves before their roots can be used as children.
            /// </remarks>
            internal static IndexNode FromParts(List<TreePart> parts, int start, int count)
            {
                var parent = new IndexNode();
                for (int i = 0; i < count; i++)
                    parent.AppendChild(parts[start + i].Root);

                return parent;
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
