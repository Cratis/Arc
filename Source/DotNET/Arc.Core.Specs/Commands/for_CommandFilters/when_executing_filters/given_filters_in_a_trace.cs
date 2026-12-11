// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Execution;
using Cratis.Traces;

namespace Cratis.Arc.Commands.for_CommandFilters.when_executing_filters;

public class given_filters_in_a_trace : Specification
{
    protected List<string> _trace;
    CommandContext _context;
    System.Diagnostics.ActivitySource _activitySource;
    IActivitySource<CommandFilters> _commandFiltersActivitySource;

    void Establish()
    {
        _trace = [];
        _context = new CommandContext(CorrelationId.New(), typeof(object), new object(), [], new());
        _commandFiltersActivitySource = Substitute.For<IActivitySource<CommandFilters>>();
        _activitySource = new System.Diagnostics.ActivitySource("Cratis.Arc.Test");
        _commandFiltersActivitySource.ActualSource.Returns(_activitySource);
    }

    void Destroy() => _activitySource.Dispose();

    protected Task<CommandResult> ExecuteWith(params ICommandFilter[] filters) =>
        new CommandFilters(new KnownInstancesOf<ICommandFilter>(filters), _commandFiltersActivitySource).OnExecution(_context);
}
