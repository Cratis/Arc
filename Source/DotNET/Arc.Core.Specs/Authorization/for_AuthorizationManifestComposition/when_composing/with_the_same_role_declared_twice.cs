// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_AuthorizationManifestComposition.when_composing;

public class with_the_same_role_declared_twice : Specification
{
    AuthorizationManifest _result;

    void Because() => _result = AuthorizationManifestComposition.Compose(
        [
            new("Maintainer", "Runs the workspace", ["Auditor", "Reader"]),
            new("Maintainer", "Runs the workspace", ["Reader", "Auditor"])
        ],
        []);

    [Fact] void should_declare_the_role_once() => _result.Roles.ShouldEqual<RoleDeclaration>([new RoleDeclaration("Maintainer", "Runs the workspace", ["Auditor", "Reader"])]);
}
