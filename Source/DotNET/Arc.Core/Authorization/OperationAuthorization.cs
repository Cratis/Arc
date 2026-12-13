// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents what a command or query declares about who may perform it, in the <see cref="IAuthorizationManifest"/>.
/// </summary>
/// <remarks>
/// Every list is ordinally ordered and distinct. <see cref="Roles"/> are the roles named on the operation, whether a
/// caller needs one of them or several; it describes the operation, it does not replace its authorization. Two values
/// are equal when every value, including the lists in order, is equal.
/// </remarks>
/// <param name="Kind">The kind of operation: <see cref="CommandKind"/> or <see cref="QueryKind"/>.</param>
/// <param name="Name">The full name of the command type, or the fully qualified name of the query.</param>
/// <param name="Roles">The roles the operation names.</param>
/// <param name="Policies">The authorization policies the operation names.</param>
/// <param name="Scopes">The scopes a verified caller must hold.</param>
/// <param name="AllowsAnonymous">Whether the operation allows anonymous callers.</param>
public record OperationAuthorization(
    string Kind,
    string Name,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Policies,
    IReadOnlyList<string> Scopes,
    bool AllowsAnonymous)
{
    /// <summary>
    /// The <see cref="Kind"/> of a command.
    /// </summary>
    public const string CommandKind = "Command";

    /// <summary>
    /// The <see cref="Kind"/> of a query.
    /// </summary>
    public const string QueryKind = "Query";

    /// <inheritdoc/>
    public virtual bool Equals(OperationAuthorization? other) =>
        other is not null &&
        EqualityContract == other.EqualityContract &&
        string.Equals(Kind, other.Kind, StringComparison.Ordinal) &&
        string.Equals(Name, other.Name, StringComparison.Ordinal) &&
        AllowsAnonymous == other.AllowsAnonymous &&
        Roles.SequenceEqual(other.Roles, StringComparer.Ordinal) &&
        Policies.SequenceEqual(other.Policies, StringComparer.Ordinal) &&
        Scopes.SequenceEqual(other.Scopes, StringComparer.Ordinal);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Kind, Name, AllowsAnonymous, Roles.Count, Policies.Count, Scopes.Count);
}
