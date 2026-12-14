// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization.for_RoleNames.given;

namespace Cratis.Arc.Authorization.for_RoleNames.when_reading_a_role_type;

public class with_defaults : Specification
{
    string _name;
    RoleDeclaration _declaration;

    void Because()
    {
        _name = RoleNames.Of<Reader>();
        _declaration = RoleNames.DeclarationOf(typeof(Reader));
    }

    [Fact] void should_name_the_role_after_the_type() => _name.ShouldEqual("Reader");
    [Fact] void should_declare_the_role() => _declaration.ShouldEqual(new RoleDeclaration("Reader"));
}
