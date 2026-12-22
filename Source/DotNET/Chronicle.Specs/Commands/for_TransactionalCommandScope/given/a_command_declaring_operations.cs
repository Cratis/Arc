// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.given;

public class a_command_declaring_operations : for_CommandActionFilter_with_transactional_scope.given.a_controller_invoking_the_pipeline
{
    protected OperationCalls _operations;

    void Establish()
    {
        _operations = new();
        _services.GetService(typeof(OperationCalls)).Returns(_operations);
        _handle = context => Task.FromResult<object?>(((OperationCommand)context.Command).Handle());
    }

    protected Task<CommandResult> ExecuteOperations(params ICommandOperation[] operations) => Execute(new OperationCommand(new CommandOperations(operations)));

    sealed record OperationCommand(CommandOperations Operations)
    {
        public CommandOperations Handle() => Operations;
    }
}
