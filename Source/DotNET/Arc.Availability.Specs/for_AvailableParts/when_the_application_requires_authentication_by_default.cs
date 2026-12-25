// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Authorization;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Availability.for_AvailableParts;

public class when_the_application_requires_authentication_by_default : Specification
{
    IFallbackAuthorizationEvaluator _builtIn;
    IFallbackAuthorizationEvaluator _application;

    void Establish()
    {
        _builtIn = new RequireAuthenticationByDefaultEvaluator(Options.Create(new ArcOptions { RequireAuthenticationByDefault = true }));
        _application = Substitute.For<IFallbackAuthorizationEvaluator>();
        _application.GetAuthorizationRequirements(Arg.Any<Type>()).Returns([AuthorizationRequirement.FromRoles("Member")]);
        _application.GetAuthorizationRequirements(Arg.Any<MethodInfo>()).Returns([]);
    }

    [Fact] void should_not_require_an_authenticated_caller() => DeclarationFor(_builtIn).Requirements.ShouldBeEmpty();
    [Fact] void should_not_become_explicitly_anonymous() => DeclarationFor(_builtIn).AllowsAnonymous.ShouldBeFalse();
    [Fact] void should_still_apply_the_baseline_of_the_application() => DeclarationFor(_builtIn, _application).Requirements.Single().AnyOfRoles.Single().ShouldEqual("Member");

    static AuthorizationDeclaration DeclarationFor(params IFallbackAuthorizationEvaluator[] fallbacks) =>
        new AuthorizationDeclarations(InstancesOf<IAnonymousEvaluator>(), InstancesOf<IAuthorizationAttributeEvaluator>(), InstancesOf(fallbacks)).For(typeof(AvailableParts).GetMethod(nameof(AvailableParts.ObserveUnavailable))!);

    static IInstancesOf<T> InstancesOf<T>(params T[] instances)
        where T : class
    {
        var result = Substitute.For<IInstancesOf<T>>();
        result.GetEnumerator().Returns(_ => instances.AsEnumerable().GetEnumerator());
        return result;
    }
}
