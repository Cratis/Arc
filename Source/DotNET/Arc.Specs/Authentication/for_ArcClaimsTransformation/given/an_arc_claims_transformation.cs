// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authentication;
using Cratis.Types;
using Microsoft.AspNetCore.Http;

namespace Cratis.Arc.AspNetCore.Authentication.for_ArcClaimsTransformation.given;

public class an_arc_claims_transformation : Specification
{
    protected IHttpContextAccessor _httpContextAccessor;
    protected IInstancesOf<ITransformClaims> _transformations;
    protected IInstancesOf<IProvideRoles> _rolesProviders;
    protected ClaimsPrincipal _credential;
    protected ArcClaimsTransformation _transformation;

    void Establish()
    {
        _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
        _httpContextAccessor.HttpContext.Returns(new DefaultHttpContext());
        _transformations = Substitute.For<IInstancesOf<ITransformClaims>>();
        _rolesProviders = Substitute.For<IInstancesOf<IProvideRoles>>();
        With(_transformations);
        With(_rolesProviders);
        _credential = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "ada"), new Claim(ClaimTypes.Role, "Viewer")], "test", ClaimTypes.Name, ClaimTypes.Role));
        _transformation = new ArcClaimsTransformation(_httpContextAccessor, _transformations, _rolesProviders);
    }

    protected static void With<T>(IInstancesOf<T> instances, params T[] items)
        where T : class =>
        instances.GetEnumerator().Returns(_ => ((IEnumerable<T>)items).GetEnumerator());

    protected static IProvideRoles Provider(RolesResult result)
    {
        var provider = Substitute.For<IProvideRoles>();
        provider.GetRoles(Arg.Any<ClaimsPrincipal>(), Arg.Any<Cratis.Arc.Http.IHttpRequestContext>()).Returns(result);
        return provider;
    }
}
