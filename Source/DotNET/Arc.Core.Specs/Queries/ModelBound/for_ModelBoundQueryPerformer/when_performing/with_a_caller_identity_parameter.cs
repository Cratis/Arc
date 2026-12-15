// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ModelBound.for_ModelBoundQueryPerformer.when_performing;

public class with_a_caller_identity_parameter : given.a_model_bound_query_performer
{
    public record TestReadModel(string Id, string UserName)
    {
        public static TestReadModel Query([CallerIdentity(CallerIdentityPart.Id)] IdentityId id, [CallerIdentity(CallerIdentityPart.UserName)] string userName) => new(id.Value, userName);
    }

    void Establish()
    {
        _serviceProviderIsService.IsService(Arg.Any<Type>()).Returns(false);
        _authorizationEvaluator.IsAuthorized(Arg.Any<System.Reflection.MethodInfo>()).Returns(true);
        EstablishPerformer<TestReadModel>(nameof(TestReadModel.Query), parameters: new QueryArguments { ["id"] = "spoofed", ["userName"] = "spoofed" });
        var accessor = Substitute.For<ICurrentPrincipalAccessor>();
        accessor.Current.Returns(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user-1"), new Claim("preferred_username", "alice")], "test")));
        _context = _context with { ServiceProvider = new ServiceCollection().AddSingleton(accessor).BuildServiceProvider() };
    }

    async Task Because() => await PerformQuery();

    [Fact] void should_use_the_subject_claim() => ((TestReadModel)_result!).Id.ShouldEqual("user-1");
    [Fact] void should_use_the_preferred_username_claim() => ((TestReadModel)_result!).UserName.ShouldEqual("alice");
    [Fact] void should_not_expose_the_parameters() => _performer.Parameters.ShouldBeEmpty();
    [Fact] void should_be_authorized() => _performer.IsAuthorized(_context).ShouldBeTrue();
}
