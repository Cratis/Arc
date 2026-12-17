// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents a role an application declares, for the <see cref="IAuthorizationManifest"/>.
/// </summary>
/// <remarks>
/// A declaration describes a role to whatever manages role assignments for the application; it does not grant the
/// role to anyone. Two declarations are equal when every value, including the carried roles in order, is equal.
/// </remarks>
/// <param name="Name">The name of the role, as named by <see cref="RolesAttribute"/>. Role names are case-sensitive.</param>
/// <param name="Description">A description of what the role is for.</param>
/// <param name="Carries">Other roles a holder of this role also holds. <see langword="null"/> means none.</param>
/// <param name="OperatorOnly">Whether only the operator of the application may assign the role.</param>
/// <param name="SystemOwner">Whether the role is for the organization that owns the solution: it is surfaced and assignable only in the system owner tenant.</param>
public record RoleDeclaration(string Name, string Description = "", IReadOnlyList<string>? Carries = null, bool OperatorOnly = false, bool SystemOwner = false)
{
    /// <summary>
    /// Gets the other roles a holder of this role also holds. Never <see langword="null"/>; a missing value is empty.
    /// </summary>
    public IReadOnlyList<string> Carries { get; init; } = Carries ?? [];

    /// <inheritdoc/>
    public virtual bool Equals(RoleDeclaration? other) =>
        other is not null &&
        EqualityContract == other.EqualityContract &&
        string.Equals(Name, other.Name, StringComparison.Ordinal) &&
        string.Equals(Description, other.Description, StringComparison.Ordinal) &&
        OperatorOnly == other.OperatorOnly &&
        SystemOwner == other.SystemOwner &&
        CarriesOf(this).SequenceEqual(CarriesOf(other), StringComparer.Ordinal);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var hash = default(HashCode);
        hash.Add(Name, StringComparer.Ordinal);
        hash.Add(Description, StringComparer.Ordinal);
        hash.Add(OperatorOnly);
        hash.Add(SystemOwner);
        foreach (var carried in CarriesOf(this))
        {
            hash.Add(carried, StringComparer.Ordinal);
        }

        return hash.ToHashCode();
    }

    /// <summary>
    /// Gets the carried roles, treating a <see langword="null"/> set through <c>init</c> as none.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <returns>The carried roles.</returns>
    internal static IReadOnlyList<string> CarriesOf(RoleDeclaration declaration) => declaration.Carries ?? [];
}
