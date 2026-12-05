// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json;
using Cratis.Arc.Commands;
using Cratis.Arc.Queries;

namespace Cratis.Arc.Exceptions.for_ExceptionResponseMapping.when_serializing;

public class mapped_results : given.an_exception_response_mapping
{
    string[] _json;

    void Establish()
    {
        var arguments = new Dictionary<string, object>
        {
            ["attempts"] = 2,
            ["unsafe"] = new { Detail = "private" }
        };
        _response = new ExceptionResponse(
            HttpStatusCode.ServiceUnavailable,
            "namespace_closing",
            new Dictionary<string, string> { ["Retry-After"] = "5" },
            new PublicFailureFeedback("storage.temporarilyUnavailable", arguments));
        arguments["attempts"] = 99;
    }

    void Because()
    {
        Map();
        var generic = new CommandResult<string>();
        generic.MergeWith(_command);
        var merged = QueryResult.Success(_query.CorrelationId);
        merged.MergeWith(_query);
        var arcOptions = new JsonSerializerOptions().ConfigureArcDefaults();
        arcOptions.TypeInfoResolverChain[0] = new ArcDefaultsJsonTypeInfoResolver(arcOptions, fallback: null);
        _json = [
            JsonSerializer.Serialize(_command, ResultJsonContext.Default.CommandResult),
            JsonSerializer.Serialize(generic, ResultJsonContext.Default.CommandResultString),
            JsonSerializer.Serialize(_query, ResultJsonContext.Default.QueryResult),
            JsonSerializer.Serialize<CommandResult>(generic, arcOptions),
            JsonSerializer.Serialize(merged, arcOptions)];
    }

    [Fact] void should_preserve_the_public_code() => _json.All(json => json.Contains("\"errorCode\":\"namespace_closing\"")).ShouldBeTrue();
    [Fact]
    void should_serialize_only_the_authored_public_feedback()
    {
        foreach (var value in _json)
        {
            using var document = JsonDocument.Parse(value);
            var feedback = document.RootElement.GetProperty("feedback");
            feedback.GetProperty("messageId").GetString().ShouldEqual("storage.temporarilyUnavailable");
            var argument = feedback.GetProperty("messageArguments").EnumerateObject().Single();
            argument.Name.ShouldEqual("attempts");
            argument.Value.GetInt32().ShouldEqual(2);
        }
    }

    [Fact] void should_not_serialize_private_detail() => _json.Any(json => json.Contains("private")).ShouldBeFalse();
    [Fact] void should_not_serialize_the_exception_identity() => _json.Any(json => json.Contains("exceptionResponseCandidate")).ShouldBeFalse();
    [Fact] void should_not_serialize_the_mapped_status() => _json.Any(json => json.Contains("statusCode")).ShouldBeFalse();
    [Fact] void should_not_serialize_the_headers() => _json.Any(json => json.Contains("Retry-After")).ShouldBeFalse();
}
