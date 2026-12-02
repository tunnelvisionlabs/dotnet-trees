// Copyright (c) Tunnel Vision Laboratories, LLC. All Rights Reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if !NET6_0_OR_GREATER

namespace TunnelVisionLabs.Collections.Trees
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;

    internal static class ArgumentNullExceptionExtensions
    {
        extension(ArgumentNullException)
        {
            /// <summary>
            /// Throws an <see cref="ArgumentNullException"/> if the argument is null.
            /// </summary>
            /// <param name="argument">The argument to validate.</param>
            /// <param name="paramName">The parameter name. Defaults to the caller's argument expression.</param>
            /// <exception cref="ArgumentNullException"><paramref name="argument"/> is null.</exception>
            internal static void ThrowIfNull([NotNull] object? argument, [CallerArgumentExpression(nameof(argument))] string? paramName = null)
            {
                if (argument is null)
                    Throw(paramName);
            }
        }

        [DoesNotReturn]
        private static void Throw(string? paramName) => throw new ArgumentNullException(paramName);
    }
}

#endif
