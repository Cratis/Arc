// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Commands.for_CommandResult.given;
using Cratis.Execution;

namespace Cratis.Arc.Commands.for_CommandResult;

public class when_serializing_a_retryable_result_with_a_delay : Specification
{
    string _json;
    string _typedJson;
    string _jsonWithoutDelay;
    string _jsonForNonRetryableResult;
    CommandResult _deserialized;

    void Because()
    {
        var id = CorrelationId.New();
        var options = new JsonSerializerOptions().ConfigureArcDefaults();
        var context = new ArcJsonSerializerContext(options);
        var result = CommandResult.Retryable(id, "Please retry", TimeSpan.FromMilliseconds(1500));
        _json = JsonSerializer.Serialize(result, context.CommandResult);
        _deserialized = JsonSerializer.Deserialize<CommandResult>(_json, new JsonSerializerOptions().ConfigureArcDefaults())!;

        var typedResult = new CommandResult<string>();
        typedResult.MergeWith(result);
        _typedJson = JsonSerializer.Serialize(typedResult, new CommandResultJsonContext(new JsonSerializerOptions().ConfigureArcDefaults()).CommandResultString);
        _jsonWithoutDelay = JsonSerializer.Serialize(CommandResult.Retryable(id, "Please retry"), context.CommandResult);
        _jsonForNonRetryableResult = JsonSerializer.Serialize(new CommandResult { RetryAfter = TimeSpan.FromSeconds(1) }, context.CommandResult);
    }

    [Fact] void should_write_the_delay_with_arc_generated_metadata() => JsonElement.Parse(_json).GetProperty("retryAfter").GetString().ShouldEqual("00:00:01.5000000");
    [Fact] void should_write_the_delay_with_typed_generated_metadata() => JsonElement.Parse(_typedJson).GetProperty("retryAfter").GetString().ShouldEqual("00:00:01.5000000");
    [Fact] void should_round_trip_the_delay() => _deserialized.RetryAfter.ShouldEqual(TimeSpan.FromMilliseconds(1500));
    [Fact] void should_omit_the_property_when_no_delay_is_supplied() => JsonElement.Parse(_jsonWithoutDelay).TryGetProperty("retryAfter", out _).ShouldBeFalse();
    [Fact] void should_omit_the_delay_when_the_result_is_not_retryable() => JsonElement.Parse(_jsonForNonRetryableResult).TryGetProperty("retryAfter", out _).ShouldBeFalse();
}
