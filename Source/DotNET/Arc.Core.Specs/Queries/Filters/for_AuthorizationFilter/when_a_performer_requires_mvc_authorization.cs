// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Queries.Filters.for_AuthorizationFilter;

public class when_a_performer_requires_mvc_authorization
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task should_not_authorize_a_dispatch_that_skips_mvc(bool requiresMvc, bool hasServices)
    {
        var name = new FullyQualifiedQueryName("Controllers.Secret");
        var performer = new MvcQueryPerformer(name, requiresMvc);
        var performers = Substitute.For<IQueryPerformerProviders>();
        performers.TryGetPerformersFor(name, out var _).Returns(call =>
        {
            call[1] = performer;
            return true;
        });
        await using var services = new ServiceCollection().BuildServiceProvider();
        var context = new QueryContext(name, CorrelationId.New(), Paging.NotPaged, Sorting.None, ServiceProvider: hasServices ? services : null);

        var result = await new AuthorizationFilter(performers).OnPerform(context);

        result.IsAuthorized.ShouldBeFalse();
    }

    sealed class MvcQueryPerformer(FullyQualifiedQueryName name, bool requiresMvc) : IQueryPerformer, IMvcAuthorizedQueryTarget
    {
        public QueryName Name => name.Value;
        public FullyQualifiedQueryName FullyQualifiedName => name;
        public Type Type => typeof(object);
        public Type ReadModelType => typeof(object);
        public IEnumerable<string> Location => [];
        public string? CustomRoute => null;
        public IEnumerable<Type> Dependencies => [];
        public QueryParameters Parameters => new([]);
        public bool AllowsAnonymousAccess => true;
        public bool SupportsPaging => false;
        public bool IsAuthorized(QueryContext context) => true;
        public ValueTask<object?> Perform(QueryContext context) => ValueTask.FromResult<object?>(null);
        public bool RequiresMvcAuthorization(IServiceProvider services, bool transportAppliesFallback) => requiresMvc;
    }
}
