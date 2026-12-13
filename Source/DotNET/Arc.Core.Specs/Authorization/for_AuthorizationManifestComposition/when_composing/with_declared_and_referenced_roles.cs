// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Authorization.for_AuthorizationManifestComposition.when_composing;

public class with_declared_and_referenced_roles : Specification
{
    AuthorizationManifest _result;

    void Because() => _result = AuthorizationManifestComposition.Compose(
        [
            new("Maintainer", "Runs the workspace", ["cratis-identity:access-administrator", "Auditor", "Auditor"], OperatorOnly: true),
            new("Auditor", "Reads the history")
        ],
        [
            new("Query", "Workspaces.AllWorkspaces", ["Reader", "Maintainer"], [], [], false),
            new("Command", "Workspaces.RenameWorkspace", ["Maintainer"], ["Workspace.Owner"], ["workspaces:write"], false),
            new("Command", "Workspaces.OpenWorkspace", [], [], [], true)
        ]);

    [Fact] void should_order_the_roles_by_name() => _result.Roles.Select(role => role.Name).ShouldEqual(["Auditor", "Maintainer", "Reader"]);
    [Fact] void should_keep_the_description_of_a_declared_role() => _result.Roles[1].Description.ShouldEqual("Runs the workspace");
    [Fact] void should_carry_each_role_once_in_order() => _result.Roles[1].Carries.ShouldEqual<string>(["Auditor", "cratis-identity:access-administrator"]);
    [Fact] void should_keep_the_operator_restriction() => _result.Roles[1].OperatorOnly.ShouldBeTrue();
    [Fact] void should_carry_nothing_when_a_declaration_names_no_carried_roles() => _result.Roles[0].Carries.ShouldBeEmpty();
    [Fact] void should_add_a_role_only_referenced_by_an_operation_without_a_description() => _result.Roles[2].ShouldEqual(new RoleDeclaration("Reader"));
    [Fact] void should_order_the_operations_by_kind_and_name() => _result.Operations.Select(operation => operation.Name).ShouldEqual(["Workspaces.OpenWorkspace", "Workspaces.RenameWorkspace", "Workspaces.AllWorkspaces"]);
}
