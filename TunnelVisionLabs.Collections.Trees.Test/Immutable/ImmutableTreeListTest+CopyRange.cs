// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace TunnelVisionLabs.Collections.Trees.Test.Immutable
{
    using System;
    using System.Collections;
    using System.Linq;
#if NETFRAMEWORK
    using System.Runtime.Remoting;
    using System.Runtime.Remoting.Messaging;
    using System.Runtime.Remoting.Proxies;
#endif
    using TunnelVisionLabs.Collections.Trees.Immutable;
    using Xunit;

    public partial class ImmutableTreeListTest
    {
        [Theory]
        [InlineData(248, 1)]
        [InlineData(248, 2)]
        [InlineData(255, 2)]
        [InlineData(255, 4)]
        [InlineData(255, 8)]
        [InlineData(7, 4)]
        [InlineData(64, 8)]
        [InlineData(69, 429)]
        [InlineData(513, 0)]
        public void TestCopyRangeLeavesOtherSlotsUntouched(int index, int count)
        {
            var list = ImmutableTreeList.CreateRange(Enumerable.Range(1, 513));
            var builder = list.ToBuilder();
            int[] expected = new[] { -1 }.Concat(list.Skip(index).Take(count)).Concat(new[] { -2 }).ToArray();
            var array = new int[count + 2];
            array[0] = -1;
            array[count + 1] = -2;
            list.CopyTo(index, array, 1, count);
            Assert.Equal(expected, array);
            Array.Clear(array, 1, count);
            builder.CopyTo(index, array, 1, count);
            Assert.Equal(expected, array);
        }

        [Fact]
        public void TestCopyNullableValuesToObjectArray()
        {
            int?[] values = { 0, null, 2, 3, 4, 5, 6, 7, null, 9 };
            var list = ImmutableTreeList.CreateRange(values);
            foreach (ICollection source in new ICollection[] { list, list.ToBuilder() })
            {
                var sentinel = new object();
                var destination = Enumerable.Repeat<object?>(sentinel, values.Length + 2).ToArray();
                source.CopyTo(destination, 1);
                Assert.Same(sentinel, destination[0]);
                for (int i = 0; i < values.Length; i++)
                    Assert.Equal((object?)values[i], destination[i + 1]);
                Assert.Same(sentinel, destination[destination.Length - 1]);
            }
        }

        [Fact]
        public void TestShortValueCopiesMatchArrayConversions()
        {
            // The CLR accepts a uint[] in a cast to int[], even though Array.SetValue
            // applies a different conversion when storing a boxed int.
            CheckCopy(new[] { -1 }, new uint[] { 42, 42, 42 });
            CheckCopy(new[] { 1, 2, 3 }, new long[5]);
            CheckCopy(new int?[] { 1, null, 3 }, Enumerable.Repeat<IComparable>("sentinel", 5).ToArray());
            CheckCopy(new int?[] { null, 2, 3 }, Enumerable.Repeat("sentinel", 5).ToArray());

            ICollection builder = ImmutableTreeList.Create(1).ToBuilder();
            var nonVector = Array.CreateInstance(typeof(IComparable), new[] { 3 }, new[] { 1 });
            Assert.Throws<ArgumentException>(() => builder.CopyTo(nonVector, 1));
            Assert.Null(nonVector.GetValue(1));

            static void CheckCopy<T>(T[] items, Array template)
            {
                var list = ImmutableTreeList.CreateRange(items);
                var expected = (Array)template.Clone();
                var failure = Record.Exception(() =>
                {
                    for (int i = 0; i < items.Length; i++)
                        expected.SetValue(items[i], i + 1);
                });
                foreach (ICollection source in new ICollection[] { list, list.ToBuilder() })
                {
                    var destination = (Array)template.Clone();
                    var actual = Record.Exception(() => source.CopyTo(destination, 1));
                    Assert.Equal(failure?.GetType(), actual?.GetType());
                    for (int i = 0; i < template.Length; i++)
                        Assert.Equal(expected.GetValue(i), destination.GetValue(i));
                }
            }
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void TestShortBuilderCopyPreservesConversionPrefix(bool covariantElements)
        {
            if (covariantElements)
            {
                // The runtime permits a string[] in a list of object[]. The next object[]
                // still needs its own conversion check when stored in a string[][].
                var first = new string[1];
                object[][] items = { first, new object[1], first };
                var sentinel = new string[1];
                var destination = Enumerable.Repeat(sentinel, 4).ToArray();
                CheckCopy(items, destination);
            }
            else
            {
                string?[] items = { null, "incompatible", null };
                var destination = Enumerable.Repeat(new Version(1, 0), 4).ToArray();
                CheckCopy(items, destination);
            }

            static void CheckCopy<T>(T[] items, Array destination)
            {
                var expected = (Array)destination.Clone();
                var failure = Record.Exception(() =>
                {
                    for (int i = 0; i < items.Length; i++)
                        expected.SetValue(items[i], i + 1);
                });
                Assert.NotNull(failure);
                ICollection builder = ImmutableTreeList.CreateRange(items).ToBuilder();
                Assert.IsType(failure!.GetType(), Record.Exception(() => builder.CopyTo(destination, 1)));
                for (int i = 0; i < expected.Length; i++)
                    Assert.Same(expected.GetValue(i), destination.GetValue(i));
            }
        }

#if NETFRAMEWORK
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void TestProxyArrayStoreRejectsBuilderClear(bool freeze, bool nonGeneric)
        {
            CheckCopy<object>();
            CheckCopy<ProxyBase>();

            void CheckCopy<T>()
                where T : class
            {
                var proxy = new CastingProxy();
                var first = (T)proxy.GetTransparentProxy();
                var sentinel = new ProxyDerived();
                var builder = ImmutableTreeList.CreateBuilder<T>();
                builder.Add(first);
                for (int i = 1; i < 9; i++)
                    builder.Add((T)(object)new ProxyDerived());
                if (freeze)
                    builder.ToImmutable();

                var destination = Enumerable.Repeat(sentinel, builder.Count).ToArray();
                proxy.Callback = builder.Clear;
                if (nonGeneric)
                    Assert.Throws<InvalidOperationException>(() => ((ICollection)builder).CopyTo(destination, 0));
                else
                    Assert.Throws<InvalidOperationException>(() => builder.CopyTo((T[])(object)destination));

                Assert.Empty(builder);
                Assert.Same(first, destination[0]);
                Assert.All(destination.Skip(1), item => Assert.Same(sentinel, item));
            }
        }
#endif

        [Fact]
        public void TestCopyToCovariantArrayPreservesPartialCopy()
        {
            var list = ImmutableTreeList.CreateRange<object>(Enumerable.Repeat<object>("ok", 9).Concat(new object[] { 42, "never" }));
            var builder = list.ToBuilder();
            var expected = Enumerable.Repeat("untouched", 14).ToArray();
            for (int i = 2; i < 11; i++)
                expected[i] = "ok";

            var array = Enumerable.Repeat("untouched", 14).ToArray();
            Assert.Throws<ArrayTypeMismatchException>(() => list.CopyTo(array, 2));
            Assert.Equal(expected, array);
            array = Enumerable.Repeat("untouched", 14).ToArray();
            Assert.Throws<ArrayTypeMismatchException>(() => builder.CopyTo(array, 2));
            Assert.Equal(expected, array);

            Exception? failure = Record.Exception(() => ((Array)expected).SetValue(42, 11));
            Assert.NotNull(failure);
            foreach (ICollection collection in new ICollection[] { list, builder })
            {
                array = Enumerable.Repeat("untouched", 14).ToArray();
                Assert.IsType(failure!.GetType(), Record.Exception(() => collection.CopyTo(array, 2)));
                Assert.Equal(expected, array);
            }
        }

#if NETFRAMEWORK
        private class ProxyBase : MarshalByRefObject
        {
        }

        private sealed class ProxyDerived : ProxyBase
        {
        }

        private sealed class CastingProxy : RealProxy, IRemotingTypeInfo
        {
            internal CastingProxy()
                : base(typeof(ProxyBase))
            {
            }

            public string TypeName { get; set; } = typeof(ProxyBase).FullName!;

            internal Action? Callback { get; set; }

            public bool CanCastTo(Type fromType, object o)
            {
                if (fromType != typeof(ProxyDerived))
                    return fromType.IsAssignableFrom(typeof(ProxyBase));

                Callback?.Invoke();
                return true;
            }

            public override IMessage Invoke(IMessage msg) => throw new NotSupportedException();
        }
#endif
    }
}
