// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;

namespace Cratis.Arc.Authentication.for_Authentication.when_handling_authentication;

public class with_a_roles_provider : given.an_enriching_authentication_system
{
    AuthenticationResult _result;

    void Establish() => With(_rolesProviders, Grants("Editor", "Viewer"));

    async Task Because() => _result = await _authentication.HandleAuthentication(_context);

    [Fact] void should_authenticate() => _result.IsAuthenticated.ShouldBeTrue();
    [Fact] void should_add_the_roles() => _result.Principal!.IsInRole("Editor").ShouldBeTrue();
    [Fact] void should_keep_the_roles_the_credential_carried() => _result.Principal!.IsInRole("Viewer").ShouldBeTrue();
    [Fact] void should_not_add_a_role_twice() => _result.Principal!.FindAll(ClaimTypes.Role).Count().ShouldEqual(2);
    [Fact] void should_not_change_the_principal_the_handler_returned() => _credential.FindAll(ClaimTypes.Role).Count().ShouldEqual(1);
}
