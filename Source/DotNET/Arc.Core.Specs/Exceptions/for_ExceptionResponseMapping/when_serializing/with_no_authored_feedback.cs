// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using System.Text.Json;

namespace Cratis.Arc.Exceptions.for_ExceptionResponseMapping.when_serializing;

public class with_no_authored_feedback : given.an_exception_response_mapping
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" not.trimmed")]
    void should_preserve_the_mapping_and_omit_feedback(string? messageId)
    {
        _response = messageId is null
            ? new ExceptionResponse(HttpStatusCode.Conflict, "storage_unavailable")
            : new ExceptionResponse(HttpStatusCode.Conflict, "storage_unavailable", null, new PublicFailureFeedback(messageId, new Dictionary<string, object> { ["count"] = 2 }));
        Map();
        AssertWire(JsonSerializer.Serialize(_command, ResultJsonContext.Default.CommandResult));
        AssertWire(JsonSerializer.Serialize(_query, ResultJsonContext.Default.QueryResult));
    }

    static void AssertWire(string json)
    {
        using var payload = JsonDocument.Parse(json);
        payload.RootElement.GetProperty("errorCode").GetString().ShouldEqual("storage_unavailable");
        payload.RootElement.TryGetProperty("feedback", out _).ShouldBeFalse();
    }
}
