// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Arc.OpenApi.for_OpenApiExtensions.when_generating_a_document.given;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;

namespace Cratis.Arc.OpenApi.for_OpenApiExtensions.when_generating_a_document;

public class with_a_controller_command : Specification
{
    JsonNode? _document;

    async Task Because()
    {
        var builder = WebApplication.CreateBuilder();
        builder.AddCratisArc();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddOpenApi(options => options.AddConcepts());
        builder.Services.AddControllers().AddApplicationPart(typeof(CommandController).Assembly);
        await using var app = builder.Build();
        app.MapControllers();
        await app.StartAsync();
        var provider = app.Services.GetRequiredKeyedService<IOpenApiDocumentProvider>("v1");
        var document = await provider.GetOpenApiDocumentAsync(CancellationToken.None);
        _document = JsonNode.Parse(await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_1));
    }

    [Theory]
    [InlineData("/controller/command")]
    [InlineData("/controller/command-with-response")]
    void should_describe_the_json_success_and_error_responses_with_the_command_result(string path)
    {
        var responses = _document!["paths"]![path]!["post"]!["responses"]!;
        string[] statusCodes = ["200", "400", "403", "500"];
        statusCodes.Where(statusCode => DescribesCommandResult(responses[statusCode])).ToArray().ShouldEqual(statusCodes);
    }

    static bool DescribesCommandResult(JsonNode? response) =>
        response?["content"]?["application/json"]?["schema"]?["properties"]?["isSuccess"]?["type"]?.ToString() == "boolean";
}
