// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Company.Product.Features.Billing.Invoices.Pay;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;
using Cratis.Arc.Queries.for_QueryEndpointMapper.given;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Http.for_GeneratedProxyRoutes.given;

/// <summary>
/// The SliceLocationConsumer fixture is built with the prefix v1, two skipped segments and no command names in routes.
/// </summary>
public class a_host_for_an_assembly_with_proxies : Specification
{
    protected ArcOptions _options;
    protected ICommandHandler _handler;
    protected IQueryPerformer _performer;
    a_recording_logger _logger;

    protected IReadOnlyList<string> Warnings => [.. _logger.Entries.Where(_ => _.Level == LogLevel.Warning).Select(_ => _.Message)];

    void Establish()
    {
        _options = new();
        _logger = new();
        _handler = Substitute.For<ICommandHandler>();
        _handler.CommandType.Returns(typeof(PayInvoice));
        _handler.Location.Returns(["Company", "Product", "Billing"]);
        _performer = Substitute.For<IQueryPerformer>();
        _performer.Name.Returns(new QueryName("All"));
        _performer.FullyQualifiedName.Returns(new FullyQualifiedQueryName("Company.Product.Billing.Invoice.All"));
        _performer.Type.Returns(typeof(PayInvoice));
        _performer.ReadModelType.Returns(typeof(PayInvoice));
        _performer.Location.Returns(["Company", "Product", "Billing"]);
        _performer.CustomRoute.Returns((string?)null);
        _performer.Parameters.Returns(new QueryParameters());
    }

    protected void MapCommands() => new a_recording_endpoint_mapper().MapCommandEndpoints(BuildServices());

    protected void MapQueries() => new a_recording_endpoint_mapper().MapQueryEndpoints(BuildServices());

    IServiceProvider BuildServices()
    {
        var handlers = Substitute.For<ICommandHandlerProviders>();
        handlers.Handlers.Returns([_handler]);
        var performers = Substitute.For<IQueryPerformerProviders>();
        performers.Performers.Returns([_performer]);
        return new ServiceCollection()
            .AddSingleton(handlers)
            .AddSingleton(performers)
            .AddSingleton<IInstancesOf<IQueryRequestReader>>(new KnownInstancesOf<IQueryRequestReader>([new QueryStringQueryRequestReader()]))
            .AddSingleton(Options.Create(_options))
            .AddLogging(_ => _.AddProvider(_logger))
            .BuildServiceProvider();
    }
}
