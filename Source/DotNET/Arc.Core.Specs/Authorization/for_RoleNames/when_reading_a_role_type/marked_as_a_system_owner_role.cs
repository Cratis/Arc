// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization.for_RoleNames.given;

namespace Cratis.Arc.Authorization.for_RoleNames.when_reading_a_role_type;

public class marked_as_a_system_owner_role : Specification
{
    RoleDeclaration _support;
    RoleDeclaration _maintainer;
    RoleDeclaration _declared;

    void Because()
    {
        _support = RoleNames.DeclarationOf(typeof(Support));
        _maintainer = RoleNames.DeclarationOf(typeof(Maintainer));
        _declared = new DeclareSystemOwnerRoleAttribute("Staff") { Description = "Runs the service", OperatorOnly = true }.ToDeclaration();
    }

    [Fact] void should_be_a_system_owner_role() => _support.SystemOwner.ShouldBeTrue();
    [Fact] void should_not_make_other_roles_system_owner_roles() => _maintainer.SystemOwner.ShouldBeFalse();
    [Fact] void should_declare_a_system_owner_role_with_the_assembly_attribute() => _declared.SystemOwner.ShouldBeTrue();
    [Fact] void should_keep_what_the_assembly_attribute_states() => _declared.Description.ShouldEqual("Runs the service");
    [Fact] void should_keep_that_only_the_operator_assigns_it() => _declared.OperatorOnly.ShouldBeTrue();
    [Fact] void should_differ_from_the_same_role_that_is_not_for_the_system_owner() => _declared.ShouldNotEqual(_declared with { SystemOwner = false });
}
