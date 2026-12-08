// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections.Generic;

    public partial class ImmutableTreeList<T>
    {
        /// <summary>A contiguous leaf slice or a complete subtree on either side of a splice boundary.</summary>
        private readonly partial struct TreePart
        {
            internal readonly Node Root;
            private readonly int _height;

            // Only leaves carry an item slice. Both bounds fit in a byte for every supported T.
            private readonly byte _start;
            private readonly byte _length;

            internal TreePart(Node root, int height)
                : this(root, height, 0, root.Count)
            {
            }

            private TreePart(Node root, int height, int start, int length)
            {
                Root = root;
                _height = height;
                _start = (byte)start;
                _length = height == 0 ? (byte)length : (byte)0;
            }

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

            /// <summary>Packs a nonempty sequence of leaf slices and subtrees into a tree.</summary>
            /// <param name="parts">The parts in result order. Packing updates this list in place.</param>
            /// <returns>The root of the resulting tree.</returns>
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

            /// <summary>Appends a nonempty range as complete subtrees and leaf slices in sequence order.</summary>
            /// <param name="parts">The list to append the selected parts to.</param>
            /// <param name="node">The subtree containing the range.</param>
            /// <param name="height">The height of <paramref name="node"/>, measured from the leaves.</param>
            /// <param name="start">The zero-based start of the range within <paramref name="node"/>.</param>
            /// <param name="length">The positive number of items to include.</param>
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

            // Only the input's right spine (including its root) may be too small for an
            // interior position. Preserve the whole subtree if every page on that spine fits.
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

            // Finds the height of the largest rightmost subtree that can precede another
            // subtree. A short last leaf must be rebalanced before it can move inside.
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

            private static void Open(List<TreePart> parts, int index)
            {
                TreePart part = parts[index];
                var page = (IndexNode)part.Root;
                parts[index] = new TreePart(page.ChildAt(0), part._height - 1);
                for (int i = 1; i < page.NodeCount; i++)
                    parts.Insert(index + i, new TreePart(page.ChildAt(i), part._height - 1));
            }

            // Merge consecutive slices before allocating a replacement. If the next leaf supplies
            // only part of its data, leave at least four items in its remaining slice.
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
            internal static (LeafNode? leaf, int offset) GetSequenceInsertionPoint(Node root, int index)
            {
                if (root == Empty)
                    return (null, 0);

                int leafIndex = Math.Min(index, root.Count - 1);
                (LeafNode leaf, int offset) = root.GetLeafNode(leafIndex);
                return (leaf, offset + (index - leafIndex));
            }

            internal static Node InsertSequence<TBuffer>(Node root, int index, ref PreparedRange<TBuffer> range, LeafNode? destination, int offset)
                where TBuffer : struct, IRangeBuffer<TBuffer>
            {
                // A source callback may have changed the builder's count while reading the range.
                if (index > root.Count)
                    throw new ArgumentOutOfRangeException();
                if (range.Count == 0)
                    return root;

                _ = checked(root.Count + range.Count);
                if (root == Empty)
                {
                    if (range.PrefixCount == 0)
                        return LeafNode.FinishPacked(ref range);

                    LeafNode.PrepareSplice(null, 0, ref range, false, out NodeRun initial);
                    return IndexNode.BuildRoot(ref initial);
                }

                int leafIndex = Math.Min(index, root.Count - 1);
                if (destination == null)
                {
                    (destination, offset) = root.GetLeafNode(leafIndex);
                    offset += index - leafIndex;
                }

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

                return TreePart.Splice(root, rootHeight, index, source, sourceHeight);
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

            private static Node JoinRoots(Node left, int leftHeight, Node right, int rightHeight)
            {
                (Node root, Node? sibling) = Join(left, leftHeight, right, rightHeight);
                return sibling == null ? root : GrowRoot(root, sibling, freeze: false);
            }

            // Both results have the taller operand's height. Only the rightmost node at each
            // level can be under half full, so joining must repair the old tail of the left tree.
            protected static (Node first, Node? second) Join(Node left, int leftHeight, Node right, int rightHeight)
            {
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

            internal void AppendSlice(LeafNode source, int start, int count)
            {
                source._data.CopyTo(start, ref _data, _count, count);
                _count += count;
            }

            /// <summary>Copies a contiguous segment of this leaf into a new leaf.</summary>
            /// <param name="index">The zero-based start of the segment within this leaf.</param>
            /// <param name="count">The number of items to copy from the segment.</param>
            /// <returns>A new leaf containing the selected items in order.</returns>
            internal LeafNode CopySegment(int index, int count)
            {
                var leaf = new LeafNode { _count = count };
                _data.CopyTo(index, ref leaf._data, 0, count);
                return leaf;
            }
        }

        private sealed partial class IndexNode
        {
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

            private void AppendChildren(IndexNode source, int start, int end)
            {
                for (int i = start; i < end; i++)
                    AppendChild(source._nodes[i]);
            }

            // At each height the run replaces one child. Keep the unaffected siblings and allocate
            // only the pages that will be children at the next height.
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

            internal IndexNode ReplaceLeaf(int index, LeafNode replacement, int addedCount)
            {
                int childIndex = GetChildIndex(index);
                Node child = _nodes[childIndex];
                Node updated = child is IndexNode page
                    ? page.ReplaceLeaf(index - GetOffset(childIndex), replacement, addedCount)
                    : replacement;
                return ReplaceChild(childIndex, updated, addedCount);
            }

            private IndexNode ReplaceChild(int childIndex, Node updated, int addedCount)
            {
                IndexNode result = AsMutable();
                result._nodes[childIndex] = updated;
                result._state.Count += addedCount;
                if (childIndex + 1 < result._state.NodeCount)
                    result.AdjustOffsets(childIndex + 1, addedCount);

                return result;
            }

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

            internal (Node first, Node? second) JoinLeft(int height, Node left, int leftHeight)
            {
                (Node boundary, Node? extra) = Join(left, leftHeight, _nodes[0], height - 1);
                return JoinChildren(null, 0, boundary, extra, this, 1);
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

            internal Node ChildAt(int index) => _nodes[index];

            internal static IndexNode FromParts(List<TreePart> parts, int start, int count)
            {
                var parent = new IndexNode();
                for (int i = 0; i < count; i++)
                    parent.AppendChild(parts[start + i].Root);

                return parent;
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
