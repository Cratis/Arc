// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization.for_RoleNames.given;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Authorization.for_AuthorizationManifestProvider;

public class when_a_role_type_and_a_declaration_disagree : Specification
{
    AuthorizationManifestProvider _provider;
    Exception _result;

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

        _provider = new AuthorizationManifestProvider(
            scopeFactory,
            [new RoleDeclarationRegistration(new("Reader", "Says something else"))],
            () => [],
            () => [typeof(Reader)]);
    }

    void Because() => _result = Catch.Exception(() => _ = _provider.Current);

    [Fact] void should_refuse_it() => _result.ShouldBeOfExactType<InvalidAuthorizationConfiguration>();
}
