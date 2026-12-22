// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Chronicle.Commands.for_TransactionalCommandScope.given;

public record RecordedOperation(string Name) : ICommandOperation
{
    public Task Execute(OperationCalls calls)
    {
        calls.Calls.Add($"execute:{Name}");
        calls.OnExecute?.Invoke(Name);
        if (Name == calls.FailOn)
        {
            throw new InvalidCommandOperation($"original:{Name}");
        }

        return Task.CompletedTask;
    }

    public ValueTask Compensate(OperationCalls calls)
    {
        calls.Calls.Add($"compensate:{Name}");
        return ValueTask.CompletedTask;
    }
}
