// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NET11_0_OR_GREATER
using System.Text.Json;
using Cratis.Arc.Validation;

namespace Cratis.Arc.Commands.for_CommandPipeline;

public class when_a_native_union_selects_validation : given.a_native_union_pipeline
{
    async Task Because() => await Run(new Direct(ValidationResult.Error("Rejected", ["Name"]) with
    {
        MessageId = "booking.name",
        MessageArguments = new Dictionary<string, object> { ["limit"] = 3 }
    }));

    [Fact] void should_reject_the_command() => _result.IsSuccess.ShouldBeFalse();
    [Fact] void should_preserve_the_validation() => _result.ValidationResults.Single().Message.ShouldEqual("Rejected");
    [Fact] void should_remain_a_validation_rejection() => _result.IsValid.ShouldBeFalse();

    [Fact]
    void should_write_the_descriptor_in_the_existing_validation_result()
    {
        var options = new JsonSerializerOptions().ConfigureArcDefaults();
        using var payload = JsonDocument.Parse(JsonSerializer.Serialize<CommandResult>(_result, options));
        var validation = payload.RootElement.GetProperty("validationResults")[0];

        validation.GetProperty("messageId").GetString().ShouldEqual("booking.name");
        validation.GetProperty("messageArguments").GetProperty("limit").GetInt32().ShouldEqual(3);
    }

    [Fact] void should_not_return_a_response() => _result.ResponseValue.ShouldBeNull();
    [Fact] void should_not_handle_the_unselected_event() => _commandResponseValueHandlers.DidNotReceive().Handle(Arg.Any<CommandContext>(), Arg.Any<Recorded>());
}
#endif
