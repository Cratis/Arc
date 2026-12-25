// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Http;

namespace Cratis.Arc.OpenApi;

/// <summary>
/// Provides extension methods for OpenAPI support.
/// </summary>
public static class OpenApiExtensions
{
    /// <summary>
    /// Maps an OpenAPI endpoint that serves the OpenAPI specification document.
    /// </summary>
    /// <param name="app">The <see cref="ArcApplication"/> to add the endpoint to.</param>
    /// <param name="pattern">The route pattern for the OpenAPI document. Defaults to "/openapi.json".</param>
    /// <param name="title">The title of the API. Defaults to "Arc Application".</param>
    /// <param name="version">The version of the API. Defaults to "1.0.0".</param>
    /// <returns>The <see cref="ArcApplication"/> for chaining.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the endpoint mapper is not HttpListenerEndpointMapper.</exception>
    public static ArcApplication MapOpenApi(
        this ArcApplication app,
        string pattern = "/openapi.json",
        string title = "Arc Application",
        string version = "1.0.0")
    {
        if (app.EndpointMapper is not HttpListenerEndpointMapper httpListenerMapper)
        {
            throw new InvalidOperationException("MapOpenApi requires HttpListenerEndpointMapper");
        }

        app.EndpointMapper.MapGet(
            pattern,
            async context =>
            {
                var document = GenerateOpenApiDocument(httpListenerMapper.Routes, title, version);
                var json = SerializeOpenApiDocument(document);

                context.ContentType = "application/json";
                await context.Write(json);
            },
            new EndpointMetadata(
                Name: "OpenAPI",
                Summary: "OpenAPI specification document",
                Tags: ["OpenAPI"],
                AllowAnonymous: true));

        return app;
    }

    /// <summary>
    /// Builds the lightweight document from the routes eligible for API descriptions.
    /// </summary>
    /// <param name="registeredRoutes">The registered HTTP routes.</param>
    /// <param name="title">The API title.</param>
    /// <param name="version">The API version.</param>
    /// <returns>The OpenAPI document.</returns>
    internal static Dictionary<string, object> GenerateOpenApiDocument(IEnumerable<RouteInfo> registeredRoutes, string title, string version)
    {
        var routes = registeredRoutes.Where(route => route.Metadata?.ExcludeFromApiDescription != true).ToList();
        var paths = new Dictionary<string, object>();

        foreach (var pathGroup in routes.GroupBy(r => r.Pattern))
        {
            var operations = new Dictionary<string, object>();

            foreach (var route in pathGroup)
            {
                var operation = new Dictionary<string, object>
                {
                    ["responses"] = new Dictionary<string, object>
                    {
                        ["200"] = new Dictionary<string, object>
                        {
                            ["description"] = "Success"
                        },
                        ["401"] = new Dictionary<string, object>
                        {
                            ["description"] = "Unauthorized"
                        },
                        ["500"] = new Dictionary<string, object>
                        {
                            ["description"] = "Internal Server Error"
                        }
                    }
                };

                if (!string.IsNullOrEmpty(route.Metadata?.Name))
                {
                    operation["operationId"] = route.Metadata.Name;
                }

                if (!string.IsNullOrEmpty(route.Metadata?.Summary))
                {
                    operation["summary"] = route.Metadata.Summary;
                }

                if (route.Metadata?.Tags is not null && route.Metadata.Tags.Any())
                {
                    operation["tags"] = route.Metadata.Tags.ToArray();
                }

                if (route.Metadata?.AllowAnonymous == false)
                {
                    operation["security"] = new[]
                    {
                        new Dictionary<string, object>
                        {
                            ["Bearer"] = Array.Empty<string>()
                        }
                    };
                }

                operations[route.Method.ToLowerInvariant()] = operation;
            }

            paths[pathGroup.Key] = operations;
        }

        var document = new Dictionary<string, object>
        {
            ["openapi"] = "3.0.0",
            ["info"] = new Dictionary<string, object>
            {
                ["title"] = title,
                ["version"] = version
            },
            ["servers"] = new[]
            {
                new Dictionary<string, object>
                {
                    ["url"] = "/"
                }
            },
            ["paths"] = paths
        };

        if (routes.Exists(r => r.Metadata?.AllowAnonymous == false))
        {
            document["components"] = new Dictionary<string, object>
            {
                ["securitySchemes"] = new Dictionary<string, object>
                {
                    ["Bearer"] = new Dictionary<string, object>
                    {
                        ["type"] = "http",
                        ["scheme"] = "bearer",
                        ["bearerFormat"] = "JWT",
                        ["description"] = "JWT Authorization header using the Bearer scheme."
                    }
                }
            };
        }

        return document;
    }

    /// <summary>
    /// Serializes the lightweight document to the JSON the endpoint serves.
    /// </summary>
    /// <param name="document">The document from <see cref="GenerateOpenApiDocument"/>.</param>
    /// <returns>The document as indented JSON.</returns>
    internal static string SerializeOpenApiDocument(Dictionary<string, object> document) =>
        JsonSerializer.Serialize(document, OpenApiDocumentJsonSerializerContext.Default.DictionaryStringObject);
}
