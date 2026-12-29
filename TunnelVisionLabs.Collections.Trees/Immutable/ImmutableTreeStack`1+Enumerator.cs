// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;

    public partial class ImmutableTreeStack<T>
    {
        public struct Enumerator : IEnumerator<T>
        {
            private ImmutableTreeList<T>.ReverseEnumerator _enumerator;

            /// <summary>Initializes a new instance of the <see cref="Enumerator"/> struct for a stack snapshot.</summary>
            /// <param name="root">The root of the stack snapshot.</param>
            internal Enumerator(ImmutableTreeList<T>.ISequenceRoot root)
            {
                _enumerator = new ImmutableTreeList<T>.ReverseEnumerator(root);
            }

            public T Current => _enumerator.Current;

            object? IEnumerator.Current => _enumerator.Current;

            public bool MoveNext() => _enumerator.MoveNext();

            void IDisposable.Dispose()
            {
            }

            void IEnumerator.Reset() => InternalReset();

            internal void InternalReset() => _enumerator.Reset();
        }
    }
}
