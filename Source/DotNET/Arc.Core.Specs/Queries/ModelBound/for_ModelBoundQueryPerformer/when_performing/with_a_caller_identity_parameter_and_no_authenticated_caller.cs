// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ModelBound.for_ModelBoundQueryPerformer.when_performing;

public class with_a_caller_identity_parameter_and_no_authenticated_caller : given.a_model_bound_query_performer
{
    public record TestReadModel
    {
        public static bool Invoked { get; set; }

        public static TestReadModel Query(int limit, [CallerIdentity(CallerIdentityPart.Id)] string id)
        {
            Invoked = true;
            return new();
        }
    }

    Exception? _error;
    bool _authorized;

    void Establish()
    {
        TestReadModel.Invoked = false;
        _serviceProviderIsService.IsService(Arg.Any<Type>()).Returns(false);
        _authorizationEvaluator.IsAuthorized(Arg.Any<System.Reflection.MethodInfo>()).Returns(true);
        EstablishPerformer<TestReadModel>(nameof(TestReadModel.Query), parameters: new QueryArguments { ["limit"] = "invalid", ["id"] = "spoofed" });
        var accessor = Substitute.For<ICurrentPrincipalAccessor>();
        accessor.Current.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user-1")])));
        _context = _context with { ServiceProvider = new ServiceCollection().AddSingleton(accessor).BuildServiceProvider() };
    }

    async Task Because()
    {
        _authorized = _performer.IsAuthorized(_context);
        _error = await Catch.Exception(PerformQuery);
    }

    [Fact] void should_refuse_the_query_as_unauthorized() => _authorized.ShouldBeFalse();
    [Fact] void should_throw_an_unauthorized_cause() => CallerIdentityUnavailable.IsCauseOf(_error).ShouldBeTrue();
    [Fact] void should_not_invoke_the_query() => TestReadModel.Invoked.ShouldBeFalse();
}
