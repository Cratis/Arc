// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Represents a role an application declares, for the <see cref="IAuthorizationManifest"/>.
/// </summary>
/// <remarks>
/// A declaration describes a role to whatever manages role assignments for the application; it does not grant the
/// role to anyone. Two declarations are equal when every value, including the carried roles in order, is equal.
/// </remarks>
public record RoleDeclaration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="RoleDeclaration"/> record.
    /// </summary>
    /// <param name="Name">The name of the role, as named by <see cref="RolesAttribute"/>. Role names are case-sensitive.</param>
    /// <param name="Description">A description of what the role is for.</param>
    /// <param name="Carries">Other roles a holder of this role also holds. <see langword="null"/> means none.</param>
    /// <param name="OperatorOnly">Whether only the operator of the application may assign the role.</param>
    /// <param name="SystemOwner">Whether the role is for the organization that owns the solution: it is surfaced and assignable only in the system owner tenant.</param>
    [JsonConstructor]
#pragma warning disable SA1313 // Named as the properties they set, as a positional record would
    public RoleDeclaration(string Name, string Description = "", IReadOnlyList<string>? Carries = null, bool OperatorOnly = false, bool SystemOwner = false)
#pragma warning restore SA1313
    {
        this.Name = Name;
        this.Description = Description;
        this.Carries = Carries ?? [];
        this.OperatorOnly = OperatorOnly;
        this.SystemOwner = SystemOwner;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="RoleDeclaration"/> record for a role that is not a system owner role.
    /// </summary>
    /// <param name="Name">The name of the role, as named by <see cref="RolesAttribute"/>. Role names are case-sensitive.</param>
    /// <param name="Description">A description of what the role is for.</param>
    /// <param name="Carries">Other roles a holder of this role also holds. <see langword="null"/> means none.</param>
    /// <param name="OperatorOnly">Whether only the operator of the application may assign the role.</param>
    /// <remarks>Kept for callers compiled against 25.66 and earlier.</remarks>
#pragma warning disable SA1313 // Named as the properties they set, as a positional record would
    public RoleDeclaration(string Name, string Description, IReadOnlyList<string>? Carries, bool OperatorOnly)
#pragma warning restore SA1313
        : this(Name, Description, Carries, OperatorOnly, false)
    {
    }

    /// <summary>
    /// Gets the name of the role, as named by <see cref="RolesAttribute"/>. Role names are case-sensitive.
    /// </summary>
    public string Name { get; init; }

    /// <summary>
    /// Gets a description of what the role is for.
    /// </summary>
    public string Description { get; init; }

    /// <summary>
    /// Gets a value indicating whether only the operator of the application may assign the role.
    /// </summary>
    public bool OperatorOnly { get; init; }

    /// <summary>
    /// Gets a value indicating whether the role is for the organization that owns the solution: it is surfaced and assignable only in the system owner tenant.
    /// </summary>
    public bool SystemOwner { get; init; }

    /// <summary>
    /// Gets the other roles a holder of this role also holds. Never <see langword="null"/>; a missing value is empty.
    /// </summary>
    /// <remarks>Declared last so serialized output keeps the member order of the positional record it replaced.</remarks>
    public IReadOnlyList<string> Carries { get; init; }

    /// <summary>
    /// Deconstructs the declaration into its values.
    /// </summary>
    /// <param name="Name">The name of the role.</param>
    /// <param name="Description">A description of what the role is for.</param>
    /// <param name="Carries">Other roles a holder of this role also holds.</param>
    /// <param name="OperatorOnly">Whether only the operator of the application may assign the role.</param>
    /// <param name="SystemOwner">Whether the role is for the organization that owns the solution.</param>
#pragma warning disable SA1313 // Named as the properties they read, as a positional record would
    public void Deconstruct(out string Name, out string Description, out IReadOnlyList<string>? Carries, out bool OperatorOnly, out bool SystemOwner)
#pragma warning restore SA1313
    {
        Name = this.Name;
        Description = this.Description;
        Carries = this.Carries;
        OperatorOnly = this.OperatorOnly;
        SystemOwner = this.SystemOwner;
    }

    /// <summary>
    /// Deconstructs the declaration into the values a 25.66 and earlier declaration had.
    /// </summary>
    /// <param name="Name">The name of the role.</param>
    /// <param name="Description">A description of what the role is for.</param>
    /// <param name="Carries">Other roles a holder of this role also holds.</param>
    /// <param name="OperatorOnly">Whether only the operator of the application may assign the role.</param>
    /// <remarks>Kept for callers compiled against 25.66 and earlier.</remarks>
#pragma warning disable SA1313 // Named as the positional parameters they mirror
    public void Deconstruct(out string Name, out string Description, out IReadOnlyList<string>? Carries, out bool OperatorOnly)
#pragma warning restore SA1313
    {
        Name = this.Name;
        Description = this.Description;
        Carries = this.Carries;
        OperatorOnly = this.OperatorOnly;
    }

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
    /// Gets the carried roles, treating a <see langword="null"/> set through <see langword="init"/> as none.
    /// </summary>
    /// <param name="declaration">The declaration.</param>
    /// <returns>The carried roles.</returns>
    internal static IReadOnlyList<string> CarriesOf(RoleDeclaration declaration) => declaration.Carries ?? [];
}
