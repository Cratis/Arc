// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Queries.for_ObservableQueryHubMessage;

public class when_serializing_unavailable_capabilities : Specification
{
    readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

    [Fact]
    void should_omit_the_capability_for_legacy_connections()
    {
        var frame = JsonSerializer.SerializeToElement(ObservableQueryHubMessage.CreateConnected("connection", TimeSpan.Zero), _options);

        frame.TryGetProperty("supportsUnavailable", out _).ShouldBeFalse();
        frame.GetProperty("type").GetString().ShouldEqual("Connected");
    }

    [Fact]
    void should_echo_the_capability_for_opted_in_connections()
    {
        var frame = JsonSerializer.SerializeToElement(ObservableQueryHubMessage.CreateConnected("connection", TimeSpan.Zero, true), _options);

        frame.GetProperty("supportsUnavailable").GetBoolean().ShouldBeTrue();
    }

    [Fact]
    void should_send_a_string_discriminator_and_the_owning_revision_without_data()
    {
        var frame = JsonSerializer.SerializeToElement(ObservableQueryHubMessage.CreateUnavailable("query", 42), _options);

        frame.GetProperty("type").GetString().ShouldEqual("Unavailable");
        frame.GetProperty("queryId").GetString().ShouldEqual("query");
        frame.GetProperty("revision").GetInt64().ShouldEqual(42L);
        (!frame.TryGetProperty("payload", out var payload) || payload.ValueKind == JsonValueKind.Null).ShouldBeTrue();
    }
}
