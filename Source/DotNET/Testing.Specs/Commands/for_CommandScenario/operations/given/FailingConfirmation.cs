// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;

namespace Cratis.Arc.Testing.Commands.for_CommandScenario.operations.given;

public sealed record FailingConfirmation : ICommandOperation
{
    public void Execute()
    {
    }

    public void AfterCommit() => throw new InvalidOperationException("delivery failed");
}
