// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization.for_RoleNames.given;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization.for_AuthorizationManifestProvider;

public class when_getting_the_manifest_of_role_types : Specification
{
    AuthorizationManifest _result;

    void Establish()
    {
        var services = Substitute.For<IServiceProvider>();
        var declarations = given.verified_callers.Declarations();
        services.GetService(typeof(AuthorizationDeclarations)).Returns(declarations);
        services.GetService(typeof(IEnumerable<IOperationAuthorizationSource>)).Returns(Array.Empty<IOperationAuthorizationSource>());
        var scope = Substitute.For<IServiceScope>();
        scope.ServiceProvider.Returns(services);
        var scopeFactory = Substitute.For<IServiceScopeFactory>();
        scopeFactory.CreateScope().Returns(scope);

        var provider = new AuthorizationManifestProvider(scopeFactory, [], () => [], () => [typeof(Maintainer), typeof(Reader), typeof(Role), typeof(string)]);
        _result = provider.Current;
    }

    [Fact] void should_declare_every_concrete_role_type_ordered_by_name() => _result.Roles.Select(role => role.Name).ShouldEqual(["Reader", "workspace-maintainer"]);
    [Fact] void should_read_what_the_type_says() => _result.Roles[1].ShouldEqual(new RoleDeclaration("workspace-maintainer", "Runs the workspace", ["Reader", "cratis-identity:access-administrator"], true));
}
