// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ModelBound.for_ModelBoundQueryPerformer.when_performing;

public class with_a_claim_only_on_an_unauthenticated_secondary_identity : given.a_model_bound_query_performer
{
    ServiceProvider _services;
    Exception? _error;

    void Establish()
    {
        EstablishPerformer<ReadModel>(nameof(ReadModel.Query));
        var accessor = Substitute.For<ICurrentPrincipalAccessor>();
        accessor.Current.Returns(new ClaimsPrincipal(
        [
            new ClaimsIdentity("test"),
            new ClaimsIdentity([new Claim("sub", "untrusted-subject")])
        ]));
        _services = new ServiceCollection().AddSingleton(accessor).BuildServiceProvider();
        _context = _context with { ServiceProvider = _services };
    }

    async Task Because() => _error = await Catch.Exception(PerformQuery);

    [Fact] void should_not_use_the_unauthenticated_identity_as_the_caller() => CallerIdentityUnavailable.IsCauseOf(_error).ShouldBeTrue();

    void Destroy() => _services.Dispose();

    public record ReadModel(string Id)
    {
        public static ReadModel Query([CallerIdentity(CallerIdentityPart.Id)] string id) => new(id);
    }
}
