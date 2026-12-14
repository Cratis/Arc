// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization.for_RoleNames.given;

namespace Cratis.Arc.Authorization.for_RolesAttribute;

public class when_requiring_role_types : Specification
{
    AuthorizeAttribute _one;
    AuthorizeAttribute _two;
    AuthorizeAttribute _three;

    void Because()
    {
        _one = new RolesAttribute<Reader>();
        _two = new RolesAttribute<Maintainer, Reader>();
        _three = new RolesAttribute<Maintainer, Reader, Maintainer>();
    }

    [Fact] void should_require_the_role_of_the_type() => _one.Roles.ShouldEqual("Reader");
    [Fact] void should_require_any_of_two() => _two.Roles.ShouldEqual("workspace-maintainer,Reader");
    [Fact] void should_require_any_of_three() => _three.Roles.ShouldEqual("workspace-maintainer,Reader,workspace-maintainer");
}
