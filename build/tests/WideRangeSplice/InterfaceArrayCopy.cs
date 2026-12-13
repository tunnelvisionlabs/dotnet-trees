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
            var marker = (IMarker)(object)value;
            var list = ImmutableTreeList.Create(first, marker, first);
            value.Allowed = false;
            var destination = new IMarker[3];
            CheckFailedCopy<ArrayTypeMismatchException>(() => list.CopyTo(destination));
            CheckFailedCopy<ArrayTypeMismatchException>(() => list.ToBuilder().CopyTo(destination));
            CheckFailedCopy<InvalidCastException>(() => ((ICollection)list).CopyTo(destination, 0));
            CheckFailedCopy<InvalidCastException>(() => ((ICollection)list.ToBuilder()).CopyTo(destination, 0));

            value.Allowed = true;
            foreach (bool nonGeneric in new[] { false, true })
            {
                foreach (int count in new[] { 2, 9 })
                {
                    var builder = ImmutableTreeList.CreateBuilder<object>();
                    builder.Add(value);
                    for (int i = 1; i < count; i++)
                        builder.Add(first);

                    var covariant = new IMarker[count];
                    Array.Fill(covariant, sentinel);
                    value.Callback = builder.Clear;
                    if (nonGeneric)
                        Expect<InvalidOperationException>(() => ((ICollection)builder).CopyTo(covariant, 0));
                    else
                        Expect<InvalidOperationException>(() => builder.CopyTo((object[])covariant, 0));

                    if (builder.Count != 0 || !ReferenceEquals(covariant[0], value)
                        || Array.FindIndex(covariant, 1, item => !ReferenceEquals(item, sentinel)) >= 0)
                    {
                        throw new InvalidOperationException("The copy must stop immediately after the store that cleared the builder.");
                    }
                }

                // An in-place edit during the last store changes neither the count nor the root.
                var writable = ImmutableTreeList.CreateBuilder<IMarker>();
                writable.Add(first);
                writable.Add(first);
                writable.Add(marker);
                value.Callback = () => writable[0] = sentinel;
                Array.Fill(destination, sentinel);
                if (nonGeneric)
                    Expect<InvalidOperationException>(() => ((ICollection)writable).CopyTo(destination, 0));
                else
                    Expect<InvalidOperationException>(() => writable.CopyTo(destination));

                if (!ReferenceEquals(writable[0], sentinel) || !ReferenceEquals(destination[0], first)
                    || !ReferenceEquals(destination[1], first) || !ReferenceEquals(destination[2], value))
                {
                    throw new InvalidOperationException("The last store and the callback's edit must both take effect.");
                }
            }

            // Replacing a frozen root must also stop a ranged copy in the middle of a leaf.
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
            Array.Copy(items, 1, expectedRange, 2, 2);
            Expect<InvalidOperationException>(() => edited.CopyTo(1, (object[])ranged, 2, 9));
            if (!ReferenceEquals(edited[3], replacement) || !ReferenceEquals(edited[8], replacement)
                || !ReferenceEquals(snapshot[3], first) || !ReferenceEquals(snapshot[8], first))
            {
                throw new InvalidOperationException("Only the builder must retain the changes made by the callback.");
            }

            for (int i = 0; i < ranged.Length; i++)
            {
                if (!ReferenceEquals(expectedRange[i], ranged[i]))
                    throw new InvalidOperationException($"The ranged builder copy lost the value at destination index {i}.");
            }

            // A callback that only reads the builder may take a snapshot without interrupting the copy.
            ImmutableTreeList<object>? duringCopy = null;
            value.Callback = () => duringCopy = edited.ToImmutable();
            Array.Fill(ranged, sentinel);
            edited.CopyTo(1, (object[])ranged, 2, 9);
            if (duringCopy == null || !ReferenceEquals(duringCopy[3], replacement))
                throw new InvalidOperationException("The callback must be able to read the edited builder.");

            Array.Copy(items, 1, expectedRange, 2, 9);
            expectedRange[4] = replacement;
            expectedRange[9] = replacement;
            for (int i = 0; i < ranged.Length; i++)
            {
                if (!ReferenceEquals(expectedRange[i], ranged[i]))
                    throw new InvalidOperationException($"A read-only callback changed the result at destination index {i}.");
            }

            CheckThrowingCallback(nonGeneric: false);
            CheckThrowingCallback(nonGeneric: true);

            void CheckThrowingCallback(bool nonGeneric)
            {
                var callbackError = new TypeLoadException("Raised by the destination cast.");
                int calls = 0;
                var builder = list.ToBuilder();
                value.Callback = () =>
                {
                    calls++;
                    builder.Clear();
                    throw callbackError;
                };
                TypeLoadException failure = nonGeneric
                    ? CheckFailedCopy<TypeLoadException>(() => ((ICollection)builder).CopyTo(destination, 0))
                    : CheckFailedCopy<TypeLoadException>(() => builder.CopyTo(destination));
                if (!ReferenceEquals(failure, callbackError) || builder.Count != 0 || calls != 1)
                    throw new InvalidOperationException("The builder must retain the edit and propagate the callback exception.");

                calls = 0;
                failure = nonGeneric
                    ? CheckFailedCopy<TypeLoadException>(() => ((ICollection)list).CopyTo(destination, 0))
                    : CheckFailedCopy<TypeLoadException>(() => list.CopyTo(destination));
                if (!ReferenceEquals(failure, callbackError) || calls != 1)
                    throw new InvalidOperationException("The immutable list must propagate the callback exception.");
            }

            TException CheckFailedCopy<TException>(Action copy)
                where TException : Exception
            {
                Array.Fill(destination, sentinel);
                TException failure = Expect<TException>(copy);
                if (!ReferenceEquals(destination[0], first) || !ReferenceEquals(destination[1], sentinel)
                    || !ReferenceEquals(destination[2], sentinel))
                {
                    throw new InvalidOperationException("Only the prefix before the failed interface store may change.");
                }

                return failure;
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

        private static TException Expect<TException>(Action operation)
            where TException : Exception
        {
            try
            {
                operation();
            }
            catch (TException ex)
            {
                return ex;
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
