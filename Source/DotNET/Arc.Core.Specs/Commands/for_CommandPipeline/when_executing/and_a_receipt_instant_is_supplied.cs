// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandPipeline.when_executing;

public class and_a_receipt_instant_is_supplied : given.a_command_pipeline_and_a_handler_for_command
{
    readonly DateTimeOffset _occurred = new(2026, 2, 1, 1, 2, 3, TimeSpan.Zero);
    readonly OperationContextAccessor _accessor = new();
    CommandContext _context = null!;
    DateTimeOffset? _operationReceipt;
    DateTimeOffset? _after;
    CommandResult _result;

    void Establish()
    {
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_occurred.AddDays(1));
        _serviceProvider.GetService(typeof(TimeProvider)).Returns(clock);
        _commandFilters.OnExecution(Arg.Any<CommandContext>()).Returns(call =>
        {
            _context = call.Arg<CommandContext>();
            _operationReceipt = _accessor.ReceivedAt;
            return CommandResult.Success(_correlationId);
        });
    }

    async Task Because()
    {
        ICommandPipeline pipeline = _commandPipeline;
        _result = await pipeline.ExecuteReceivedAt(_command, _serviceProvider, _occurred);
        _after = _accessor.ReceivedAt;
    }

    [Fact] void should_execute_the_command() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_set_the_command_context_and_operation_receipt() =>
        (_context.ReceivedAt, _operationReceipt).ShouldEqual((_occurred, _occurred));
    [Fact] void should_not_leave_the_receipt_on_the_calling_flow() => _after.ShouldBeNull();
}
