// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization.for_RoleNames.given;

namespace Cratis.Arc.Authorization.for_RoleNames.when_reading_a_role_type;

public class with_everything_stated : Specification
{
    string _joined;
    RoleDeclaration _declaration;

    void Because()
    {
        _joined = RoleNames.Join(typeof(Maintainer), typeof(Reader));
        _declaration = RoleNames.DeclarationOf(typeof(Maintainer));
    }

    [Fact] void should_use_the_name_the_role_pins() => _declaration.Name.ShouldEqual("workspace-maintainer");
    [Fact] void should_use_the_description_it_gives() => _declaration.Description.ShouldEqual("Runs the workspace");
    [Fact] void should_be_operator_only() => _declaration.OperatorOnly.ShouldBeTrue();
    [Fact] void should_carry_roles_by_name_and_by_type() => _declaration.Carries.ShouldContainOnly(["cratis-identity:access-administrator", "Reader"]);
    [Fact] void should_join_the_names_for_the_authorize_attribute() => _joined.ShouldEqual("workspace-maintainer,Reader");
}
