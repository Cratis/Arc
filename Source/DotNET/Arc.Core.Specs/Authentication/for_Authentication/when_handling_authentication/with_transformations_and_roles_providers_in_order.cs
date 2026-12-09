// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication.for_Authentication.when_handling_authentication;

public class with_transformations_and_roles_providers_in_order : given.an_enriching_authentication_system
{
    List<string> _rolesSeenByProviders;
    AuthenticationResult _result;

    void Establish()
    {
        _rolesSeenByProviders = [];
        var transformation = Substitute.For<ITransformClaims>();
        transformation.Transform(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>()).Returns(call =>
        {
            var principal = new ClaimsPrincipal(call.Arg<ClaimsPrincipal>());
            principal.AddIdentity(new ClaimsIdentity([new Claim(ClaimTypes.Role, "FromTransformation")], "test", ClaimTypes.Name, ClaimTypes.Role));
            return ClaimsTransformationResult.Succeeded(principal);
        });
        With(_transformations, transformation);

        var first = Substitute.For<IProvideRoles>();
        first.GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>()).Returns(call =>
        {
            _rolesSeenByProviders.Add(string.Join(',', call.Arg<ClaimsPrincipal>().FindAll(ClaimTypes.Role).Select(_ => _.Value)));
            return RolesResult.Provided(["Editor"]);
        });
        var second = Substitute.For<IProvideRoles>();
        second.GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>()).Returns(call =>
        {
            _rolesSeenByProviders.Add(string.Join(',', call.Arg<ClaimsPrincipal>().FindAll(ClaimTypes.Role).Select(_ => _.Value)));
            return RolesResult.Provided(["Admin"]);
        });
        With(_rolesProviders, first, second);
    }

    async Task Because() => _result = await _authentication.HandleAuthentication(_context);

    [Fact] void should_run_the_providers_after_the_transformations() => _rolesSeenByProviders[0].ShouldEqual("Viewer,FromTransformation");
    [Fact] void should_give_each_provider_the_roles_the_ones_before_added() => _rolesSeenByProviders[1].ShouldEqual("Viewer,FromTransformation,Editor");
    [Fact] void should_end_with_every_role() => new[] { "Viewer", "FromTransformation", "Editor", "Admin" }.All(_result.Principal!.IsInRole).ShouldBeTrue();
}
