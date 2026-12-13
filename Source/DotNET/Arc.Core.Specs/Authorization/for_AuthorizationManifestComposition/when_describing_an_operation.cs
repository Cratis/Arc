// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_AuthorizationManifestComposition;

public class when_describing_an_operation : Specification
{
    OperationAuthorization _result;

    void Because() => _result = AuthorizationManifestComposition.OperationFrom(
        OperationAuthorization.CommandKind,
        "Workspaces.RenameWorkspace",
        new AuthorizationDeclaration(false, true, [
            new(["Reader", "Maintainer"]),
            new AuthorizationRequirement(["Maintainer"]) { Policy = "Workspace.Owner" }
        ])
        {
            RequiredScopes = ["workspaces:write"]
        });

    [Fact] void should_name_each_role_once_in_order() => _result.Roles.ShouldEqual<string>(["Maintainer", "Reader"]);
    [Fact] void should_name_the_policy() => _result.Policies.ShouldEqual<string>(["Workspace.Owner"]);
    [Fact] void should_name_the_scope() => _result.Scopes.ShouldEqual<string>(["workspaces:write"]);
}
