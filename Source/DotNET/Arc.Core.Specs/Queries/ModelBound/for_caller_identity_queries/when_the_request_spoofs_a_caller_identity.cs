// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ModelBound.for_caller_identity_queries;

public class when_the_request_spoofs_a_caller_identity : given.a_caller_identity_query
{
    QueryResult _result;

    async Task Because()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "authenticated-id")], "test"));
        _result = await Perform<ReadModel>(
            principal,
            new QueryArguments { ["CALLERID"] = "spoofed-id", ["category"] = "allowed" },
            services => services.AddSingleton<RequireSafeArguments>(),
            true,
            new AuthorizationPolicyRegistration(nameof(RequireSafeArguments), typeof(RequireSafeArguments)));
    }

    [Fact] void should_allow_the_policy_to_read_only_the_ordinary_query_argument() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_use_the_authenticated_identity_in_the_query() => _result.Data.ShouldEqual(new ReadModel("authenticated-id", "allowed"));

    public class RequireSafeArguments : IAuthorizationPolicy
    {
        public ValueTask<bool> IsAuthorized(AuthorizationPolicyContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult(context.Resource is QueryContext { Arguments: { } arguments } &&
                !arguments.ContainsKey("callerId") && arguments.TryGetValue("category", out var category) && Equals(category, "allowed"));
    }

    public record ReadModel(string Id, string Category)
    {
        [Authorize(Policy = nameof(RequireSafeArguments))]
        public static ReadModel Query([CallerIdentity(CallerIdentityPart.Id)] string callerId, string category) => new(callerId, category);
    }
}
