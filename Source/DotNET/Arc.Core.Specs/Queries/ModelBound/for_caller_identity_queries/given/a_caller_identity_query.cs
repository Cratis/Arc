// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Claims;
using Cratis.Arc.Authorization;
using Cratis.Arc.Queries.Filters;
using Cratis.Traces;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.ModelBound.for_caller_identity_queries.given;

public class a_caller_identity_query : for_QueryPipeline.given.a_query_pipeline
{
    protected async Task<QueryResult> Perform<T>(
        ClaimsPrincipal principal,
        QueryArguments arguments,
        Action<IServiceCollection> configure,
        bool hosted,
        params AuthorizationPolicyRegistration[] policies)
    {
        var accessor = Substitute.For<ICurrentPrincipalAccessor>();
        accessor.Current.Returns(principal);
        var anonymous = new KnownInstancesOf<IAnonymousEvaluator>([new AnonymousEvaluator()]);
        var attributes = new KnownInstancesOf<IAuthorizationAttributeEvaluator>([new AuthorizationAttributeEvaluator()]);
        var declarations = new AuthorizationDeclarations(anonymous, attributes);
        var evaluator = new AuthorizationEvaluator(accessor, anonymous, attributes);
        var evaluation = new AuthorizationEvaluation(declarations, evaluator, accessor, new ArcAuthorizationPolicyRuntime(policies));
        var services = new ServiceCollection().AddSingleton(accessor).AddSingleton(declarations).AddSingleton(evaluation);
        configure(services);
        await using var provider = services.BuildServiceProvider();

        var method = typeof(T).GetMethod("Query")!;
        var performer = new ModelBoundQueryPerformer(
            typeof(T),
            typeof(T).FullName!,
            method,
            provider.GetRequiredService<IServiceProviderIsService>(),
            provider.GetRequiredService<IServiceScopeFactory>(),
            _ => evaluator);
        _queryPerformerProviders.TryGetPerformersFor(performer.FullyQualifiedName, out _).Returns(call =>
        {
            call[1] = performer;
            return true;
        });

        var filterActivity = Substitute.For<IActivitySource<QueryFilters>>();
        filterActivity.ActualSource.Returns(_activitySource);
        var filters = new QueryFilters(new KnownInstancesOf<IQueryFilter>([new AuthorizationFilter(_queryPerformerProviders)]), filterActivity);
        var pipelineActivity = Substitute.For<IActivitySource<QueryPipeline>>();
        pipelineActivity.ActualSource.Returns(_activitySource);
        var pipeline = new QueryPipeline(
            _correlationIdAccessor,
            _queryContextManager,
            filters,
            _queryPerformerProviders,
            _queryRenderers,
            _readModelInterceptors,
            _discoverableValidators,
            pipelineActivity);
        _queryRenderers.Render(performer.FullyQualifiedName, Arg.Any<object>(), Arg.Any<IServiceProvider>())
            .Returns(call => new QueryRendererResult(1, call.ArgAt<object>(1)));

        _readModelInterceptors.Intercept(Arg.Any<Type>(), Arg.Any<IEnumerable<object>>(), Arg.Any<IServiceProvider>())
            .Returns(call => Task.FromResult(call.ArgAt<IEnumerable<object>>(1)));

        return hosted
            ? await pipeline.PerformHosted(performer.FullyQualifiedName, arguments, Paging.NotPaged, Sorting.None, provider, CancellationToken.None)
            : await pipeline.Perform(performer.FullyQualifiedName, arguments, Paging.NotPaged, Sorting.None, provider);
    }
}
