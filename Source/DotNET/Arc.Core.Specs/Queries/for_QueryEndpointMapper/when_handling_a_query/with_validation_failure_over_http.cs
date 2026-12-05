// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Queries.for_QueryEndpointMapper.when_handling_a_query;

public class with_validation_failure_over_http : given.a_query_rejected_by_validation
{
    QueryResult _written;

    void Establish() => _context.WriteResponseAsJson(Arg.Any<object?>(), typeof(QueryResult), Arg.Any<CancellationToken>()).Returns(call =>
    {
        _written = (QueryResult)call[0]!;
        return Task.CompletedTask;
    });

    Task Because() => _mapper.HandlerFor("GET")(_context);

    [Fact] void should_return_bad_request() => _statusCode.ShouldEqual(400);
    [Fact] void should_send_the_validation_result() => _written.ValidationResults.Single().ShouldEqual(_rejection.ValidationResults.Single());
    [Fact]
    void should_write_authored_feedback_as_validation_not_as_an_exception()
    {
        var options = new JsonSerializerOptions().ConfigureArcDefaults();
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize(_written, options));
        var validation = payload.RootElement.GetProperty("validationResults")[0];

        validation.GetProperty("messageId").GetString().ShouldEqual("search.incomplete");
        validation.GetProperty("messageArguments").GetProperty("minimum").GetInt32().ShouldEqual(1);
        payload.RootElement.GetProperty("hasExceptions").GetBoolean().ShouldBeFalse();
        payload.RootElement.TryGetProperty("feedback", out _).ShouldBeFalse();
    }

    [Fact] void should_not_accept_a_websocket() => _context.WebSockets.DidNotReceive().AcceptWebSocket(Arg.Any<CancellationToken>());
}
