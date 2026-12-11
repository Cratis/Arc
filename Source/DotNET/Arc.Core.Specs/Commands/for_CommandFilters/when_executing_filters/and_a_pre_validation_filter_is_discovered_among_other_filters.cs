// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands.for_CommandFilters.when_executing_filters;

public class and_a_pre_validation_filter_is_discovered_among_other_filters : given_filters_in_a_trace
{
    Task Because() => ExecuteWith(new Ordinary(_trace), new PreValidation(_trace), new Authorization(_trace));

    [Fact] void should_run_authorization_then_the_pre_validation_filter_then_ordinary_filters() => _trace.ShouldEqual(["authorization", "pre-validation", "ordinary"]);

    class Ordinary(List<string> trace) : ICommandFilter
    {
        public Task<CommandResult> OnExecution(CommandContext context)
        {
            trace.Add("ordinary");
            return Task.FromResult(CommandResult.Success(context.CorrelationId));
        }
    }

    class PreValidation(List<string> trace) : IPreValidationCommandFilter
    {
        public Task<CommandResult> OnExecution(CommandContext context)
        {
            trace.Add("pre-validation");
            return Task.FromResult(CommandResult.Success(context.CorrelationId));
        }
    }

    class Authorization(List<string> trace) : IAuthorizationCommandFilter
    {
        public Task<CommandResult> OnExecution(CommandContext context)
        {
            trace.Add("authorization");
            return Task.FromResult(CommandResult.Success(context.CorrelationId));
        }
    }
}
