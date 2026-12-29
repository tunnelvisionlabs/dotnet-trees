// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Diagnostics;

    public partial class ImmutableTreeList<T>
    {
        public struct Enumerator : IEnumerator<T>
        {
            private readonly Node _root;
            private readonly TreeSpan _span;

            private readonly Builder? _builder;
            private readonly int _version;

            /// <summary>
            /// The zero-based index in the list, -1 before the first element, or
            /// <see cref="int.MinValue"/> after the end of the range.
            /// </summary>
            private int _index;

            /// <summary>The leaf used to advance through the range, or <see langword="null"/> if none is cached.</summary>
            private LeafNode? _leafNode;

            /// <summary>
            /// The parent of <see cref="_leafNode"/>, or <see langword="null"/> if the parent is not cached.
            /// </summary>
            private IndexNode? _leafParent;

            /// <summary>
            /// The zero-based position of <see cref="_leafNode"/> among its siblings.
            /// This value is used only when <see cref="_leafParent"/> is set.
            /// </summary>
            private short _leafSlot;

            /// <summary>The zero-based offset within the leaf, or -1 before advancing to its first element.</summary>
            private short _leafIndex;

            private T _current;

            /// <summary>Initializes a new instance of the <see cref="Enumerator"/> struct for a queue or stack snapshot.</summary>
            /// <param name="root">The frozen root, implemented by the list's private node type.</param>
            internal Enumerator(ISequenceRoot root)
                : this((Node)root, builder: null)
            {
            }

            internal Enumerator(ImmutableTreeList<T> list, Builder? builder = null)
                : this(list._root, builder)
            {
            }

            internal Enumerator(ImmutableTreeList<T> list, TreeSpan span, Builder? builder)
                : this(list._root, span, builder)
            {
            }

            private Enumerator(Node root, Builder? builder)
                : this(root, root.Span, builder)
            {
            }

            private Enumerator(Node root, TreeSpan span, Builder? builder)
            {
                _root = root;
                _span = span;
                _builder = builder;
                _version = builder?.Version ?? 0;
                _index = -1;
                _leafNode = null;
                _leafParent = null;
                _leafSlot = 0;
                _leafIndex = -1;
                _current = default!;
            }

            public T Current => _current;

            object? IEnumerator.Current => Current;

            public void Dispose()
            {
            }

            /// <summary>Advances the enumerator to the next element in the range.</summary>
            /// <returns>
            /// <see langword="true"/> if the enumerator advanced to the next element, or
            /// <see langword="false"/> if it has passed the end of the range.
            /// </returns>
            /// <exception cref="InvalidOperationException">
            /// The underlying builder has been modified since the enumerator was created.
            /// </exception>
            public bool MoveNext()
            {
                if (_builder != null && _builder.Version != _version)
                    throw new InvalidOperationException();

                int next = _index + 1;
                int leafIndex = _leafIndex + 1;
                if (_leafNode is LeafNode leaf && (uint)next < (uint)_span.EndExclusive && leafIndex < leaf.Count)
                {
                    _index = next;
                    _leafIndex = (short)leafIndex;
                    _current = leaf[leafIndex];
                    return true;
                }

                return MoveNextBoundary();
            }

            /// <summary>Starts enumeration, advances to another leaf, or detects the end of the range.</summary>
            /// <returns>
            /// <see langword="true"/> if <see cref="Current"/> was set to the next element, or
            /// <see langword="false"/> if no elements remain. In the latter case, <see cref="Current"/>
            /// retains its previous value.
            /// </returns>
            /// <remarks>
            /// <see cref="MoveNext"/> checks the builder's version and handles advances within a leaf.
            /// The first lookup needs only the leaf. Once enumeration crosses a leaf boundary, the
            /// enumerator caches the parent so it can reach sibling leaves without searching from the root.
            /// </remarks>
            private bool MoveNextBoundary()
            {
                if (_index < -1)
                {
                    // Past the end of the list.
                    return false;
                }

                if (_index == -1)
                {
                    if (_span.IsEmpty)
                    {
                        _index = int.MinValue;
                        return false;
                    }

                    (LeafNode leaf, int offset) = _root.GetLeafNode(_span.Start);
                    _leafNode = leaf;

                    // Position both indices just before the first element. The common path below advances them.
                    _index = _span.Start - 1;
                    _leafIndex = (short)(offset - 1);
                }
                else if (_leafIndex == _leafNode!.Count - 1)
                {
                    if (_index == _root.Count - 1)
                    {
                        _leafNode = null;
                        _leafParent = null;
                        _leafIndex = -1;
                    }
                    else
                    {
                        LeafNode? sibling = _leafParent?.NextLeaf(ref _leafSlot);
                        if (sibling != null)
                        {
                            _leafNode = sibling;
                            _leafIndex = -1;
                        }
                        else
                        {
                            LocateLeaf(_index + 1);
                            _leafIndex--;
                        }
                    }
                }

                _index++;
                if (_index == _span.EndExclusive)
                {
                    _index = int.MinValue;
                    return false;
                }

                // Copy directly from the leaf so this frame does not reserve a value-sized return buffer.
                _leafIndex++;
                _current = _leafNode!.GetItemReference(_leafIndex);
                return true;
            }

            /// <summary>Sets the enumerator to its initial position before the first element in the range.</summary>
            /// <exception cref="InvalidOperationException">
            /// The underlying builder has been modified since the enumerator was created.
            /// </exception>
            public void Reset()
            {
                if (_builder != null && _builder.Version != _version)
                    throw new InvalidOperationException();

                _leafNode = null;
                _leafParent = null;
                _index = -1;
                _leafIndex = -1;
                _current = default!;
            }

            /// <summary>Caches the leaf containing the specified element and the element's offset within the leaf.</summary>
            /// <param name="index">The zero-based index in the list of the first element in the next leaf.</param>
            /// <remarks>
            /// The caller has reached the end of a leaf and determined that another element follows.
            /// The tree therefore has at least two leaves, so its root must be an <see cref="IndexNode"/>.
            /// The enumerator records the next leaf's parent and its position among its siblings.
            /// The list index and <see cref="Current"/> remain unchanged.
            /// </remarks>
            private void LocateLeaf(int index)
            {
                Debug.Assert(_root is IndexNode, "A tree with more than one leaf must have an index node as its root.");
                _leafNode = ((IndexNode)_root).LocateLeaf(index, out int offset, out _leafParent, out int slot);
                _leafIndex = (short)offset;
                _leafSlot = (short)slot;
            }
        }
    }
}
