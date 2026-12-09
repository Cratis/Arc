// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Http;

namespace Cratis.Arc.Authentication.for_Authentication.given;

public class an_enriching_authentication_system : Specification
{
    protected IInstancesOf<IAuthenticationHandler> _handlers;
    protected IInstancesOf<ITransformClaims> _transformations;
    protected IInstancesOf<IProvideRoles> _rolesProviders;
    protected IHttpRequestContext _context;
    protected ClaimsPrincipal _credential;
    protected Authentication _authentication;

    void Establish()
    {
        _handlers = Substitute.For<IInstancesOf<IAuthenticationHandler>>();
        _transformations = Substitute.For<IInstancesOf<ITransformClaims>>();
        _rolesProviders = Substitute.For<IInstancesOf<IProvideRoles>>();
        _context = Substitute.For<IHttpRequestContext>();
        _context.Items.Returns(new Dictionary<object, object?>());

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ada"), new Claim(ClaimTypes.Role, "Viewer")], "test", ClaimTypes.Name, ClaimTypes.Role);
        _credential = new ClaimsPrincipal(identity);

        var handler = Substitute.For<IAuthenticationHandler>();
        handler.HandleAuthentication(_context).Returns(AuthenticationResult.Succeeded(_credential));
        _handlers.GetEnumerator().Returns(_ => new List<IAuthenticationHandler> { handler }.GetEnumerator());
        With(_transformations);
        With(_rolesProviders);
        _authentication = new Authentication(_handlers, _transformations, _rolesProviders);
    }

    protected static void With<T>(IInstancesOf<T> instances, params T[] items)
        where T : class =>
        instances.GetEnumerator().Returns(_ => ((IEnumerable<T>)items).GetEnumerator());

    protected static IProvideRoles Grants(params string[] roles)
    {
        var provider = Substitute.For<IProvideRoles>();
        provider.GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<IHttpRequestContext>()).Returns(RolesResult.Provided(roles));
        return provider;
    }
}
