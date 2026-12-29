// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if !NET8_0_OR_GREATER

namespace System.Runtime.CompilerServices
{
    using System.Diagnostics.CodeAnalysis;

    /// <summary>Identifies the factory used to construct a collection from a collection expression.</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Interface, Inherited = false)]
    [ExcludeFromCodeCoverage]
    internal sealed class CollectionBuilderAttribute : Attribute
    {
        /// <summary>Initializes a new instance of the <see cref="CollectionBuilderAttribute"/> class.</summary>
        /// <param name="builderType">The type that declares the factory method.</param>
        /// <param name="methodName">The name of the static factory method.</param>
        public CollectionBuilderAttribute(Type builderType, string methodName)
        {
            BuilderType = builderType;
            MethodName = methodName;
        }

        /// <summary>Gets the type that declares the factory method.</summary>
        /// <value>The collection builder type.</value>
        public Type BuilderType { get; }

        /// <summary>Gets the name of the static factory method.</summary>
        /// <value>The collection builder method name.</value>
        public string MethodName { get; }
    }
}

#endif
