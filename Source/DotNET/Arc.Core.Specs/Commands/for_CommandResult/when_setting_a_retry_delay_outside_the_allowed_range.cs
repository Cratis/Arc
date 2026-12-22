// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Execution;

namespace Cratis.Arc.Commands.for_CommandResult;

public class when_setting_a_retry_delay_outside_the_allowed_range : Specification
{
    CommandResult _negative;
    CommandResult _tooLong;
    CommandResult _inRange;
    string _negativeJson;

    void Because()
    {
        var id = CorrelationId.New();
        _negative = CommandResult.Retryable(id, "Please retry", TimeSpan.FromSeconds(-5));
        _tooLong = CommandResult.Retryable(id, "Please retry", TimeSpan.FromDays(2));
        _inRange = CommandResult.Retryable(id, "Please retry", TimeSpan.FromMinutes(5));
        _negativeJson = JsonSerializer.Serialize(_negative, new JsonSerializerOptions().ConfigureArcDefaults());
    }

    [Fact] void should_raise_a_negative_delay_to_zero() => _negative.RetryAfter.ShouldEqual(TimeSpan.Zero);
    [Fact] void should_write_the_clamped_delay_to_json() => JsonElement.Parse(_negativeJson).GetProperty("retryAfter").GetString().ShouldEqual("00:00:00");
    [Fact] void should_lower_a_delay_above_the_maximum_to_the_maximum() => _tooLong.RetryAfter.ShouldEqual(CommandResult.MaxRetryAfter);
    [Fact] void should_keep_a_delay_within_the_range() => _inRange.RetryAfter.ShouldEqual(TimeSpan.FromMinutes(5));
    [Fact] void should_allow_at_most_one_hour() => CommandResult.MaxRetryAfter.ShouldEqual(TimeSpan.FromHours(1));
}
