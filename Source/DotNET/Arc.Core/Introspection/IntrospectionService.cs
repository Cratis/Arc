// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.EndpointGroups;
using Cratis.Arc.Http;
using Cratis.Arc.Queries;
using Cratis.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cratis.Arc.Introspection;

/// <summary>
/// Represents an implementation of <see cref="IIntrospectionService"/> that discovers command and query endpoints
/// using the same route-building logic as the endpoint mappers, and extracts XML documentation summaries.
/// </summary>
[Singleton]
public class IntrospectionService : IIntrospectionService
{
    readonly Lazy<IReadOnlyList<CommandIntrospectionMetadata>> _commands;
    readonly Lazy<IReadOnlyList<QueryIntrospectionMetadata>> _queries;
    readonly Lazy<ApplicationStructure> _structure;

    /// <summary>
    /// Initializes a new instance of the <see cref="IntrospectionService"/> class.
    /// </summary>
    /// <param name="commandHandlerProviders">The provider of all discovered command handlers.</param>
    /// <param name="queryPerformerProviders">The provider of all discovered query performers.</param>
    /// <param name="options">Configuration options for routing.</param>
    /// <param name="arcOptions">General Arc options, including JSON serialization settings.</param>
    public IntrospectionService(
        ICommandHandlerProviders commandHandlerProviders,
        IQueryPerformerProviders queryPerformerProviders,
        IOptions<ApiEndpointOptions> options,
        IOptions<ArcOptions> arcOptions)
    {
        var schemaGenerationOptions = CreateSchemaGenerationOptions(arcOptions.Value.JsonSerializerOptions);
        _commands = new(() => BuildCommands(commandHandlerProviders, options.Value, schemaGenerationOptions));
        _queries = new(() => BuildQueries(queryPerformerProviders, options.Value, schemaGenerationOptions));
        _structure = new(() => BuildStructure(commandHandlerProviders, queryPerformerProviders));
    }

    /// <inheritdoc/>
    public IReadOnlyList<CommandIntrospectionMetadata> Commands => _commands.Value;

    /// <inheritdoc/>
    public IReadOnlyList<QueryIntrospectionMetadata> Queries => _queries.Value;

    /// <inheritdoc/>
    public ApplicationStructure Structure => _structure.Value;

    static ApplicationStructure BuildStructure(ICommandHandlerProviders commandHandlerProviders, IQueryPerformerProviders queryPerformerProviders) =>
        ApplicationStructureBuilder.Build(
            commandHandlerProviders.Handlers
                .Where(handler => !handler.CommandType.IsProtocolOnly() && !handler.CommandType.IsDefined(typeof(ExcludeFromDiscoveryAttribute), true) && EndpointGroup.For(handler.CommandType) is null)
                .Select(handler => handler.CommandType),
            queryPerformerProviders.Performers
                .Where(performer => !performer.IsExcludedFromDiscovery() && performer.GetEndpointGroup() is null)
                .Select(performer => (performer.Type, performer.ReadModelType.Name)));

    static List<CommandIntrospectionMetadata> BuildCommands(ICommandHandlerProviders providers, ApiEndpointOptions options, JsonSerializerOptions schemaGenerationOptions)
    {
        var handlers = providers.Handlers.Where(handler => !handler.CommandType.IsProtocolOnly()).ToArray();
        var handlersByNamespace = EndpointRouteHelper.GroupByNamespace(
            handlers,
            h => h.Location,
            options.SegmentsToSkipForRoute);

        return handlers.Where(handler => !handler.CommandType.IsDefined(typeof(ExcludeFromDiscoveryAttribute), true) && EndpointGroup.For(handler.CommandType) is null).Select(handler =>
        {
            var location = handler.Location.Skip(options.SegmentsToSkipForRoute);
            var includeCommandName = EndpointRouteHelper.ShouldIncludeNameInRoute(
                options.IncludeCommandNameInRoute,
                location,
                handlersByNamespace);
            var route = CommandRoute.CustomRoute(handler) ??
                EndpointRouteHelper.BuildRouteUrl(options, handler.Location, options.SegmentsToSkipForRoute, handler.CommandType.Name, includeCommandName);

            return new CommandIntrospectionMetadata(
                handler.CommandType.Name,
                string.Join('.', location),
                route,
                handler.CommandType.FullName ?? handler.CommandType.Name,
                GetDocumentationSummary(handler.CommandType),
                GetTypeSchema(handler.CommandType, schemaGenerationOptions));
        }).ToList();
    }

    static List<QueryIntrospectionMetadata> BuildQueries(IQueryPerformerProviders providers, ApiEndpointOptions options, JsonSerializerOptions schemaGenerationOptions)
    {
        var performersByNamespace = EndpointRouteHelper.GroupByNamespace(
            providers.Performers,
            p => p.Location,
            options.SegmentsToSkipForRoute);

        return providers.Performers.Where(performer => !performer.IsExcludedFromDiscovery() && performer.GetEndpointGroup() is null).Select(performer =>
        {
            var location = performer.Location.Skip(options.SegmentsToSkipForRoute);
            var includeQueryName = EndpointRouteHelper.ShouldIncludeNameInRoute(
                options.IncludeQueryNameInRoute,
                location,
                performersByNamespace);
            var route = !string.IsNullOrEmpty(performer.CustomRoute) ? performer.CustomRoute :
                EndpointRouteHelper.BuildRouteUrl(options, performer.Location, options.SegmentsToSkipForRoute, performer.Name.ToString(), includeQueryName);

            return new QueryIntrospectionMetadata(
                performer.Name.ToString(),
                string.Join('.', location),
                route,
                performer.FullyQualifiedName.ToString(),
                performer.Type.FullName ?? performer.Type.Name,
                GetDocumentationSummary(performer.Type),
                GetArgumentsSchema(performer.Parameters, schemaGenerationOptions));
        }).ToList();
    }

    static JsonSerializerOptions CreateSchemaGenerationOptions(JsonSerializerOptions baseOptions)
    {
        var schemaGenerationOptions = new JsonSerializerOptions(baseOptions);
        schemaGenerationOptions.TypeInfoResolver ??= JsonSerializerOptionsConfiguration.ReflectionResolver;
        return schemaGenerationOptions;
    }

    static JsonNode GetTypeSchema(Type type, JsonSerializerOptions schemaGenerationOptions) => schemaGenerationOptions.GetTypeInfo(type).GetJsonSchemaAsNode();

    static JsonObject GetArgumentsSchema(QueryParameters parameters, JsonSerializerOptions schemaGenerationOptions)
    {
        var properties = new JsonObject();
        var required = new JsonArray();

        foreach (var parameter in parameters)
        {
            properties[parameter.Name] = GetTypeSchema(parameter.Type, schemaGenerationOptions);
            if (parameter.IsRequired)
            {
                required.Add(parameter.Name);
            }
        }

        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = properties
        };

        if (required.Count > 0)
        {
            schema["required"] = required;
        }

        return schema;
    }

    static string GetDocumentationSummary(Type type) =>
        XmlDocumentationSummaries.Get(Path.ChangeExtension(type.Assembly.Location, ".xml"), $"T:{type.FullName}");
}
