// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.ReadModels;

/// <summary>
/// States what identifies a read model no query answers with, from the event source identity it holds.
/// </summary>
/// <remarks>
/// A query looking a read model up says what identifies it. Without one, only the declaration can say it, and Chronicle
/// refuses <c>[Key]</c> on an event source identity, so the type of the property is all the source states. A model may
/// also hold the identity of something else, so the key is stated only when the property is the single identity the
/// model holds and its name says it identifies the model.
/// </remarks>
static class UnqueriedReadModelKey
{
    /// <summary>
    /// Marks the property identifying a read model, when the source leaves no doubt about which one it is.
    /// </summary>
    /// <param name="type">The read model type.</param>
    /// <param name="properties">The properties read from it.</param>
    /// <returns>The properties, one of them marked as key when the identity is certain.</returns>
    public static IEnumerable<PropertyModel> Mark(ITypeSymbol type, IEnumerable<PropertyModel> properties)
    {
        var read = properties.ToArray();
        if (read.Any(property => property.IsKey) ||
            type.StateProperties().Where(property => CommandIdentifierReader.IsEventSourceId(property.Type)).ToArray() is not [var identity] ||
            !CommandIdentifierReader.IsRequiredScalar(identity.Type) ||
            !Identifies(type, identity.Name) ||
            read.Any(property => property.Name != identity.Name && IsNamedAsIdentifier(property.Name)))
        {
            return read;
        }

        return [.. read.Select(property => property.Name == identity.Name ? property with { IsKey = true } : property)];
    }

    static bool Identifies(ITypeSymbol type, string property) =>
        IsNamedAsIdentifier(property) && type.Name.Contains(property[..^2], StringComparison.OrdinalIgnoreCase);

    static bool IsNamedAsIdentifier(string property) => property.EndsWith("Id", StringComparison.Ordinal);
}
