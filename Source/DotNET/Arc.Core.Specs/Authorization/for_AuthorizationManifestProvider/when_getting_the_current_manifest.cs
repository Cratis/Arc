// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Microsoft.Extensions.DependencyInjection;

[assembly: DeclareRole("SpecsMaintainer", Description = "Declared on the assembly", Carries = ["cratis-identity:access-administrator"])]

namespace Cratis.Arc.Authorization.for_AuthorizationManifestProvider;

public class when_getting_the_current_manifest : Specification
{
    IServiceScopeFactory _scopeFactory;
    AuthorizationManifestProvider _provider;
    AuthorizationManifest _result;

    void Establish()
    {
        var services = Substitute.For<IServiceProvider>();
        var declarations = Authorization.given.verified_callers.Declarations();
        services.GetService(typeof(AuthorizationDeclarations)).Returns(declarations);
        services.GetService(typeof(IEnumerable<IOperationAuthorizationSource>)).Returns(new IOperationAuthorizationSource[] { new EditorCommands() });
        var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(services);
        _scopeFactory = Substitute.For<IServiceScopeFactory>();
        _scopeFactory.CreateScope().Returns(scope);

        _provider = new(
            _scopeFactory,
            [new RoleDeclarationRegistration(new("Auditor", "Declared with the builder"))],
            () => [typeof(when_getting_the_current_manifest).Assembly],
            () => []);
    }

    void Because()
    {
        _ = _provider.Current;
        _result = _provider.Current;
    }

    [Fact] void should_hold_the_roles_declared_on_the_assembly_with_the_builder_and_referenced_by_operations() =>
        _result.Roles.Select(role => role.Name).ShouldEqual(["Auditor", "Editor", "SpecsMaintainer"]);

    [Fact] void should_read_the_declaration_on_the_assembly() =>
        _result.Roles[2].ShouldEqual(new RoleDeclaration("SpecsMaintainer", "Declared on the assembly", ["cratis-identity:access-administrator"]));

    [Fact] void should_hold_the_operation() =>
        _result.Operations.ShouldEqual<OperationAuthorization>([new OperationAuthorization(OperationAuthorization.CommandKind, typeof(EditDocument).FullName!, ["Editor"], [], [], false)]);

    [Fact] void should_build_the_manifest_once() => _scopeFactory.Received(1).CreateScope();

    [Roles("Editor")]
    public class EditDocument;

    class EditorCommands : IOperationAuthorizationSource
    {
        public IEnumerable<OperationAuthorization> OperationsFrom(IServiceProvider services, AuthorizationDeclarations declarations) =>
            [AuthorizationManifestComposition.OperationFrom(OperationAuthorization.CommandKind, typeof(EditDocument).FullName!, declarations.For(typeof(EditDocument)))];
    }
}
