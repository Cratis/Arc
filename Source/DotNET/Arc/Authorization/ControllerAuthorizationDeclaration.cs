// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using MvcAllowAnonymous = Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute;
using MvcAuthorize = Microsoft.AspNetCore.Authorization.AuthorizeAttribute;

namespace Cratis.Arc.Authorization;

/// <summary>
/// Describes authorization on a controller action for the manifest, without changing pipeline enforcement.
/// </summary>
internal static class ControllerAuthorizationDeclaration
{
    /// <summary>
    /// Describes a command, for which Microsoft anonymous metadata takes precedence.
    /// </summary>
    /// <param name="declarations">The Arc declaration resolver.</param>
    /// <param name="action">The action method.</param>
    /// <param name="controller">The concrete controller type.</param>
    /// <returns>The command's declaration.</returns>
    internal static AuthorizationDeclaration DescribeCommand(AuthorizationDeclarations declarations, MethodInfo action, Type controller) =>
        AllowsMvcAnonymous(action, controller)
            ? new AuthorizationDeclaration(true, true, []) { RequiredScopes = AuthorizationDeclarations.RequiredScopesOf(controller, action) }
            : WithMvcRequirements(declarations.For(action, controller), action, controller, arcRolesEnforced: false);

    /// <summary>
    /// Describes a query, which must account for both MVC and Arc hub authorization.
    /// </summary>
    /// <param name="declarations">The Arc declaration resolver.</param>
    /// <param name="action">The action method.</param>
    /// <param name="controller">The concrete controller type.</param>
    /// <returns>The query's declaration.</returns>
    internal static AuthorizationDeclaration DescribeQuery(AuthorizationDeclarations declarations, MethodInfo action, Type controller)
    {
        var declaration = declarations.For(action, controller);
        return AllowsMvcAnonymous(action, controller)
            ? declaration
            : WithMvcRequirements(declaration, action, controller, arcRolesEnforced: true) with { AllowsAnonymous = false };
    }

    static bool AllowsMvcAnonymous(MethodInfo action, Type controller) =>
        Attribute.IsDefined(action, typeof(MvcAllowAnonymous), inherit: true) || Attribute.IsDefined(controller, typeof(MvcAllowAnonymous), inherit: true);

    static AuthorizationDeclaration WithMvcRequirements(AuthorizationDeclaration declaration, MethodInfo action, Type controller, bool arcRolesEnforced)
    {
        var mvcActionAttributes = action.GetCustomAttributes<MvcAuthorize>(inherit: true).ToArray();

        // Controller commands are authorized by MVC only, so Arc roles on the action never replace the controller's MVC roles.
        var actionHasRoles = arcRolesEnforced
            ? declaration.Requirements.Any(requirement => requirement.AnyOfRoles.Count > 0)
            : mvcActionAttributes.Any(attribute => !string.IsNullOrWhiteSpace(attribute.Roles));
        var actionRequirements = mvcActionAttributes
            .Select(attribute => AuthorizationRequirement.FromAttribute(attribute.Roles, attribute.Policy, attribute.AuthenticationSchemes));

        // The manifest cannot express AND between role sets. Prefer action roles to MVC controller roles where both are enforced.
        var controllerRequirements = controller.GetCustomAttributes<MvcAuthorize>(inherit: true)
            .Select(attribute => AuthorizationRequirement.FromAttribute(actionHasRoles ? null : attribute.Roles, attribute.Policy, attribute.AuthenticationSchemes));
        AuthorizationRequirement[] mvcRequirements = [.. actionRequirements, .. controllerRequirements];
        return mvcRequirements.Length == 0
            ? declaration
            : declaration with { AllowsAnonymous = false, IsExplicit = true, Requirements = [.. declaration.Requirements, .. mvcRequirements] };
    }
}
