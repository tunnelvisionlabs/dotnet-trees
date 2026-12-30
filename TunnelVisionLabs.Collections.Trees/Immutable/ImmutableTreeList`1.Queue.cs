// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Diagnostics;

    public partial class ImmutableTreeList<T>
    {
        // The enqueue tree is packed in input order. In the dequeue tree only the root
        // and its path of last children have their slots reversed. Each other subtree
        // stays in input order until it becomes the last child of a reversed page.
        private abstract partial class Node
        {
            ISequenceRoot ISequenceRoot.TransferAndDequeue(out T value) => TransferAndDequeue(out value);

            ISequenceRoot ISequenceRoot.Dequeue(out T value)
            {
                if (this is IndexNode page)
                {
                    // Removing the last child of a two-child root promotes an untouched
                    // subtree. Skip any unary levels before reversing its first path.
                    if (page.NodeCount == 2 && page.ChildAt(1).Count == 1)
                    {
                        value = PeekLast();
                        return CollapseRoot(page.FirstChild).PrepareForDequeue();
                    }

                    return page.DequeueFromPage(out value);
                }

                if (this is LeafNode leaf)
                    return leaf.DequeueFromLeaf(out value);

                throw new InvalidOperationException();
            }

            void ISequenceRoot.ValidateDequeue(ValidationRules rules)
            {
                Debug.Assert(this is not IndexNode root || root.NodeCount > 1, "A unary root must be collapsed.");
                Node current = this;
                while (current is IndexNode page)
                {
                    Debug.Assert(page.IsFrozen && page.NodeCount > 0, "A published page is frozen and nonempty.");
                    page.ValidatePage(rules, null);
                    for (int i = 0; i < page.NodeCount - 1; i++)
                    {
                        Node child = page.ChildAt(i);
                        Debug.Assert(child.Count > 0 && GetHeight(child) == GetHeight(page) - 1, "Children are nonempty and of equal height.");

                        // The next subtree in enqueue order is now in the preceding slot.
                        child.Validate(rules, i == 0 ? null : page.ChildAt(i - 1));
                    }

                    current = page.ChildAt(page.NodeCount - 1);
                    Debug.Assert(current.Count > 0 && GetHeight(current) == GetHeight(page) - 1, "The prepared child preserves its height.");
                }

                Debug.Assert(current.IsFrozen, "The published leaf must be frozen.");
                current.Validate(rules, null);
            }

            /// <summary>Reverses the path to the oldest item in an untouched subtree.</summary>
            /// <returns>The subtree ready to be read from its last leaf.</returns>
            internal Node PrepareForDequeue()
            {
                if (Count == 1)
                    return this;

                if (this is IndexNode page)
                    return page.ReverseForDequeue(page.FirstChild.PrepareForDequeue(), removed: 0);

                return ((LeafNode)this).ReverseForDequeue(removeFirst: false);
            }

            // Fuse the first removal with reversal so the path is copied only once.
            private Node TransferAndDequeue(out T value)
            {
                if (this is IndexNode page)
                {
                    Debug.Assert(page.FirstChild.Count > 1, "The first child on the packed enqueue path is full.");
                    return page.ReverseForDequeue(page.FirstChild.TransferAndDequeue(out value), removed: 1);
                }

                if (this is not LeafNode leaf)
                    throw new InvalidOperationException();

                value = leaf.GetItemReference(0);
                return leaf.Count == 1 ? Empty : leaf.ReverseForDequeue(removeFirst: true);
            }
        }

        private sealed partial class LeafNode
        {
            /// <summary>Copies a forward leaf into dequeue order without changing the source.</summary>
            /// <param name="removeFirst">Whether the caller has already consumed the first item.</param>
            /// <returns>The frozen leaf with the next item at the end.</returns>
            internal LeafNode ReverseForDequeue(bool removeFirst)
            {
                var result = new LeafNode();
                _data.CopyReversedTailTo(ref result._data, _count);
                if (!removeFirst)
                    result._data[_count - 1] = GetItemReference(0);

                result._count = removeFirst ? _count - 1 : _count;
                result._frozen = true;
                return result;
            }

            /// <summary>Removes the last item of a reversed leaf.</summary>
            /// <param name="value">Receives the removed item.</param>
            /// <returns>The remaining frozen leaf or the empty root.</returns>
            internal Node DequeueFromLeaf(out T value)
            {
                value = GetItemReference(_count - 1);
                return _count == 1 ? Empty : RemoveLast(freeze: true);
            }
        }

        private sealed partial class IndexNode
        {
            /// <summary>Reverses a packed page, sharing every child except the prepared path.</summary>
            /// <param name="prepared">The original first child, prepared for dequeue.</param>
            /// <param name="removed">One for the initial removal, or zero for a later reversal.</param>
            /// <returns>A frozen page with the prepared child in its last slot.</returns>
            internal IndexNode ReverseForDequeue(Node prepared, int removed)
            {
                int count = NodeCount;
                Debug.Assert(IsFrozen && prepared.IsFrozen, "Reversal shares only frozen subtrees.");
                Debug.Assert(prepared.Count == FirstChild.Count - removed, "Only the first path may lose an item.");
#if DEBUG
                for (int i = 1; i < count - 1; i++)
                    Debug.Assert(_nodes[i].Count == FirstChild.Count, "Only the last child of a packed page can be short.");
#endif

                var result = new IndexNode();
                _nodes.CopyReversedTailTo(ref result._nodes, count);
                result._nodes[count - 1] = prepared;
                result._offsets = _offsets;
                result._state = _state;
                result._state.Count -= removed;

                // Only the original last child can be short. Moving it to the front shifts
                // every nonzero offset by the same amount. The removal is now in the last
                // child, so it changes no offsets. Equal widths also preserve the routing shift.
                int delta = _nodes[count - 1].Count - FirstChild.Count;
                if (delta != 0)
                {
                    result._state.Frozen = false;
                    result.AdjustOffsets(1, delta);
                    result.FreezeAfterChildren();
                }

                return result;
            }

            /// <summary>Removes the oldest item without rebalancing the last path.</summary>
            /// <param name="value">Receives the removed item.</param>
            /// <returns>The frozen page with the next path prepared for dequeue.</returns>
            internal IndexNode DequeueFromPage(out T value)
            {
                Debug.Assert(Count > 1, "The parent handles a child with a single item.");
                int slot = NodeCount - 1;
                Node last = _nodes[slot];
                var result = new IndexNode(this);
                if (last.Count == 1)
                {
                    value = last.FirstLeaf!.GetItemReference(0);
                    result._nodes[slot] = null!;
                    result._state.NodeCount = slot;
                    result.SetOffset(slot, 0);
                    result._nodes[slot - 1] = _nodes[slot - 1].PrepareForDequeue();
                }
                else
                {
                    result._nodes[slot] = last is IndexNode page
                        ? page.DequeueFromPage(out value)
                        : ((LeafNode)last).DequeueFromLeaf(out value);
                }

                result._state.Count--;
                result.FreezeAfterChildren();
                return result;
            }
        }
    }
}
