// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.Http;

namespace Cratis.Arc.OpenApi.for_OpenApiExtensions;

public class when_serializing_a_document : Specification
{
    string _json;
    JsonNode _document;

    void Because()
    {
        RouteInfo[] routes = [new RouteInfo("GET", "/visible", new EndpointMetadata("Visible", "Visible things", ["Things"], false))];
        _json = OpenApiExtensions.SerializeOpenApiDocument(OpenApiExtensions.GenerateOpenApiDocument(routes, "API", "1.0"));
        _document = JsonNode.Parse(_json)!;
    }

    [Fact] void should_indent_the_json() => _json.ShouldContain("\n  \"openapi\": \"3.0.0\"");
    [Fact] void should_include_the_title() => _document["info"]!["title"]!.GetValue<string>().ShouldEqual("API");
    [Fact] void should_include_the_tags() => _document["paths"]!["/visible"]!["get"]!["tags"]!.ToJsonString().ShouldEqual("[\"Things\"]");
    [Fact] void should_include_the_security_requirement() => _document["paths"]!["/visible"]!["get"]!["security"]!.ToJsonString().ShouldEqual("[{\"Bearer\":[]}]");
    [Fact] void should_include_the_security_scheme() => _document["components"]!["securitySchemes"]!["Bearer"]!["scheme"]!.GetValue<string>().ShouldEqual("bearer");
}
