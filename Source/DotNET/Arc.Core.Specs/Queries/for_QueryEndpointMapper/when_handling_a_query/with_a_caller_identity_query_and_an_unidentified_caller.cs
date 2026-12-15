// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Http;
using Cratis.Arc.Queries.ModelBound;
using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Queries.for_QueryEndpointMapper.when_handling_a_query;

public class with_a_caller_identity_query_and_an_unidentified_caller : given.a_query_endpoint_mapper
{
    IHttpRequestContext _context;
    IQueryPipeline _queryPipeline;
    int? _statusCode;

    void Establish()
    {
        var provider = new ServiceCollection().BuildServiceProvider();
        var performer = new ModelBoundQueryPerformer(
            typeof(ReadModel),
            typeof(ReadModel).FullName!,
            typeof(ReadModel).GetMethod(nameof(ReadModel.Query))!,
            provider.GetRequiredService<IServiceProviderIsService>(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            _ => Substitute.For<IAuthorizationEvaluator>());
        _queryPerformerProviders.Performers.Returns([performer]);
        _mapper.MapQueryEndpoints(_serviceProvider);

        _queryPipeline = Substitute.For<IQueryPipeline>();
        var accessor = Substitute.For<ICurrentPrincipalAccessor>();
        accessor.Current.Returns(new ClaimsPrincipal(new ClaimsIdentity("test")));
        var correlationIdAccessor = Substitute.For<ICorrelationIdAccessor>();
        correlationIdAccessor.Current.Returns(CorrelationId.New());

        var requestServices = new ServiceCollection()
            .AddLogging()
            .AddSingleton(_queryPipeline)
            .AddSingleton(Substitute.For<IObservableQueryHandler>())
            .AddSingleton(correlationIdAccessor)
            .AddSingleton(accessor)
            .AddSingleton(Options.Create(_arcOptions))
            .AddSingleton(new AuthorizationDeclarations(
                new KnownInstancesOf<IAnonymousEvaluator>([]),
                new KnownInstancesOf<IAuthorizationAttributeEvaluator>([])))
            .BuildServiceProvider();

        _context = Substitute.For<IHttpRequestContext>();
        _context.RequestServices.Returns(requestServices);
        _context.Headers.Returns(new Dictionary<string, string>());
        _context.Query.Returns(new Dictionary<string, string> { ["limit"] = "bad" });
        _context.When(c => c.SetStatusCode(Arg.Any<int>())).Do(ci => _statusCode = ci.Arg<int>());
    }

    async Task Because() => await _mapper.HandlerFor("GET")(_context);

    [Fact] void should_respond_forbidden_instead_of_bad_request() => _statusCode.ShouldEqual(403);
    [Fact] void should_not_perform_the_query() => _queryPipeline.ReceivedCalls().ShouldBeEmpty();

    public record ReadModel(string Id)
    {
        public static ReadModel Query([CallerIdentity(CallerIdentityPart.Id)] string callerId, int limit) => new(callerId);
    }
}
