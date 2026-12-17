// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Introspection;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Reads what a <see cref="Role"/> type says about its role.
/// </summary>
public static class RoleNames
{
    /// <summary>
    /// Gets the name of the role a <see cref="Role"/> type stands for.
    /// </summary>
    /// <typeparam name="TRole">The <see cref="Role"/> type.</typeparam>
    /// <returns>The role name.</returns>
    public static string Of<TRole>()
        where TRole : Role => Of(typeof(TRole));

    /// <summary>
    /// Gets the name of the role a <see cref="Role"/> type stands for: <see cref="RoleAttribute.Name"/> when it is given, otherwise the name of the type.
    /// </summary>
    /// <param name="type">The <see cref="Role"/> type.</param>
    /// <returns>The role name.</returns>
    public static string Of(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var name = type.GetCustomAttribute<RoleAttribute>(false)?.Name;
        return string.IsNullOrWhiteSpace(name) ? type.Name : name;
    }

    /// <summary>
    /// Gets the roles of several <see cref="Role"/> types, as the comma separated list <see cref="AuthorizeAttribute.Roles"/> holds.
    /// </summary>
    /// <param name="types">The <see cref="Role"/> types.</param>
    /// <returns>The comma separated role names.</returns>
    public static string Join(params Type[] types) => string.Join(',', types.Select(Of));

    /// <summary>
    /// Gets the <see cref="RoleDeclaration"/> a <see cref="Role"/> type declares.
    /// </summary>
    /// <param name="type">The <see cref="Role"/> type.</param>
    /// <returns>The <see cref="RoleDeclaration"/>.</returns>
    public static RoleDeclaration DeclarationOf(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var attribute = type.GetCustomAttribute<RoleAttribute>(false);
        var description = string.IsNullOrWhiteSpace(attribute?.Description)
            ? XmlDocumentationSummaries.Get(Path.Combine(AppContext.BaseDirectory, $"{type.Assembly.GetName().Name}.xml"), $"T:{type.FullName}")
            : attribute.Description;

        var carries = type.GetCustomAttributes<CarriesAttribute>(false).SelectMany(carried => carried.Roles)
            .Concat(type.GetCustomAttributes(false)
                .Where(carried => carried.GetType() is { IsGenericType: true } carriedType && carriedType.GetGenericTypeDefinition() == typeof(CarriesAttribute<>))
                .Select(carried => Of(carried.GetType().GetGenericArguments()[0])));

        return new(Of(type), description, [.. carries], attribute?.OperatorOnly ?? false, type.IsDefined(typeof(SystemOwnerRoleAttribute), false));
    }

    /// <summary>
    /// Finds the <see cref="Role"/> types among some types.
    /// </summary>
    /// <param name="types">The types to look through.</param>
    /// <returns>The concrete <see cref="Role"/> types.</returns>
    internal static IEnumerable<Type> RolesAmong(IEnumerable<Type> types) =>
        types.Where(type => type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(Role))).Distinct();
}
