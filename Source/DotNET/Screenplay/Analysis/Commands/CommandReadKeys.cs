// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Resolves the command property a read model parameter is looked up by, the way Arc does at run time.
/// </summary>
/// <remarks>
/// An explicit <c>[LookUpBy]</c> names the property in every read-protection mode. Under protection On, a read
/// without one uses the only command property of the read model's key type and falls back to the command's event
/// source key, and several matching properties are ambiguous. Under any other mode the event source key is used.
/// </remarks>
internal static class CommandReadKeys
{
    /// <summary>The read-protection value declaring protection on.</summary>
    internal const int ProtectionOn = 2;

    const string NoEventSourceKey = "the command has no proven event source key to read by";

    /// <summary>
    /// Resolves the key property of a read.
    /// </summary>
    /// <param name="scope">The command being read.</param>
    /// <param name="parameter">The read model parameter.</param>
    /// <param name="readModel">The read model type.</param>
    /// <returns>The key property, or the reason none could be proven.</returns>
    internal static (string? Property, string? Failure) Resolve(ReadScope scope, IParameterSymbol parameter, INamedTypeSymbol readModel)
    {
        var lookup = CommandAttributeSymbols.ResolveLookup(scope.Command, parameter, true);
        if (lookup.Conflict is not null)
        {
            return (null, $"its LookUpBy declaration names no public command property ({lookup.Conflict})");
        }

        if (CommandAttributeSymbols.ResolveKeyProvider(parameter).Provider is { } provider)
        {
            var source = CommandAttributeSymbols.HasKeyResolver(parameter) ? "key resolver" : "key provider";
            return (null, $"key comes from {source} '{provider.Name}' and cannot be represented as a command property");
        }

        if (lookup.Property is not null)
        {
            return (lookup.Property, null);
        }

        return scope.Protection == ProtectionOn ? ByKeyType(scope, readModel) : Identifier(scope);
    }

    static (string? Property, string? Failure) Identifier(ReadScope scope) => scope.Identifier is null ? (null, NoEventSourceKey) : (scope.Identifier, null);

    static (string? Property, string? Failure) ByKeyType(ReadScope scope, INamedTypeSymbol readModel)
    {
        var keyType = CommandAttributeSymbols.PublicProperties(readModel).FirstOrDefault(property => property.Name == "Id")?.Type;
        var candidates = keyType is null
            ? []
            : CommandAttributeSymbols.PublicProperties(scope.Command).Where(property => SymbolEqualityComparer.Default.Equals(property.Type, keyType))
                .Select(property => property.Name).Distinct(StringComparer.Ordinal).ToArray();

        return candidates switch
        {
            [var single] => (single, null),
            { Length: > 1 } => (null, $"several command properties ({string.Join(", ", candidates)}) have the key type of '{readModel.Name}'; name one with LookUpBy"),
            _ => Identifier(scope)
        };
    }
}
