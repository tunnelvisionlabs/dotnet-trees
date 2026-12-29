// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if !NET9_0_OR_GREATER

namespace System.Runtime.CompilerServices
{
    using System.Diagnostics.CodeAnalysis;

    /// <summary>Specifies the priority of a member during overload resolution.</summary>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, Inherited = false)]
    [ExcludeFromCodeCoverage]
    internal sealed class OverloadResolutionPriorityAttribute : Attribute
    {
        /// <summary>Initializes a new instance of the <see cref="OverloadResolutionPriorityAttribute"/> class.</summary>
        /// <param name="priority">The priority relative to the default of zero.</param>
        public OverloadResolutionPriorityAttribute(int priority)
        {
            Priority = priority;
        }

        /// <summary>Gets the overload resolution priority.</summary>
        /// <value>The priority assigned to the member. Higher values take precedence.</value>
        public int Priority { get; }
    }
}

#endif
