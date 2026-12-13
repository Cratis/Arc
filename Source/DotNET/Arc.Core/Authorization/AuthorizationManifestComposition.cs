// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Composes an <see cref="AuthorizationManifest"/> from declared roles and the authorization of commands and queries.
/// </summary>
internal static class AuthorizationManifestComposition
{
    /// <summary>
    /// Composes a manifest.
    /// </summary>
    /// <param name="declared">The declared roles, in any order and possibly repeated.</param>
    /// <param name="operations">The authorization of the commands and queries, in any order.</param>
    /// <returns>The <see cref="AuthorizationManifest"/>.</returns>
    /// <exception cref="InvalidAuthorizationConfiguration">A declared role has a blank name, carries a blank role or itself,
    /// or is declared more than once with different content.</exception>
    internal static AuthorizationManifest Compose(IEnumerable<RoleDeclaration> declared, IEnumerable<OperationAuthorization> operations)
    {
        var roles = new SortedDictionary<string, RoleDeclaration>(StringComparer.Ordinal);
        foreach (var declaration in declared.Select(Normalize))
        {
            if (roles.TryGetValue(declaration.Name, out var existing) && !existing.Equals(declaration))
            {
                throw new InvalidAuthorizationConfiguration($"The role '{declaration.Name}' is declared more than once with different descriptions, carried roles or operator restriction.");
            }

            roles[declaration.Name] = declaration;
        }

        var orderedOperations = operations
            .Distinct()
            .OrderBy(operation => operation.Kind, StringComparer.Ordinal)
            .ThenBy(operation => operation.Name, StringComparer.Ordinal)
            .ThenBy(ContentOf, StringComparer.Ordinal)
            .ToArray();

        foreach (var role in orderedOperations.SelectMany(operation => operation.Roles))
        {
            roles.TryAdd(role, new RoleDeclaration(role));
        }

        return new([.. roles.Values], orderedOperations);
    }

    /// <summary>
    /// Creates the <see cref="OperationAuthorization"/> of an operation from its effective declaration.
    /// </summary>
    /// <param name="kind">The kind of operation.</param>
    /// <param name="name">The name of the operation.</param>
    /// <param name="declaration">The effective <see cref="AuthorizationDeclaration"/>.</param>
    /// <returns>The <see cref="OperationAuthorization"/>.</returns>
    internal static OperationAuthorization OperationFrom(string kind, string name, AuthorizationDeclaration declaration) =>
        new(
            kind,
            name,
            Distinct(declaration.Requirements.SelectMany(requirement => requirement.AnyOfRoles)),
            Distinct(declaration.Requirements.Select(requirement => requirement.Policy ?? string.Empty)),
            Distinct(declaration.RequiredScopes),
            declaration.AllowsAnonymous);

    static RoleDeclaration Normalize(RoleDeclaration declaration)
    {
        ArgumentNullException.ThrowIfNull(declaration);
        if (string.IsNullOrWhiteSpace(declaration.Name))
        {
            throw new InvalidAuthorizationConfiguration("A declared role has a blank name.");
        }

        var carries = RoleDeclaration.CarriesOf(declaration);
        if (carries.Any(string.IsNullOrWhiteSpace))
        {
            throw new InvalidAuthorizationConfiguration($"The role '{declaration.Name}' carries a role with a blank name.");
        }

        if (carries.Contains(declaration.Name, StringComparer.Ordinal))
        {
            throw new InvalidAuthorizationConfiguration($"The role '{declaration.Name}' carries itself.");
        }

        return declaration with
        {
            Description = declaration.Description ?? string.Empty,
            Carries = Distinct(carries)
        };
    }

    static string ContentOf(OperationAuthorization operation) =>
        $"{string.Join(',', operation.Roles)}|{string.Join(',', operation.Policies)}|{string.Join(',', operation.Scopes)}|{operation.AllowsAnonymous}";

    static string[] Distinct(IEnumerable<string> values) =>
        [.. values.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
}
