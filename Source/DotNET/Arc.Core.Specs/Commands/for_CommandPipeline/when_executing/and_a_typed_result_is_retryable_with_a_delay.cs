// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_a_typed_result_is_retryable_with_a_delay : given.a_command_pipeline_and_a_handler_for_command
{
    CommandResult<string> _result;

    void Establish() => _commandFilters.OnExecution(Arg.Any<CommandContext>())
        .Returns(CommandResult.Retryable(_correlationId, "Please retry", TimeSpan.FromSeconds(1)));

    async Task Because() => _result = await _commandPipeline.Execute<string>(_command, _serviceProvider);

    [Fact] void should_keep_the_result_retryable() => _result.IsRetryable.ShouldBeTrue();
    [Fact] void should_keep_the_retry_delay() => _result.RetryAfter.ShouldEqual(TimeSpan.FromSeconds(1));
}
