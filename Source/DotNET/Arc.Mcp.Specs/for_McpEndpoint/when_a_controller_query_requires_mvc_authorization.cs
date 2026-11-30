// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Reflection;
using Cratis.Arc.Identity.Callers;
using Cratis.Arc.Mcp.for_McpEndpoint.given;
using Cratis.Arc.Queries;
using Cratis.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Mcp.for_McpEndpoint;

public class when_a_controller_query_requires_mvc_authorization : an_mcp_host
{
    HttpStatusCode _restStatus;
    McpResponse _restricted;
    McpResponse _ordinary;

    protected override void ConfigureMcp(McpBuilder mcp) => mcp
        .ExposeQuery<FilteredControllerQueries>(nameof(FilteredControllerQueries.ReadRestricted), "read_restricted", "Reads the restricted result.")
        .ExposeQuery<FilteredControllerQueries>(nameof(FilteredControllerQueries.ReadOrdinary), "read_ordinary", "Reads the ordinary result.");

    protected override void ConfigureServices(IServiceCollection services)
    {
        services.AddControllers(options => options.AddCQRS())
            .ConfigureApplicationPartManager(parts =>
            {
                parts.ApplicationParts.Clear();
                parts.FeatureProviders.Add(new FilteredControllerFeature());
            });
        services.AddSingleton<IInstancesOf<IQueryPerformerProvider>>(provider =>
        {
            var queries = Substitute.For<IQueryPerformerProvider>();
            queries.Performers.Returns(provider.GetRequiredService<Queries.ControllerBased.QueryPerformerProvider>().Performers
                .Where(performer => performer.ReadModelType == typeof(FilteredControllerQueries)).ToArray());
            return new KnownInstancesOf<IQueryPerformerProvider>(queries);
        });
    }

    protected override void ConfigureEndpoints(WebApplication app) => app.MapControllers();

    async Task Because()
    {
        Authenticate(CallerCredentialKind.PersonalAccessToken, ReadScope);
        using var rest = await _client.GetAsync($"http://127.0.0.1:{_defaultPort}/filtered-controller-queries/restricted", CancellationToken);
        _restStatus = rest.StatusCode;
        _restricted = await CallTool("read_restricted", "{}");
        _ordinary = await CallTool("read_ordinary", "{}");
    }

    [Fact] void should_refuse_the_filtered_query_on_both_transports()
    {
        _restStatus.ShouldEqual(HttpStatusCode.Forbidden);
        _restricted.IsToolError.ShouldBeTrue();
        _probe.Dispatched.Any(call => call.Operation == "restricted").ShouldBeFalse();
    }

    [Fact] void should_allow_an_ordinary_controller_query()
    {
        _ordinary.IsToolError.ShouldBeFalse();
        _probe.Dispatched.Count(call => call.Operation == "ordinary").ShouldEqual(1);
    }

    sealed class FilteredControllerFeature : IApplicationFeatureProvider<ControllerFeature>
    {
        public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) =>
            feature.Controllers.Add(typeof(FilteredControllerQueries).GetTypeInfo());
    }
}
