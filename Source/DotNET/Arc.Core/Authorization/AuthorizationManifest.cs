// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents the roles an application declares and what its commands and queries declare about authorization.
/// </summary>
/// <remarks>
/// <see cref="Roles"/> are ordered ordinally by name and hold every declared role and every role a command or query names
/// without declaring it. <see cref="Operations"/> are ordered ordinally by kind, then by name. Two manifests are equal
/// when their roles and operations are equal in order, so a changed manifest can be told from an unchanged one.
/// </remarks>
/// <param name="Roles">The roles.</param>
/// <param name="Operations">The commands and queries.</param>
public record AuthorizationManifest(IReadOnlyList<RoleDeclaration> Roles, IReadOnlyList<OperationAuthorization> Operations)
{
    /// <summary>
    /// Gets a manifest without roles or operations.
    /// </summary>
    public static readonly AuthorizationManifest Empty = new([], []);

    /// <inheritdoc/>
    public virtual bool Equals(AuthorizationManifest? other) =>
        other is not null &&
        EqualityContract == other.EqualityContract &&
        Roles.SequenceEqual(other.Roles) &&
        Operations.SequenceEqual(other.Operations);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Roles.Count, Operations.Count);
}
