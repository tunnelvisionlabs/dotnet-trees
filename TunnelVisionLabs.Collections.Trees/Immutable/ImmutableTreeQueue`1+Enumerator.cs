// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Immutable
{
    using System;
    using System.Collections;
    using System.Collections.Generic;

    public partial class ImmutableTreeQueue<T>
    {
        public struct Enumerator : IEnumerator<T>
        {
            private ImmutableTreeList<T>.QueueEnumerator _enumerator;

            /// <summary>Initializes a new instance of the <see cref="Enumerator"/> struct for a queue snapshot.</summary>
            /// <param name="enqueue">The newer items in enqueue order.</param>
            /// <param name="dequeue">The older items with a reversed path to the front.</param>
            internal Enumerator(ImmutableTreeList<T>.ISequenceRoot enqueue, ImmutableTreeList<T>.ISequenceRoot dequeue)
            {
                _enumerator = new ImmutableTreeList<T>.QueueEnumerator(enqueue, dequeue);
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
