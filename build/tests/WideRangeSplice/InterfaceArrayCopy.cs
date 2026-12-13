// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER
namespace TunnelVisionLabs.Collections.Trees.Test.WideRangeSplice
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Runtime.InteropServices;
    using TunnelVisionLabs.Collections.Trees.Immutable;

    internal static class InterfaceArrayCopy
    {
        private interface IMarker
        {
        }

        [DynamicInterfaceCastableImplementation]
        private interface IMarkerImplementation : IMarker
        {
        }

        internal static void Check()
        {
            CheckReversal();
            CheckSorting();

            var value = new DynamicMarker();
            var first = new Marker();
            var sentinel = new Marker();
            var list = ImmutableTreeList.Create<IMarker>(first, (IMarker)(object)value, first);
            value.Allowed = false;
            var destination = new IMarker[3];
            CheckFailedCopy<ArrayTypeMismatchException>(() => list.CopyTo(destination));
            CheckFailedCopy<ArrayTypeMismatchException>(() => list.ToBuilder().CopyTo(destination));
            CheckFailedCopy<InvalidCastException>(() => ((ICollection)list).CopyTo(destination, 0));
            CheckFailedCopy<InvalidCastException>(() => ((ICollection)list.ToBuilder()).CopyTo(destination, 0));

            value.Allowed = true;
            foreach (int count in new[] { 2, 9 })
            {
                var builder = ImmutableTreeList.CreateBuilder<object>();
                builder.Add(value);
                for (int i = 1; i < count; i++)
                    builder.Add(first);

                var covariant = new IMarker[count];
                Array.Fill(covariant, sentinel);
                value.Callback = () => builder.RemoveAt(builder.Count - 1);
                Expect<ArgumentOutOfRangeException>(() => builder.CopyTo((object[])covariant, 0));
                if (builder.Count != count - 1 || !ReferenceEquals(covariant[0], value)
                    || !ReferenceEquals(covariant[count - 1], sentinel))
                {
                    throw new InvalidOperationException("A typed copy must read the live builder after a cast callback.");
                }
            }

            // The callback replaces the frozen root in the middle of a leaf and edits
            // another leaf. Both edits must be visible to the rest of the same ranged copy.
            var items = new object[12];
            Array.Fill(items, first);
            items[2] = value;
            var snapshot = ImmutableTreeList.CreateRange(items);
            var edited = snapshot.ToBuilder();
            var replacement = new Marker();
            value.Callback = () =>
            {
                edited[3] = replacement;
                edited[8] = replacement;
            };
            var ranged = new IMarker[12];
            Array.Fill(ranged, sentinel);
            var expectedRange = new object[ranged.Length];
            Array.Fill(expectedRange, sentinel);
            Array.Copy(items, 1, expectedRange, 2, 9);
            expectedRange[4] = replacement;
            expectedRange[9] = replacement;
            edited.CopyTo(1, (object[])ranged, 2, 9);
            for (int i = 0; i < ranged.Length; i++)
            {
                if (!ReferenceEquals(expectedRange[i], ranged[i]))
                    throw new InvalidOperationException($"The ranged builder copy lost the value at destination index {i}.");
            }

            var callbackError = new TypeLoadException("Raised by the destination cast.");
            int calls = 0;
            value.Callback = () =>
            {
                calls++;
                throw callbackError;
            };
            foreach (ICollection source in new ICollection[] { list, list.ToBuilder() })
            {
                Array.Fill(destination, sentinel);
                calls = 0;
                try
                {
                    source.CopyTo(destination, 0);
                    throw new InvalidOperationException("The copy must propagate the callback exception.");
                }
                catch (TypeLoadException ex) when (ReferenceEquals(ex, callbackError))
                {
                    if (calls != 1 || !ReferenceEquals(destination[0], first) || !ReferenceEquals(destination[1], sentinel))
                        throw new InvalidOperationException("The copy must preserve the prefix and invoke the failing cast once.");
                }
            }

            var cleared = ImmutableTreeList.CreateBuilder<object>();
            cleared.Add(value);
            for (int i = 1; i < 9; i++)
                cleared.Add(first);

            var converted = new IMarker[9];
            Array.Fill(converted, sentinel);
            value.Callback = cleared.Clear;
            ((ICollection)cleared).CopyTo(converted, 0);
            if (cleared.Count != 0 || !ReferenceEquals(converted[0], value)
                || !ReferenceEquals(converted[7], first) || !ReferenceEquals(converted[8], sentinel))
            {
                throw new InvalidOperationException("A non-generic copy must finish its leaf and then observe Clear.");
            }

            void CheckFailedCopy<TException>(Action copy)
                where TException : Exception
            {
                Array.Fill(destination, sentinel);
                Expect<TException>(copy);
                if (!ReferenceEquals(destination[0], first) || !ReferenceEquals(destination[1], sentinel)
                    || !ReferenceEquals(destination[2], sentinel))
                {
                    throw new InvalidOperationException("Only the prefix before the failed interface store may change.");
                }
            }
        }

        private static void CheckReversal()
        {
            var value = new DynamicMarker();
            var source = ImmutableTreeList.CreateBuilder<IMarker>();
            source.Add((IMarker)(object)value);
            for (int i = 1; i < 17; i++)
                source.Add(new Marker());

            var list = source.ToImmutable();
            value.Allowed = false;
            value.Callback = () => throw new InvalidOperationException("Reversing an interface list must not repeat a cast.");
            foreach (int count in new[] { 15, 16, 17 })
            {
                var reversed = list.Reverse(0, count);
                var builder = list.ToBuilder();
                builder.Reverse(0, count);
                for (int i = 0; i < list.Count; i++)
                {
                    IMarker expected = list[i < count ? count - 1 - i : i];
                    if (!ReferenceEquals(expected, reversed[i]) || !ReferenceEquals(expected, builder[i]))
                        throw new InvalidOperationException($"An interface reversal misplaced an item at index {i} for count {count}.");
                }
            }
        }

        private static void CheckSorting()
        {
            var value = new DynamicMarker();
            var other = new Marker();
            var list = ImmutableTreeList<IMarker>.Empty.Add((IMarker)(object)value);
            for (int i = 1; i < 33; i++)
                list = list.Add(other);

            value.Allowed = false;
            value.Callback = () => throw new InvalidOperationException("Sorting an interface list must not repeat a cast.");
            var comparer = Comparer<IMarker>.Create((x, y) => ReferenceEquals(x, value).CompareTo(ReferenceEquals(y, value)));
            foreach (int count in new[] { 31, 32, 33 })
            {
                var sorted = list.Sort(0, count, comparer);
                var builder = list.ToBuilder();
                builder.Sort(0, count, comparer);
                for (int i = 0; i < list.Count; i++)
                {
                    object expected = i == count - 1 ? value : other;
                    if (!ReferenceEquals(expected, sorted[i]) || !ReferenceEquals(expected, builder[i]))
                        throw new InvalidOperationException($"An interface sort misplaced an item at index {i} for count {count}.");
                }
            }
        }

        private static void Expect<TException>(Action operation)
            where TException : Exception
        {
            try
            {
                operation();
            }
            catch (TException)
            {
                return;
            }

            throw new InvalidOperationException($"Expected {typeof(TException).Name}.");
        }

        private sealed class Marker : IMarker
        {
        }

        private sealed class DynamicMarker : IDynamicInterfaceCastable
        {
            internal bool Allowed { get; set; } = true;

            internal Action? Callback { get; set; }

            public bool IsInterfaceImplemented(RuntimeTypeHandle interfaceType, bool throwIfNotImplemented)
            {
                if (!interfaceType.Equals(typeof(IMarker).TypeHandle))
                    return false;

                Callback?.Invoke();
                return Allowed;
            }

            public RuntimeTypeHandle GetInterfaceImplementation(RuntimeTypeHandle interfaceType)
                => typeof(IMarkerImplementation).TypeHandle;
        }
    }
}
#endif
