// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;

namespace Cratis.Arc.Validation.for_ValidationResult;

public class when_exchanging_message_arguments : Specification
{
    [Fact]
    void should_preserve_the_existing_constructor_and_four_value_deconstruction()
    {
        var (severity, message, members, state) = new ValidationResult(ValidationResultSeverity.Error, "fallback", ["field"], "state");

        severity.ShouldEqual(ValidationResultSeverity.Error);
        message.ShouldEqual("fallback");
        members.Single().ShouldEqual("field");
        state.ShouldEqual("state");
    }

    [Fact]
    void should_read_and_write_the_old_payload_without_arguments()
    {
        var original = ValidationResult.Error("fallback", null, null, null, null);
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(original));
        var result = json.RootElement.Deserialize<ValidationResult>()!;

        json.RootElement.TryGetProperty("messageArguments", out _).ShouldBeFalse();
        json.RootElement.TryGetProperty("messageId", out _).ShouldBeFalse();
        result.MessageId.ShouldBeNull();
        result.MessageArguments.ShouldBeNull();
        result.Reason.ShouldEqual(ValidationResultReason.Rule);
        result.Message.ShouldEqual("fallback");
    }

    [Fact]
    void should_round_trip_only_supported_scalars()
    {
        var original = ValidationResult.Error("fallback", ["field"], null, ValidationResultReason.Rule, "Required", new Dictionary<string, object>
        {
            ["field"] = "pageSize",
            ["min"] = 0,
            ["exclusive"] = true,
            ["object"] = new { Value = 1 },
            ["array"] = new[] { 1 },
            ["nonFinite"] = double.NaN,
            ["unsafeInteger"] = 9_007_199_254_740_992L
        });
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(original));
        var result = json.RootElement.Deserialize<ValidationResult>()!;

        json.RootElement.GetProperty("messageArguments").GetProperty("min").GetInt32().ShouldEqual(0);
        result.ReasonDetail.ShouldEqual("Required");
        result.MessageArguments!.Count.ShouldEqual(3);
        result.MessageArguments["field"].ShouldEqual("pageSize");
        result.MessageArguments["min"].ShouldEqual(0d);
        result.MessageArguments["exclusive"].ShouldEqual(true);
    }

    [Fact]
    void should_round_trip_authored_feedback_with_arc_metadata_and_no_reflection()
    {
        var arguments = new Dictionary<string, object>
        {
            ["count"] = 3,
            ["kind"] = "balcony",
            ["available"] = true,
            ["fraction"] = 1.5,
            ["unsafe"] = 9_007_199_254_740_992L,
            ["nan"] = double.NaN,
            ["nested"] = new { Detail = "not a scalar" },
            ["list"] = new[] { 1 },
            ["null"] = null!
        };
        var original = ValidationResult.Error("Only three seats remain.", ["SeatCount"], reasonDetail: "SeatLimit") with
        {
            MessageId = "booking.seatsRemaining",
            MessageArguments = arguments
        };
        arguments["count"] = 99;
        var options = new JsonSerializerOptions().ConfigureArcDefaults();
        options.TypeInfoResolverChain[0] = new ArcDefaultsJsonTypeInfoResolver(options, fallback: null);
        var payload = JsonSerializer.Serialize(original, options);
        using var json = JsonDocument.Parse(payload);
        var result = JsonSerializer.Deserialize<ValidationResult>(payload, options)!;

        json.RootElement.GetProperty("messageId").GetString().ShouldEqual("booking.seatsRemaining");
        json.RootElement.GetProperty("messageArguments").GetProperty("count").GetInt32().ShouldEqual(3);
        result.MessageId.ShouldEqual(original.MessageId);
        result.Message.ShouldEqual(original.Message);
        result.Members.Single().ShouldEqual("seatCount");
        result.Reason.ShouldEqual(ValidationResultReason.Rule);
        result.ReasonDetail.ShouldEqual("SeatLimit");
        result.MessageArguments!.Keys.ShouldContainOnly("count", "kind", "available", "fraction");
        result.MessageArguments["kind"].ShouldEqual("balcony");
        result.MessageArguments["available"].ShouldEqual(true);
        result.MessageArguments["fraction"].ShouldEqual(1.5);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" booking.seatsRemaining")]
    [InlineData("booking.seatsRemaining\t")]
    void should_omit_an_invalid_id_without_losing_fallback(string? messageId)
    {
        var result = ValidationResult.Error("fallback") with { MessageId = messageId };
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(result));

        json.RootElement.TryGetProperty("messageId", out _).ShouldBeFalse();
        result.Message.ShouldEqual("fallback");
    }

    [Fact]
    void should_ignore_unsupported_scalars_from_the_wire()
    {
        const string payload = """
            {"Severity":2,"Message":"fallback","Members":[],"State":null,"messageArguments":{"valid":false,"null":null,"object":{},"array":[],"nonFinite":1e999}}
            """;
        var result = JsonSerializer.Deserialize<ValidationResult>(payload)!;

        result.MessageArguments!.Single().Value.ShouldEqual(false);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("false")]
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("[{}, 1]")]
    void should_ignore_non_object_arguments_without_losing_the_rest_of_the_result(string arguments)
    {
        var payload = $$"""
            {"messageArguments":{{arguments}},"Severity":2,"Message":"fallback","Members":["field"],"State":null}
            """;
        var result = JsonSerializer.Deserialize<ValidationResult>(payload)!;

        result.MessageArguments.ShouldBeNull();
        result.Message.ShouldEqual("fallback");
        result.Members.Single().ShouldEqual("field");
    }

    [Fact]
    void should_compare_argument_values_independently_of_insertion_order()
    {
        var original = ValidationResult.Error("fallback", ["field"], null, ValidationResultReason.Rule, "Required", new Dictionary<string, object>
        {
            ["field"] = "pageSize",
            ["min"] = 1
        });
        var equivalent = original with { MessageArguments = new Dictionary<string, object> { ["min"] = 1d, ["field"] = "pageSize" } };
        var different = original with { MessageArguments = new Dictionary<string, object> { ["min"] = 2, ["field"] = "pageSize" } };

        (original == equivalent).ShouldBeTrue();
        original.GetHashCode().ShouldEqual(equivalent.GetHashCode());
        (original != different).ShouldBeTrue();
    }
}
