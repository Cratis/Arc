// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc;

/// <summary>
/// Names of the Cratis monad definitions shared by compiler symbols and emitted metadata.
/// </summary>
internal static class MonadTypeNames
{
    /// <summary>The metadata name for Result with only an error payload.</summary>
    internal const string ResultWithError = "Cratis.Monads.Result`1";

    /// <summary>The metadata name for Result with value and error payloads.</summary>
    internal const string ResultWithValue = "Cratis.Monads.Result`2";

    /// <summary>The metadata name for Option.</summary>
    internal const string Option = "Cratis.Monads.Option`1";

    /// <summary>The metadata name for Catch without a success value.</summary>
    internal const string Catch = "Cratis.Monads.Catch";

    /// <summary>The metadata name for Catch with a success value.</summary>
    internal const string CatchWithValue = "Cratis.Monads.Catch`1";

    /// <summary>The metadata name for Catch with success and error values.</summary>
    internal const string CatchWithError = "Cratis.Monads.Catch`2";

    /// <summary>
    /// Checks for a supported monad definition by fully qualified metadata name.
    /// </summary>
    /// <param name="name">The original definition's metadata name.</param>
    /// <returns>Whether the name identifies a supported monad.</returns>
    internal static bool IsMonad(string? name) =>
        string.Equals(name, ResultWithError, StringComparison.Ordinal) ||
        string.Equals(name, ResultWithValue, StringComparison.Ordinal) ||
        string.Equals(name, Option, StringComparison.Ordinal) ||
        string.Equals(name, Catch, StringComparison.Ordinal) ||
        string.Equals(name, CatchWithValue, StringComparison.Ordinal) ||
        string.Equals(name, CatchWithError, StringComparison.Ordinal);
}
