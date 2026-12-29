// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.WideRangeSplice
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using System.Runtime.Versioning;
    using System.Threading;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    internal static class Program
    {
        private static void Main(string[] args)
        {
            // The validator also runs this helper with a portable library in place of the default asset.
            string libraryTarget = typeof(ImmutableTreeList<>).Assembly.GetCustomAttribute<TargetFrameworkAttribute>()!.FrameworkName;
            if (args.Length > 0 && args[0] != libraryTarget)
                throw new InvalidOperationException($"Expected the {args[0]} tree library, but loaded {libraryTarget}.");

            // Use the runtime's default thread stack. StackOverflowException terminates this process.
            var thread = new Thread(CheckSplice);
            thread.Start();
            thread.Join();

            var filterThread = new Thread(CheckWideFiltering);
            filterThread.Start();
            filterThread.Join();

            // Measure the stack distance on a roomy thread so an extra copy is an assertion failure.
            var predicateThread = new Thread(CheckWidePredicateRemoval, 8 * 1024 * 1024);
            predicateThread.Start();
            predicateThread.Join();

            // A single temporary buffer of eight Chunk values would exceed this thread's stack.
            var removeThread = new Thread(CheckEmptyRemoval, 128 * 1024);
            removeThread.Start();
            removeThread.Join();

            // Box the enumerator before starting the worker so only MoveNext uses its small stack.
            var cursor = ((IEnumerable<WideElement>)ImmutableTreeList<WideElement>.Empty).GetEnumerator();
            var enumerationThread = new Thread(CheckEmptyEnumeration, 128 * 1024);
            enumerationThread.Start();
            enumerationThread.Join();

            // Construct the wide values on a roomy stack so the small-stack worker measures only the copy.
            var copyThread = new Thread(CheckWideCopies, 32 * 1024 * 1024);
            copyThread.Start();
            copyThread.Join();

            var reversalThread = new Thread(CheckWideReversal, 32 * 1024 * 1024);
            reversalThread.Start();
            reversalThread.Join();

            var sortThread = new Thread(CheckWideSorting, 32 * 1024 * 1024);
            sortThread.Start();
            sortThread.Join();
            CheckLargeSortRange();
#if NET5_0_OR_GREATER
            InterfaceArrayCopy.Check();
#endif

            void CheckEmptyEnumeration()
            {
                if (cursor.MoveNext())
                    throw new InvalidOperationException("An empty enumerator must return false.");
            }
        }

        private static void CheckWideCopies()
        {
            var empty = ImmutableTreeList<WideElement>.Empty;
            var one = empty.Add(new WideElement { Tag = 123 });
            var destination = new object[1];
            foreach (ICollection collection in new ICollection[] { empty, empty.ToBuilder(), one, one.ToBuilder() })
            {
                destination[0] = string.Empty;
                collection.CopyTo(destination, 0);
                if (collection.Count == 0 ? !ReferenceEquals(destination[0], string.Empty) : ((WideElement)destination[0]).Tag != 123)
                    throw new InvalidOperationException("Copying to an object array must not require an array of the value type.");
            }

            var boxed = new ValueType[1];
            foreach (ICollection source in new ICollection[] { one, one.ToBuilder() })
            {
                boxed[0] = 0;
                source.CopyTo(boxed, 0);
                if (((WideElement)boxed[0]).Tag != 123)
                    throw new InvalidOperationException("A wide value must also copy to a ValueType array.");
            }

#if NET5_0_OR_GREATER
            // Exercise multiple index levels on the cold small-stack call.
            var values = new BoxedElement[65];
            for (int i = 0; i < values.Length; i++)
                values[i].Tag = i;

            ICollection builder = ImmutableTreeList.CreateRange(values).ToBuilder();
            var boxes = new object[values.Length];
            var thread = new Thread(() => builder.CopyTo(boxes, 0), 64 * 1024);
            thread.Start();
            thread.Join();
            for (int i = 0; i < boxes.Length; i++)
            {
                if (((BoxedElement)boxes[i]).Tag != i)
                    throw new InvalidOperationException("The small-stack copy must box each element in order.");
            }
#endif

#if NETCOREAPP3_0_OR_GREATER
            // Start cold on the bulk path, then cover short ranges and a second leaf.
            foreach (int count in new[] { 3, 1, 2, 9, 0 })
            {
                var source = new BoxedElement[count];
                var references = new WideReferenceElement[count];
                for (int i = 0; i < source.Length; i++)
                {
                    source[i].Tag = i + 1;
                    references[i] = new WideReferenceElement { Value = source[i], Reference = new object() };
                }

                CheckExactCopies(source);
                CheckExactCopies(references);
            }

            static void CheckExactCopies<T>(T[] source)
            {
                var list = ImmutableTreeList.CreateRange(source);
                var typedBuilder = list.ToBuilder();
                var exact = new T[source.Length];
                foreach (Action copy in new Action[]
                {
                    () => ((ICollection)list).CopyTo(exact, 0),
                    () => list.CopyTo(exact),
                    () => ((ICollection)typedBuilder).CopyTo(exact, 0),
                    () => typedBuilder.CopyTo(exact),
                })
                {
                    Array.Clear(exact, 0, exact.Length);
                    var worker = new Thread(copy.Invoke, 128 * 1024);
                    worker.Start();
                    worker.Join();
                    for (int i = 0; i < exact.Length; i++)
                    {
                        if (!EqualityComparer<T>.Default.Equals(source[i], exact[i]))
                            throw new InvalidOperationException("The small-stack copy must preserve each wide array element.");
                    }
                }
            }
#endif
        }

        private static void CheckWideReversal()
        {
            const int start = 1;
            var empty = ImmutableTreeList<WideElement>.Empty;
            var list = empty;
            for (int i = 0; i < 19; i++)
                list = list.Add(new WideElement { Tag = i });

            // Trivial ranges need no value-sized temporaries, including on a cold JIT.
            var trivial = new Thread(CheckTrivialReversal, 128 * 1024);
            trivial.Start();
            trivial.Join();

            void CheckTrivialReversal()
            {
                if (!ReferenceEquals(empty, empty.Reverse()) || !ReferenceEquals(list, list.Reverse(start, 1)))
                    throw new InvalidOperationException("An empty or one-item reversal must return the original list.");

                var builder = list.ToBuilder();
                builder.Reverse(start, 1);
                if (!ReferenceEquals(list, builder.ToImmutable()))
                    throw new InvalidOperationException("A one-item builder reversal must preserve its snapshot.");
            }

            // The runtime cannot construct an array with elements of this size.
            foreach (int count in new[] { 15, 16, 17 })
            {
                var reversed = list.Reverse(start, count);
                var builder = list.ToBuilder();
                builder.Reverse(start, count);
                if (reversed.Count != list.Count || builder.Count != list.Count)
                    throw new InvalidOperationException("A wide reversal must preserve the item count.");

                for (int i = 0; i < list.Count; i++)
                {
                    int expected = i >= start && i < start + count ? (2 * start) + count - 1 - i : i;
                    if (reversed[i].Tag != expected || builder[i].Tag != expected || list[i].Tag != i)
                        throw new InvalidOperationException($"A wide reversal misplaced an item at index {i} for count {count}.");
                }
            }
        }

        private static void CheckWideSorting()
        {
            // Build without an array. Even compiling a method with a WideElement[]
            // local can fail, including when the range is too short to use the array.
            var list = ImmutableTreeList<WideElement>.Empty;
            for (int i = 32; i >= 0; i--)
                list = list.Add(new WideElement { Tag = i });

            var comparer = Comparer<WideElement>.Create((x, y) => x.Tag.CompareTo(y.Tag));
            foreach (int count in new[] { 0, 1, 7, 31, 32, 33 })
            {
                var sorted = list.Sort(0, count, comparer);
                var builder = list.ToBuilder();
                builder.Sort(0, count, comparer);
                if (sorted.Count != list.Count || builder.Count != list.Count)
                    throw new InvalidOperationException("A wide sort must preserve the item count.");

                for (int i = 0; i < list.Count; i++)
                {
                    int expected = i < count ? list.Count - count + i : 32 - i;
                    if (sorted[i].Tag != expected || builder[i].Tag != expected || list[i].Tag != 32 - i)
                        throw new InvalidOperationException($"A wide sort misplaced an item at index {i} for count {count}.");
                }
            }
        }

        private static void CheckLargeSortRange()
        {
            // Sharing makes a list larger than any array without materializing its items.
            // The initial inversion would trigger buffering before the second comparison.
            var half = ImmutableTreeList.Create(1);
            for (int i = 0; i < 30; i++)
                half = half.AddRange(half);

            var list = half.AddRange(half.RemoveAt(half.Count - 1)).SetItem(0, 2);
            if (list.Count != int.MaxValue)
                throw new InvalidOperationException("The shared tree must reach the maximum list count.");

            foreach (bool useBuilder in new[] { false, true })
            {
                int calls = 0;
                var failure = new InvalidOperationException("Comparison failed.");
                var comparer = Comparer<int>.Create((x, y) => ++calls == 2 ? throw failure : x.CompareTo(y));
                try
                {
                    if (useBuilder)
                        list.ToBuilder().Sort(comparer);
                    else
                        list.Sort(comparer);
                }
                catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure))
                {
                    continue;
                }

                throw new InvalidOperationException("Sorting a shared tree must propagate the comparison failure.");
            }
        }

        private static void CheckWideFiltering()
        {
            var source = new Chunk[65];
            for (int i = 0; i < source.Length; i++)
                source[i].Value = i;

            var list = ImmutableTreeList.CreateRange(source);
            var builder = list.ToBuilder();
            builder[0] = new Chunk { Value = -1 };
            foreach (bool useBuilder in new[] { false, true })
            {
                int next = 0;
                var result = useBuilder ? builder.FindAll(Match) : list.FindAll(Match);
                if (next != source.Length || result.Count != 9)
                    throw new InvalidOperationException("Filtering must visit each wide value once.");
                for (int i = 0; i < result.Count; i++)
                {
                    if (result[i].Value != (useBuilder && i == 0 ? -1 : i * 8))
                        throw new InvalidOperationException("Filtering lost a retained wide value.");
                }

                bool Match(Chunk item)
                {
                    int index = next++;
                    if (item.Value != (useBuilder && index == 0 ? -1 : index))
                        throw new InvalidOperationException("The predicate received a wide value out of order.");
                    return index % 8 == 0;
                }
            }

            // Even an edit by the final predicate must invalidate the builder scan.
            int calls = 0;
            try
            {
                builder.FindAll(item =>
                {
                    calls++;
                    if (item.Value == source.Length - 1)
                        builder.Clear();
                    return false;
                });
            }
            catch (InvalidOperationException) when (calls == source.Length && builder.Count == 0)
            {
                return;
            }

            throw new InvalidOperationException("Filtering must detect the final predicate's builder edit.");
        }

        private static void CheckWidePredicateRemoval()
        {
            var source = new Chunk[41];
            for (int i = 0; i < source.Length; i++)
                source[i].Value = i;

            var list = ImmutableTreeList.CreateRange(source);
            foreach (string receiver in new[] { "list", "published builder", "writable builder" })
            {
                foreach (bool alternate in new[] { false, true })
                {
                    var builder = list.ToBuilder();
                    if (receiver == "writable builder")
                        builder[0] = source[0];

                    int visited = 0;
                    long maximum = 0;
                    long origin = StackMarker();
                    Predicate<Chunk> match = Match;
                    MatchFirst(source, match);

                    // Allow ordinary call frames, but less than one extra Chunk on top of
                    // the space this runtime uses to call the same by-value predicate.
                    long limit = maximum + (Marshal.SizeOf(typeof(Chunk)) / 2);
                    maximum = 0;
                    visited = 0;
                    int expectedRemoved = alternate ? (source.Length + 1) / 2 : 0;
                    ImmutableTreeList<Chunk> result;
                    if (receiver != "list")
                    {
                        int removed = builder.RemoveAll(match);
                        if (removed != expectedRemoved)
                            throw new InvalidOperationException("The wide builder returned the wrong removal count.");
                        result = builder.ToImmutable();
                    }
                    else
                    {
                        result = list.RemoveAll(match);
                    }

                    if (maximum > limit)
                        throw new InvalidOperationException($"Wide RemoveAll used {maximum} bytes to reach the predicate (limit {limit}, receiver={receiver}, alternating={alternate}).");
                    if (visited != source.Length || result.Count != source.Length - expectedRemoved)
                        throw new InvalidOperationException("Wide RemoveAll must visit every item and retain the expected count.");
                    for (int i = 0; i < result.Count; i++)
                    {
                        if (result[i].Value != (alternate ? (2 * i) + 1 : i))
                            throw new InvalidOperationException("Wide RemoveAll lost a survivor.");
                    }

                    [MethodImpl(MethodImplOptions.NoInlining)]
                    bool Match(Chunk item)
                    {
                        maximum = Math.Max(maximum, Math.Abs(origin - StackMarker()));
                        if (item.Value != visited++)
                            throw new InvalidOperationException("Wide RemoveAll visited an item out of order.");
                        return alternate && (item.Value & 1) == 0;
                    }
                }
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool MatchFirst(Chunk[] source, Predicate<Chunk> match) => match(source[0]);

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static unsafe long StackMarker()
        {
            byte marker = 0;
            return (long)&marker;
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

#if NETCOREAPP3_0_OR_GREATER
        [StructLayout(LayoutKind.Sequential, Size = 60 * 1024)]
        private struct BoxedElement
        {
            internal int Tag;
        }

        private struct WideReferenceElement
        {
            internal BoxedElement Value;
            internal object? Reference;
        }
#endif

        [StructLayout(LayoutKind.Sequential, Size = 80 * 1024)]
        private struct WideElement
        {
            internal int Tag;
        }
    }
}
