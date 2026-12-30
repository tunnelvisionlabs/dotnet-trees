// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    public partial class ImmutableTreeList<T>
    {
        /// <summary>Enumerates a frozen stack snapshot from the last element to the first.</summary>
        internal struct ReverseEnumerator
        {
            private readonly Node _root;
            private IndexNode? _parent;
            private LeafNode? _leaf;

            // Number of items preceding the cached leaf, or the full count before the first move.
            private int _beforeLeaf;
            private int _slot;
            private int _offset;

            /// <summary>Initializes a new instance of the <see cref="ReverseEnumerator"/> struct.</summary>
            /// <param name="root">The frozen root in push order.</param>
            internal ReverseEnumerator(ISequenceRoot root)
            {
                _root = (Node)root;
                _beforeLeaf = _root.Count;
            }

            /// <summary>Gets the current element in pop order.</summary>
            /// <value>The last element visited, or the default value of <typeparamref name="T"/> before the first move.</value>
            internal readonly T Current => _leaf is LeafNode leaf ? leaf.GetItemReference(_offset) : default!;

            /// <summary>Advances to the next element in pop order.</summary>
            /// <returns><see langword="true"/> if another element was found, otherwise <see langword="false"/>.</returns>
            internal bool MoveNext()
            {
                if (_offset == 0)
                    return MoveToPreviousLeaf();

                _offset--;
                return true;
            }

            /// <summary>Resets the enumerator to its position before the first move.</summary>
            internal void Reset()
            {
                _parent = null;
                _leaf = null;
                _beforeLeaf = _root?.Count ?? 0;
                _slot = 0;
                _offset = 0;
            }

            private bool MoveToPreviousLeaf()
            {
                // Keep the last leaf and offset so Current remains valid after the scan.
                if (_beforeLeaf == 0)
                    return false;

                // A positive slot always has a cached parent and a preceding sibling.
                if (_slot > 0)
                    _leaf = (LeafNode)_parent!.ChildAt(--_slot);
                else if (_root is LeafNode leaf)
                    _leaf = leaf;
                else
                    _leaf = ((IndexNode)_root).LocateLeaf(_beforeLeaf - 1, out _, out _parent, out _slot);

                _beforeLeaf -= _leaf.Count;
                _offset = _leaf.Count - 1;
                return true;
            }
        }
    }
}
