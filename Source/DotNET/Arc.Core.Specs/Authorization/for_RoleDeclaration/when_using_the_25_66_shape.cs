// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_RoleDeclaration;

/// <summary>
/// Callers compiled against 25.66 and earlier construct and deconstruct a declaration with four values.
/// </summary>
public class when_using_the_25_66_shape : Specification
{
    RoleDeclaration _declaration;
    string _name;
    string _description;
    IReadOnlyList<string>? _carries;
    bool _operatorOnly;

    void Because()
    {
        _declaration = new RoleDeclaration("Approver", "Approves requests", ["Reader"], true);
        (_name, _description, _carries, _operatorOnly) = _declaration;
    }

    [Fact] void should_not_be_a_system_owner_role() => _declaration.SystemOwner.ShouldBeFalse();
    [Fact] void should_equal_the_current_shape() => _declaration.ShouldEqual(new RoleDeclaration("Approver", "Approves requests", ["Reader"], OperatorOnly: true, SystemOwner: false));
    [Fact] void should_deconstruct_the_name() => _name.ShouldEqual("Approver");
    [Fact] void should_deconstruct_the_description() => _description.ShouldEqual("Approves requests");
    [Fact] void should_deconstruct_the_carried_roles() => _carries.ShouldContainOnly("Reader");
    [Fact] void should_deconstruct_operator_only() => _operatorOnly.ShouldBeTrue();
}
