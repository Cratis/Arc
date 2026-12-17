// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands;

/// <summary>
/// Overrides the clock that measures the post-commit budget. Internal so that only specs can register it: an application's
/// own <see cref="TimeProvider"/> must never be able to stall or fault the budget of an already committed command.
/// </summary>
/// <param name="Time">The clock to measure the budget on.</param>
internal sealed record CommandOperationBudgetClock(TimeProvider Time);
