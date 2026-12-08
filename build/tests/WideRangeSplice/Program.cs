// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.WideRangeSplice
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using System.Threading;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    internal static class Program
    {
        private static void Main()
        {
            // Use the runtime's default thread stack. StackOverflowException terminates this process.
            var thread = new Thread(CheckSplice);
            thread.Start();
            thread.Join();

            // A single temporary buffer of eight Chunk values would exceed this thread's stack.
            var removeThread = new Thread(CheckEmptyRemoval, 128 * 1024);
            removeThread.Start();
            removeThread.Join();

            // Box the enumerator before starting the worker so only MoveNext uses its small stack.
            var cursor = ((IEnumerable<WideElement>)ImmutableTreeList<WideElement>.Empty).GetEnumerator();
            var enumerationThread = new Thread(CheckEmptyEnumeration, 128 * 1024);
            enumerationThread.Start();
            enumerationThread.Join();

            void CheckEmptyEnumeration()
            {
                if (cursor.MoveNext())
                    throw new InvalidOperationException("An empty enumerator must return false.");
            }
        }

        private static void CheckEmptyRemoval()
        {
            var empty = ImmutableTreeList<Chunk>.Empty;
            if (!ReferenceEquals(empty, empty.RemoveRange(0, 0)))
                throw new InvalidOperationException("Removing an empty range must return the original empty list.");
        }

        private static void CheckSplice()
        {
            var original = new Chunk[9];
            for (int i = 0; i < original.Length; i++)
                original[i].Value = i;

            var list = ImmutableTreeList.CreateRange(original);
            var source = new Chunk[1];
            source[0].Value = -1;
            var inserted = list.InsertRange(3, source);
            if (inserted.Count != 10 || inserted[2].Value != 2 || inserted[3].Value != -1 || inserted[4].Value != 3)
                throw new InvalidOperationException("The immutable insertion lost its splice boundary.");

            var snapshot = ImmutableTreeList.CreateRange(new Chunk[7]);
            var builder = snapshot.ToBuilder();
            bool rejected = false;
            try
            {
                builder.AddRange(Items(editBuilder: true));
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }

            if (!rejected || builder.Count != 1 || builder[0].Value != -1)
                throw new InvalidOperationException("The failed append should preserve only the callback's edits.");

            builder.AddRange(Items(editBuilder: false));
            if (builder.Count != 26 || builder[0].Value != -1 || snapshot.Count != 7 || snapshot[0].Value != 0)
                throw new InvalidOperationException("The builder append lost its destination or changed the snapshot.");

            for (int i = 0; i < 25; i++)
            {
                if (builder[1 + i].Value != i)
                    throw new InvalidOperationException("The builder append misplaced a buffered value.");
            }

            // The prefix fills the first leaf. Reuse its buffer to repack the next full leaf
            // with the one remaining source element and the original leaf's last element.
            builder.InsertRange(7, Items(editBuilder: false, count: 10));
            if (builder.Count != 36 || builder[6].Value != 5 || builder[17].Value != 6)
                throw new InvalidOperationException("The interior insertion lost a destination element.");

            for (int i = 0; i < 10; i++)
            {
                if (builder[7 + i].Value != i)
                    throw new InvalidOperationException("The interior insertion misplaced a buffered value.");
            }

            IEnumerable<Chunk> Items(bool editBuilder, int count = 25)
            {
                if (editBuilder)
                {
                    builder.Clear();
                    builder.AddRange(source);
                }

                for (int i = 0; i < count; i++)
                    yield return new Chunk { Value = i };
            }
        }

        [StructLayout(LayoutKind.Sequential, Size = 32768)]
        private struct Chunk
        {
            internal int Value;
        }

        [StructLayout(LayoutKind.Sequential, Size = 80 * 1024)]
        private struct WideElement
        {
        }
    }
}
