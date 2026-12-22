// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Authorization;
using Cratis.Arc.Calendar;
using Cratis.Arc.Chronicle.Commands;
using Cratis.Arc.Commands;
using Cratis.Arc.Commands.ModelBound;
using Cratis.Arc.Tenancy;
using Cratis.Chronicle;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Reactors.SideEffects;
using Cratis.Execution;
using Cratis.Monads;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Arc.Chronicle.Reactors.for_CommandSideEffectExecutor.given;

public class commands_that_read_the_receipt_time : Specification
{
    protected readonly DateTimeOffset _occurred = new(2026, 2, 1, 23, 0, 0, TimeSpan.Zero);
    protected readonly DateTimeOffset _now = new(2026, 2, 5, 23, 0, 0, TimeSpan.Zero);
    protected readonly TimeObservations _observations = new();
    protected readonly ReadTime _command = new();
    protected IEventStore _store;
    protected ICommandSideEffectExecutor _executor;
    protected Result<ReactorSideEffectFailure> _result;
    protected DateTimeOffset? _after;
    ServiceProvider _services;

    void Establish()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddCratisArcCore();
        var clock = Substitute.For<TimeProvider>();
        clock.GetUtcNow().Returns(_now);
        services.AddSingleton(clock);
        services.AddSingleton(_observations);
        services.AddSingleton<IInstancesOf<ICommandExecutionScope>>(new KnownInstancesOf<ICommandExecutionScope>([]));
        services.AddSingleton<IInstancesOf<ICommandFilter>>(new KnownInstancesOf<ICommandFilter>([]));
        services.AddSingleton<IInstancesOf<ICommandExceptionMapper>>(new KnownInstancesOf<ICommandExceptionMapper>([]));
        services.AddSingleton<IInstancesOf<ICommandResponseValueHandler>>(new KnownInstancesOf<ICommandResponseValueHandler>([]));
        services.AddSingleton<IInstancesOf<ICommandContextValuesProvider>>(new KnownInstancesOf<ICommandContextValuesProvider>([]));
        var types = Substitute.For<ITypes>();
        types.All.Returns([typeof(ReadTime)]);
        services.AddSingleton<ICommandHandlerProviders>(new CommandHandlerProviders(new KnownInstancesOf<ICommandHandlerProvider>([new CommandHandlerProvider(types)])));
        _services = services.BuildServiceProvider();
        _executor = new CommandSideEffectExecutor(_services.GetRequiredService<IServiceScopeFactory>(), Substitute.For<ISystemExecution>());

        _store = Substitute.For<IEventStore>();
        var eventLog = Substitute.For<EventLogWithNamedTags>();
        _store.EventLog.Returns(eventLog);
        _store.EventTypes.HasFor(typeof(TimeRecorded)).Returns(true);
        eventLog.AppendMany(Arg.Any<IEnumerable<EventForEventSourceId>>())
            .Returns(AppendManyResult.Success(CorrelationId.NotSet, [EventSequenceNumber.First]));
    }

    Task Destroy() => _services.DisposeAsync().AsTask();

    protected ReactorContext Context(object reactor, DateTimeOffset occurred) =>
        new(EventContext.Empty with { EventSourceId = "observed", Occurred = occurred }, reactor, new()) { EventStore = _store };

    [Command]
    public record ReadTime
    {
        public async Task Handle(IOperationContextAccessor operation, IApplicationCalendar calendar, TimeObservations observations)
        {
            var now = operation.ReceivedAt!.Value;
            observations.Readings.Add(await calendar.Read(now, TenantId.NotSet, TimeZoneInfo.Utc, CancellationToken.None));
            observations.Operations.Add(OperationContextScope.Identity);
        }
    }

    public class TimeObservations
    {
        public List<ClockReading> Readings { get; } = [];
        public List<object?> Operations { get; } = [];
    }

    public record TimeRecorded;

    public class WallClockReactor;

    [ExecuteCommandsAtEventTime]
    public class EventTimeReactor;
}
