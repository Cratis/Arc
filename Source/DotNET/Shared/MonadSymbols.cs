// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc;

/// <summary>
/// Recognizes Cratis monad cases without depending on their inheritance or loading the application assembly.
/// </summary>
internal static class MonadSymbols
{
    /// <summary>
    /// Checks whether the type is a supported Cratis monad definition or construction.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns>Whether the type is a known monad.</returns>
    internal static bool IsMonad(INamedTypeSymbol type) => MonadTypeNames.IsMonad(MetadataName(type));

    /// <summary>
    /// Gets the alternatives in case order, including the implicit cases when their symbols are available.
    /// </summary>
    /// <param name="type">The monad type.</param>
    /// <param name="compilation">The consumer's compilation.</param>
    /// <returns>The case types.</returns>
    internal static ImmutableArray<ITypeSymbol> Cases(INamedTypeSymbol type, Compilation compilation)
    {
        var name = MetadataName(type);
        var cases = type.TypeArguments;
        var empty = type.ContainingAssembly.GetTypeByMetadataName("Cratis.Monads.Unit") ?? compilation.GetTypeByMetadataName("OneOf.Types.None");
        if (empty is not null)
        {
            if (string.Equals(name, MonadTypeNames.ResultWithError, StringComparison.Ordinal) ||
                string.Equals(name, MonadTypeNames.Catch, StringComparison.Ordinal))
            {
                cases = cases.Insert(0, empty);
            }
            else if (string.Equals(name, MonadTypeNames.Option, StringComparison.Ordinal))
            {
                cases = cases.Add(empty);
            }
        }

        return (string.Equals(name, MonadTypeNames.Catch, StringComparison.Ordinal) ||
                string.Equals(name, MonadTypeNames.CatchWithValue, StringComparison.Ordinal) ||
                string.Equals(name, MonadTypeNames.CatchWithError, StringComparison.Ordinal)) &&
            compilation.GetTypeByMetadataName("System.Exception") is { } exception ? cases.Add(exception) : cases;
    }

    static string? MetadataName(INamedTypeSymbol type) => type.ContainingType is null &&
        type.ContainingNamespace.ToDisplayString() == "Cratis.Monads" ? $"Cratis.Monads.{type.MetadataName}" : null;
}
