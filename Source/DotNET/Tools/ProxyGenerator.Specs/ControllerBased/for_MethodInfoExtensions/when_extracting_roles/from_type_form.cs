// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Authorization;

namespace Cratis.Arc.ProxyGenerator.ControllerBased.for_MethodInfoExtensions.when_extracting_roles;

public class from_type_form : Specification
{
    IEnumerable<string> _single;
    IEnumerable<string> _multiple;

    void Because()
    {
        _single = typeof(RoleSecuredTypes).GetMethod(nameof(RoleSecuredTypes.SingleRoleFromType)).GetRoles();
        _multiple = typeof(RoleSecuredTypes).GetMethod(nameof(RoleSecuredTypes.MultipleRolesFromTypes)).GetRoles();
    }

    [Fact] void should_yield_the_name_of_the_type() => _single.ShouldContainOnly(["Librarian"]);
    [Fact] void should_yield_the_name_a_role_pins() => _multiple.ShouldContainOnly(["Librarian", "admin"]);

    [Theory]
    [InlineData(nameof(RoleSecuredTypes.NamedRoleInsteadOfRoleType), "Editor")]
    [InlineData(nameof(RoleSecuredTypes.NoRolesInsteadOfRoleType), "")]
    [InlineData(nameof(RoleSecuredTypes.NamedRoleInsteadOfMultipleRoleTypes), "Editor")]
    void should_advertise_only_the_explicitly_named_roles(string name, string namedRoles)
    {
        var method = typeof(RoleSecuredTypes).GetMethod(name)!;
        method.GetCustomAttribute<AuthorizeAttribute>()!.Roles.ShouldEqual(namedRoles);
        method.GetRoles().ShouldContainOnly(namedRoles.Split(',', StringSplitOptions.RemoveEmptyEntries));
    }
}
