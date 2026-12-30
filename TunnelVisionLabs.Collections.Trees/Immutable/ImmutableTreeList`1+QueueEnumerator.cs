// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    public partial class ImmutableTreeList<T>
    {
        /// <summary>Enumerates a frozen pair of queue roots in first-in, first-out order.</summary>
        internal struct QueueEnumerator
        {
            private readonly Node _enqueue;
            private readonly Node _dequeue;
            private IndexNode? _parent;
            private LeafNode? _leaf;

            // The number of items through the cached leaf, across both trees.
            private int _next;
            private int _slot;
            private int _slotStep;
            private int _offset;
            private int _step;

            /// <summary>Initializes a new instance of the <see cref="QueueEnumerator"/> struct.</summary>
            /// <param name="enqueue">The newer items in enqueue order.</param>
            /// <param name="dequeue">The older items with a reversed path to the front.</param>
            internal QueueEnumerator(ISequenceRoot enqueue, ISequenceRoot dequeue)
            {
                _enqueue = (Node)enqueue;
                _dequeue = (Node)dequeue;
            }

            /// <summary>Gets the current item in dequeue order.</summary>
            /// <value>The last item visited, or the default value of <typeparamref name="T"/> before the first move.</value>
            internal readonly T Current => _leaf is LeafNode leaf ? leaf.GetItemReference(_offset) : default!;

            /// <summary>Advances to the next item in dequeue order.</summary>
            /// <returns><see langword="true"/> if another item was found, otherwise <see langword="false"/>.</returns>
            internal bool MoveNext()
            {
                int offset = _offset + _step;
                if (_leaf is LeafNode leaf && (uint)offset < (uint)leaf.Count)
                {
                    _offset = offset;
                    return true;
                }

                return MoveToNextLeaf();
            }

            /// <summary>Returns to the position before the first item in the snapshot.</summary>
            internal void Reset()
            {
                this = new QueueEnumerator(_enqueue, _dequeue);
            }

            private bool MoveToNextLeaf()
            {
                if (_dequeue == null)
                    return false;

                // Only the first leaf of the dequeue tree is reversed. Its siblings
                // are visited in descending slot order but read in ascending item order.
                int slot = _slot + _slotStep;
                if (_parent is IndexNode parent && (uint)slot < (uint)parent.NodeCount)
                {
                    _slot = slot;
                    _leaf = (LeafNode)parent.ChildAt(slot);
                }
                else if (_next < _dequeue.Count)
                {
                    _leaf = _dequeue is LeafNode leaf
                        ? leaf
                        : ((IndexNode)_dequeue).LocateDequeueLeaf(_next, out _parent, out _slot, out _slotStep);
                }
                else
                {
                    int index = _next - _dequeue.Count;
                    if (index == _enqueue.Count)
                        return false;

                    _parent = null;
                    _slotStep = 1;
                    _leaf = _enqueue is LeafNode leaf
                        ? leaf
                        : ((IndexNode)_enqueue).LocateLeaf(index, out _, out _parent, out _slot);
                }

                bool backwards = _next == 0 && _dequeue.Count != 0;
                _step = backwards ? -1 : 1;
                _offset = backwards ? _leaf.Count - 1 : 0;
                _next += _leaf.Count;
                return true;
            }
        }

        private sealed partial class IndexNode
        {
            /// <summary>Finds a leaf by its starting position in dequeue order.</summary>
            /// <param name="index">The zero-based position of the next item in the dequeue tree.</param>
            /// <param name="parent">Receives the parent of the leaf.</param>
            /// <param name="slot">Receives the position of the leaf in its parent.</param>
            /// <param name="slotStep">Receives the direction in which to visit sibling leaves.</param>
            /// <returns>The leaf starting at the requested position.</returns>
            internal LeafNode LocateDequeueLeaf(int index, out IndexNode parent, out int slot, out int slotStep)
            {
                parent = this;
                while (true)
                {
                    slot = parent.GetChildIndex(parent.Count - 1 - index);
                    Node child = parent._nodes[slot];
                    if (child is LeafNode leaf)
                    {
                        slotStep = -1;
                        return leaf;
                    }

                    // The last child comes first in FIFO order, so its index is unchanged.
                    // Leaving that path enters an untouched, forward subtree. Skip the
                    // items in higher slots and use normal list routing from here on.
                    if (slot != parent.NodeCount - 1)
                    {
                        index -= parent.Count - parent.GetOffset(slot + 1);
                        slotStep = 1;
                        return ((IndexNode)child).LocateLeaf(index, out _, out parent, out slot);
                    }

                    parent = (IndexNode)child;
                }
            }
        }
    }
}
