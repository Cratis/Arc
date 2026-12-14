// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Policies;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis;

/// <summary>
/// Reads what an artifact requires of the caller.
/// </summary>
/// <remarks>
/// Roles are declared in two shapes - the constructor form <c>[Roles("Librarian")]</c> and the named argument form
/// <c>[Authorize(Roles = "Librarian")]</c> - and both are read. Reading only one of them silently drops half the
/// authorization in an application, which is a bug the proxy generator has and this deliberately does not repeat.
/// A named policy is carried by its name alone, because the attribute says nothing else about it.
/// </remarks>
public static class AuthorizationReader
{
    /// <summary>
    /// The name of the property carrying a comma separated list of roles.
    /// </summary>
    public const string RolesProperty = "Roles";

    /// <summary>
    /// The name of the property naming the policy the caller has to satisfy.
    /// </summary>
    public const string PolicyProperty = "Policy";

    /// <summary>
    /// Reads what an artifact and the type declaring it require of the caller.
    /// </summary>
    /// <param name="symbol">The artifact to read.</param>
    /// <param name="declaring">The type declaring it, when the artifact is a member.</param>
    /// <returns>The <see cref="AuthorizationModel"/>, or <see langword="null"/> when nothing is required.</returns>
    public static AuthorizationModel? Read(ISymbol symbol, ISymbol? declaring = null) => Read(symbol, declaring, null);

    /// <summary>
    /// Reads caller requirements with the whole-application proof of anonymous named policies.
    /// </summary>
    /// <param name="symbol">The artifact to read.</param>
    /// <param name="declaring">The type declaring it, when the artifact is a member.</param>
    /// <param name="anonymous">The anonymous-policy proof, or <see langword="null"/> to retain authentication.</param>
    /// <returns>The <see cref="AuthorizationModel"/>, or <see langword="null"/> when nothing is required.</returns>
    internal static AuthorizationModel? Read(ISymbol symbol, ISymbol? declaring, AnonymousPolicyClassification? anonymous)
    {
        if (symbol.HasAttribute(WellKnownTypeNames.AllowAnonymousAttribute))
        {
            return null;
        }

        var attributes = Attributes(symbol).Concat(declaring is null ? [] : Attributes(declaring)).ToList();
        if (attributes.Count == 0)
        {
            return null;
        }

        var roles = attributes
            .SelectMany(Roles)
            .Where(_ => _.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        var policies = attributes
            .Select(_ => _.GetNamedArgument(PolicyProperty) as string)
            .OfType<string>()
            .Where(_ => _.Trim().Length > 0)
            .Select(_ => _.Trim())
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToList();

        var admitsAnonymous = anonymous?.Allows(attributes) == true &&
            !HasAdditionalGate(symbol) && !HasAdditionalGate(declaring) &&
            !InheritsAuthorization(symbol) && !InheritsAuthorization(declaring);
        return new(!admitsAnonymous, roles) { Policies = policies };
    }

    static bool HasAdditionalGate(ISymbol? symbol) =>
        symbol?.GetAttributes().Any(attribute =>
            attribute.AttributeClass.Is("Microsoft.AspNetCore.Authorization.AuthorizeAttribute") ||
            attribute.AttributeClass.FindBase("Microsoft.AspNetCore.Authorization.AuthorizeAttribute") is not null ||
            attribute.AttributeClass.Is("Cratis.Arc.Authorization.RequiresScopeAttribute")) == true;

    static bool InheritsAuthorization(ISymbol? symbol)
    {
        if (symbol is IMethodSymbol { OverriddenMethod: not null })
        {
            return true;
        }

        for (var type = (symbol as INamedTypeSymbol)?.BaseType; type is not null; type = type.BaseType)
        {
            if (Attributes(type).Any() || HasAdditionalGate(type))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets every authorize attribute applied to a symbol, including the roles form deriving from it.
    /// </summary>
    /// <param name="symbol">The symbol to read.</param>
    /// <returns>The attributes.</returns>
    static IEnumerable<AttributeData> Attributes(ISymbol symbol) =>
        symbol.GetAttributes().Where(_ =>
            _.AttributeClass.Is(WellKnownTypeNames.AuthorizeAttribute) ||
            _.AttributeClass.Is(WellKnownTypeNames.RolesAttribute) ||
            _.AttributeClass.FindBase(WellKnownTypeNames.AuthorizeAttribute) is not null);

    /// <summary>
    /// Gets the roles an authorize attribute names, in either shape it can be written.
    /// </summary>
    /// <param name="attribute">The attribute to read.</param>
    /// <returns>The role names.</returns>
    static IEnumerable<string> Roles(AttributeData attribute)
    {
        var named = attribute.GetNamedArgument(RolesProperty) as string;
        var positional = attribute.ConstructorArguments
            .SelectMany(_ => _.Kind == TypedConstantKind.Array ? _.Values.Select(value => value.Value) : [_.Value])
            .OfType<string>();

        return Split(named).Concat(positional.SelectMany(Split)).Concat(RoleTypes(attribute));
    }

    /// <summary>
    /// Gets the roles of the role types a <c>[Roles&lt;TRole&gt;]</c> attribute is closed over.
    /// </summary>
    /// <param name="attribute">The attribute to read.</param>
    /// <returns>The role names.</returns>
    static IEnumerable<string> RoleTypes(AttributeData attribute) =>
        attribute.AttributeClass is { IsGenericType: true } attributeClass &&
        attributeClass.OriginalDefinition.FullMetadataName().StartsWith(WellKnownTypeNames.RolesAttribute + "`", StringComparison.Ordinal)
            ? attributeClass.TypeArguments.Select(RoleName)
            : [];

    /// <summary>
    /// Gets the name of the role a role type stands for: the name <c>[Role(Name = ...)]</c> pins, otherwise the name of the type.
    /// </summary>
    /// <param name="roleType">The role type.</param>
    /// <returns>The role name.</returns>
    static string RoleName(ITypeSymbol roleType) =>
        roleType.GetAttribute(WellKnownTypeNames.RoleAttribute)?.GetNamedArgument("Name") is string { Length: > 0 } pinned ? pinned : roleType.Name;

    /// <summary>
    /// Splits a comma separated list of roles.
    /// </summary>
    /// <param name="value">The value to split.</param>
    /// <returns>The role names.</returns>
    static IEnumerable<string> Split(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
