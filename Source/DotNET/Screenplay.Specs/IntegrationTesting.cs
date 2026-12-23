// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Declares the testing surface a Chronicle integration specification is written against, as source.
/// </summary>
/// <remarks>
/// The generator recognizes these by the fully qualified name of the type declaring each member, which is exactly
/// what lets it read a specification without the testing packages being referenced. Declaring them here rather than
/// referencing them keeps every specification about reading them hermetic, and asks the recognition the only
/// question worth asking of it - whether the names alone are enough.
/// <para>
/// The shape follows the real packages: what Chronicle adds to a command scenario - <c>Given</c>, <c>EventSequence</c>
/// and <c>EventScenario</c> - are extension properties declared in <c>Cratis.Arc.Chronicle.Testing.Commands</c>, so a
/// specification reaches them only with that namespace imported, and the event scenario seeds through
/// <c>Given.ForEventSource(...).Events(...)</c> exactly as a specification written against the packages does.
/// </para>
/// </remarks>
public static class IntegrationTesting
{
    /// <summary>
    /// The path the surface is compiled as.
    /// </summary>
    public const string Path = "Library/Testing/IntegrationTesting.cs";

    /// <summary>
    /// The shipped slice signatures used by the bounded rejection recognition specifications.
    /// </summary>
    public const string Slices = """
        using System;
        using System.Security.Claims;
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;

        namespace Cratis.Arc.Commands
        {
            public class CommandResult;
        }

        namespace Cratis.Arc.Chronicle.Testing.Slices
        {
            public sealed class Slice<TCommand>(TCommand command) : IAsyncDisposable where TCommand : class
            {
                public TCommand Command { get; } = command;
                public Cratis.Arc.Testing.Commands.CommandScenario<TCommand> Scenario { get; } = new();
                public SliceOutcome<TCommand> Then => null!;
                public Slice<TCommand> GivenCaller(ClaimsPrincipal caller) => this;
                public Task<SliceOutcome<TCommand>> Run() => Task.FromResult<SliceOutcome<TCommand>>(null!);
                public ValueTask DisposeAsync() => ValueTask.CompletedTask;
            }

            public sealed class SliceOutcome<TCommand>(Cratis.Arc.Commands.CommandResult result, Cratis.Arc.Testing.Commands.CommandScenario<TCommand> scenario)
                where TCommand : class
            {
                public Cratis.Arc.Commands.CommandResult Result { get; } = result;
                public Cratis.Arc.Testing.Commands.CommandScenario<TCommand> Scenario { get; } = scenario;
                public void ShouldBeRejected() { }
                public void ShouldBeRejected(string reason) { }
                public void ShouldBeDenied() { }
                public Task ShouldHaveAppendedEvent<TEvent>(EventSourceId eventSourceId) => Task.CompletedTask;
            }
        }
        """;

    /// <summary>
    /// The source of the surface.
    /// </summary>
    public const string Source = """
        using System.Net.Http;
        using System.Threading.Tasks;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.EventSequences;

        namespace Cratis.Arc.Testing.Commands
        {
            public class CommandScenario<TCommand>
            {
                public Microsoft.Extensions.DependencyInjection.IServiceCollection Services { get; } = new Microsoft.Extensions.DependencyInjection.ServiceCollection();

                public Task<CommandResult> Execute(TCommand command) => Task.FromResult(new CommandResult());

                public Task<Result> Validate(TCommand command) => Task.FromResult(new Result());
            }

            public static class CommandScenarioGeneratedValueExtensions
            {
                extension<TCommand>(CommandScenario<TCommand> scenario)
                {
                    public CommandScenario<TCommand> Clock(System.DateTimeOffset instant) => scenario;
                }
            }

            public class Result
            {
                public bool IsSuccess => true;
            }

            public class CommandResult : Result;

        }

        namespace Cratis.Arc.Chronicle.Testing.Commands
        {
            public static class CommandScenarioChronicleExtensions
            {
                extension<TCommand>(Cratis.Arc.Testing.Commands.CommandScenario<TCommand> scenario)
                {
                    public CommandScenarioChronicleGivenBuilder<TCommand> Given => new();

                    public IEventSequence EventSequence => null!;

                    public Cratis.Chronicle.Testing.EventSequences.EventScenario EventScenario => new();

                    public void AppendConcurrently(EventSourceId eventSourceId, params object[] events) { }

                    public void AppendConcurrently(EventSourceId eventSourceId, Cratis.Arc.Chronicle.Streams.EventRoute route, params object[] events) { }
                }
            }

            public static class CommandResultExtensions
            {
                public static void ShouldBeSuccessful(this Cratis.Arc.Testing.Commands.CommandResult result)
                {
                }
            }

            public class CommandScenarioChronicleGivenBuilder<TCommand>
            {
                public CommandScenarioSourceGivenBuilder<TCommand> ForEventSource(EventSourceId eventSourceId) => new();
            }

            public class CommandScenarioSourceGivenBuilder<TCommand>
            {
                public CommandScenarioSourceGivenBuilder<TCommand> OnRoute(object route) => this;

                public void Events(params object[] events)
                {
                }

                public void ReadModel<TReadModel>(TReadModel readModel)
                    where TReadModel : class
                {
                }
            }
        }

        namespace Cratis.Chronicle.Testing.ReadModels
        {
            public class ReadModelScenario<TReadModel> : System.IDisposable
                where TReadModel : class
            {
                public ReadModelScenario(TReadModel? initialState = null) { }

                public void CollectEventsFor(EventSourceId eventSourceId, System.Collections.Generic.IEnumerable<object> events) { }

                public Task ProcessEventsFor(EventSourceId eventSourceId, System.Collections.Generic.IEnumerable<object> events) => Task.CompletedTask;

                public Task ProcessAppendedEvents(System.Collections.Generic.IEnumerable<AppendedEvent> events) => Task.CompletedTask;

                public void CollectReadModelFor(EventSourceId eventSourceId, TReadModel instance) { }

                public void CollectReadModelFor(System.Collections.Generic.IReadOnlyDictionary<string, object> keyParts, TReadModel instance) { }

                public ReadModelScenario<TReadModel> WithStrictFidelity() => this;

                public TReadModel? Instance => null;

                public System.Collections.Generic.IReadOnlyDictionary<EventSourceId, TReadModel> Instances => throw new System.NotSupportedException();

                public ReadModelScenarioGivenBuilder<TReadModel> Given => new();

                public TReadModel? InstanceForEventSourceId(EventSourceId eventSourceId) => null;

                public void Dispose() { }
            }

            public class ReadModelScenarioGivenBuilder<TReadModel>
                where TReadModel : class
            {
                public ReadModelSourceGivenBuilder<TReadModel> ForEventSource(EventSourceId eventSourceId) => new();

                public ReadModelKeyGivenBuilder<TReadModel> ForKey(System.Collections.Generic.IReadOnlyDictionary<string, object> keyParts) => new();

                public ReadModelSourceGivenBuilder<TReadModel> ForEventSourceId(EventSourceId eventSourceId) => new();
            }

            public class ReadModelKeyGivenBuilder<TReadModel>
                where TReadModel : class
            {
                public Task ReadModel(TReadModel readModel) => Task.CompletedTask;
            }

            public class ReadModelSourceGivenBuilder<TReadModel>
                where TReadModel : class
            {
                public ReadModelSourceGivenBuilder<TReadModel> OnStream(EventSourceType? eventSourceType = null, EventStreamType? eventStreamType = null, EventStreamId? eventStreamId = null) => this;

                public ReadModelSourceGivenBuilder<TReadModel> WithTags(params string[] tags) => this;

                public Task Events(params object[] events) => Task.CompletedTask;

                public Task ReadModel(TReadModel readModel) => Task.CompletedTask;
            }
        }

        namespace Cratis.Chronicle.Testing.Reactors
        {
            public class ReactorScenario<TReactor>
            {
                public ReactorScenarioGivenBuilder<TReactor> Given => new();

                public Task Redeliver(RecordedOccurrence occurrence) => Task.CompletedTask;

                public System.Collections.Generic.IReadOnlyList<object> Produced => [];

                public void ShouldHaveProduced<T>()
                {
                }

                public void ShouldHaveProduced<T>(System.Func<T, bool> predicate)
                {
                }

                public void ShouldNotHaveProduced<T>()
                {
                }
            }

            public record RecordedOccurrence(object Event, EventContext Context);

            public class ReactorScenarioGivenBuilder<TReactor>
            {
                public Task Page(params EventForEventSourceId[] events) => Task.CompletedTask;

                public ReactorSourceGivenBuilder<TReactor> ForEventSource(EventSourceId eventSourceId) => new();

                public ReactorSourceGivenBuilder<TReactor> ForEventSourceId(EventSourceId eventSourceId) => new();
            }

            public class ReactorSourceGivenBuilder<TReactor>
            {
                public Task Events(params object[] events) => Task.CompletedTask;

                public RecordedOccurrence History(object @event) => new(@event, default!);

                public System.Collections.Generic.IReadOnlyList<RecordedOccurrence> History(params object[] events) => [];

                public ReactorSourceGivenBuilder<TReactor> NoReadModel<TReadModel>() => this;

                public ReactorSourceGivenBuilder<TReactor> ReadModel<TReadModel>(TReadModel readModel) => this;
            }
        }

        namespace Cratis.Chronicle.XUnit.Integration
        {
            public static class HttpClientExtensions
            {
                public static Task<Cratis.Arc.Testing.Commands.Result> ExecuteCommand<TCommand>(
                    this HttpClient client,
                    string requestUri,
                    TCommand command) => Task.FromResult(new Cratis.Arc.Testing.Commands.Result());
            }
        }

        namespace Cratis.Chronicle.Testing.EventSequences
        {
            public class EventScenario
            {
                public EventScenarioGivenBuilder Given => new();

                public EventScenarioWhenBuilder When => new();

                public IEventSequence EventSequence => null!;
            }

            public class EventScenarioGivenBuilder
            {
                public EventSourceGivenBuilder ForEventSource(EventSourceId eventSourceId) => new();
            }

            public class EventSourceGivenBuilder
            {
                public Task Events(params object[] events) => Task.CompletedTask;
            }

            public class EventScenarioWhenBuilder
            {
                public EventSourceWhenBuilder ForEventSource(EventSourceId eventSourceId) => new();
            }

            public class EventSourceWhenBuilder
            {
                public Task<AppendResult> Events(object @event, params object[] additionalEvents) => Task.FromResult(default(AppendResult)!);
            }

            public static class EventSequenceShouldExtensions
            {
                public static void ShouldHaveAppendedEvent<TEvent>(this IEventSequence sequence, EventSourceId eventSourceId)
                {
                }

                public static Task ShouldHaveAppendedEvent<TEvent>(this IEventSequence sequence, EventSourceId eventSourceId, System.Func<TEvent, bool> predicate) => Task.CompletedTask;

                public static void ShouldHaveTailSequenceNumber(this IEventSequence sequence, int expected)
                {
                }

                public static void ShouldBeSuccessful(this Cratis.Arc.Testing.Commands.Result result)
                {
                }

                public static void ShouldHaveValidationErrors(this Cratis.Arc.Testing.Commands.Result result)
                {
                }

                public static void ShouldHaveConstraintViolationFor(this Cratis.Arc.Testing.Commands.Result result, string constraintName)
                {
                }

                public static void ShouldBeFalse(this bool value)
                {
                }
            }
        }
        """;
}
