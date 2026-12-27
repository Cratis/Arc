// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Analysis;

/// <summary>
/// Holds the fully qualified metadata names of every framework type source analysis recognizes.
/// </summary>
/// <remarks>
/// Matching is by name rather than by symbol identity so that the generator never has to reference Arc, Chronicle
/// or ASP.NET Core itself. Generic types carry their arity, which is what <c>MetadataName</c> yields.
/// </remarks>
public static class WellKnownTypeNames
{
    /// <summary>The attribute marking a model-bound command.</summary>
    public const string CommandAttribute = "Cratis.Arc.Commands.ModelBound.CommandAttribute";

    /// <summary>The attribute marking a server-generated Handle parameter.</summary>
    public const string GeneratedValueAttribute = "Cratis.Arc.Commands.ModelBound.GeneratedValueAttribute";

    /// <summary>The contract declaring a concept's generation factory.</summary>
    public const string Generatable = "Cratis.Concepts.IGeneratable`1";

    /// <summary>The scenario extensions configuring generated value pins.</summary>
    public const string GeneratedValueScenarioExtensions = "Cratis.Arc.Testing.Commands.CommandScenarioGeneratedValueExtensions";

    /// <summary>The attribute marking a model-bound read model.</summary>
    public const string ReadModelAttribute = "Cratis.Arc.Queries.ModelBound.ReadModelAttribute";

    /// <summary>The attribute gating a part to audiences.</summary>
    public const string AvailableForAttribute = "Cratis.Arc.Availability.AvailableForAttribute";

    /// <summary>The attribute gating a part with a named availability.</summary>
    public const string AvailableWithAttribute = "Cratis.Arc.Availability.AvailableWithAttribute";

    /// <summary>The generic attribute gating a part to an audience type.</summary>
    public const string AvailableForAudienceAttribute = "Cratis.Arc.Availability.AvailableForAttribute`1";

    /// <summary>The generic attribute gating a part with an availability block type.</summary>
    public const string AvailableBlockAttribute = "Cratis.Arc.Availability.AvailableAttribute`1";

    /// <summary>The generic attribute gating a part with a condition class.</summary>
    public const string AvailableWhenAttribute = "Cratis.Arc.Availability.AvailableWhenAttribute`1";

    /// <summary>The interface every attribute that gates a part implements, also the ones an application writes itself.</summary>
    public const string AvailabilityAttribute = "Cratis.Arc.Availability.IAvailabilityAttribute";

    /// <summary>The generic attribute providing a read model as a context value.</summary>
    public const string ProvideContextAttribute = "Cratis.Arc.Availability.ProvideContextAttribute`1";

    /// <summary>The base type of an audience.</summary>
    public const string Audience = "Cratis.Arc.Availability.Audience";

    /// <summary>The base type of an availability block.</summary>
    public const string AvailabilityBlock = "Cratis.Arc.Availability.AvailabilityBlock";

    /// <summary>The base type of a scope marker.</summary>
    public const string AvailabilityScope = "Cratis.Arc.Availability.AvailabilityScope";

    /// <summary>The type a block's lines are combined with.</summary>
    public const string AvailabilityTerm = "Cratis.Arc.Availability.AvailabilityTerm";

    /// <summary>The catalog request-scoped values are declared in.</summary>
    public const string ContextValueCatalog = "Cratis.Arc.Availability.Context.ContextValueCatalog";

    /// <summary>The provider resolving a value from a read model query.</summary>
    public const string ReadModelContextValueProvider = "Cratis.Arc.Availability.Context.Providers.ReadModelContextValueProvider";

    /// <summary>The scope a value is declared at.</summary>
    public const string ContextScope = "Cratis.Arc.Availability.Context.ContextScope";

    /// <summary>The options gates are registered with.</summary>
    public const string ArcAvailabilityOptions = "Cratis.Arc.Availability.ArcAvailabilityOptions";

    /// <summary>The attribute requiring an authenticated caller.</summary>
    public const string AuthorizeAttribute = "Cratis.Arc.Authorization.AuthorizeAttribute";

    /// <summary>The attribute naming the roles a caller may hold.</summary>
    public const string RolesAttribute = "Cratis.Arc.Authorization.RolesAttribute";

    /// <summary>The attribute that adds to what Arc knows about a role type.</summary>
    public const string RoleAttribute = "Cratis.Arc.Authorization.RoleAttribute";

    /// <summary>The attribute allowing anonymous callers.</summary>
    public const string AllowAnonymousAttribute = "Cratis.Arc.Authorization.AllowAnonymousAttribute";

    /// <summary>The options every named authorization policy is registered on.</summary>
    public const string AuthorizationOptions = "Microsoft.AspNetCore.Authorization.AuthorizationOptions";

    /// <summary>The builder every named authorization policy can also be registered on.</summary>
    public const string AuthorizationBuilder = "Microsoft.AspNetCore.Authorization.AuthorizationBuilder";

    /// <summary>The builder the requirements of a named authorization policy are declared against.</summary>
    public const string AuthorizationPolicyBuilder = "Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder";

    /// <summary>The interface a command pipeline is executed through.</summary>
    public const string CommandPipeline = "Cratis.Arc.Commands.ICommandPipeline";

    /// <summary>The base type every strongly typed domain value derives from.</summary>
    public const string ConceptAs = "Cratis.Concepts.ConceptAs`1";

    /// <summary>The generic base type every strongly typed event-source identifier derives from.</summary>
    public const string EventSourceIdOfT = "Cratis.Chronicle.Events.EventSourceId`1";

    /// <summary>The untyped event-source identifier a generated read-model substitute call casts its key to.</summary>
    public const string EventSourceId = "Cratis.Chronicle.Events.EventSourceId";

    /// <summary>The attribute marking an event type.</summary>
    public const string EventTypeAttribute = "Cratis.Chronicle.Events.EventTypeAttribute";

    /// <summary>The attribute classifying an event with tags.</summary>
    public const string TagAttribute = "Cratis.Chronicle.TagAttribute";

    /// <summary>The attribute classifying an event with tags, plural form.</summary>
    public const string TagsAttribute = "Cratis.Chronicle.TagsAttribute";

    /// <summary>The attribute marking an event as a tombstone.</summary>
    public const string TombstoneAttribute = "Cratis.Chronicle.Events.TombstoneAttribute";

    /// <summary>The attribute marking an event as compensating another.</summary>
    public const string CompensationForAttribute = "Cratis.Chronicle.Events.CompensationForAttribute";

    /// <summary>The generic attribute marking an event as compensating another.</summary>
    public const string CompensationForAttributeOfT = "Cratis.Chronicle.Events.CompensationForAttribute`1";

    /// <summary>The attribute marking a value as personally identifiable information.</summary>
    public const string PiiAttribute = "Cratis.Chronicle.Compliance.GDPR.PIIAttribute";

    /// <summary>The enum classifying special categories of personal data.</summary>
    public const string SpecialCategory = "Cratis.Chronicle.Compliance.GDPR.SpecialCategory";

    /// <summary>The attribute encrypting an operational secret.</summary>
    public const string EncryptedAttribute = "Cratis.Chronicle.ProtectedValues.EncryptedAttribute";

    /// <summary>The attribute withholding a value from command auditing.</summary>
    public const string NotAuditedAttribute = "Cratis.Arc.Chronicle.Commands.NotAuditedAttribute";

    /// <summary>The attribute narrowing a command to an event source type.</summary>
    public const string EventSourceTypeAttribute = "Cratis.Chronicle.Events.EventSourceTypeAttribute";

    /// <summary>The attribute narrowing a command to an event stream type.</summary>
    public const string EventStreamTypeAttribute = "Cratis.Chronicle.Events.EventStreamTypeAttribute";

    /// <summary>The attribute narrowing a command to an event stream identifier.</summary>
    public const string EventStreamIdAttribute = "Cratis.Chronicle.Events.EventStreamIdAttribute";

    /// <summary>The generic attribute declaring the event source definition and stream a command appends through.</summary>
    public const string ArcEventSourceAttributeOfT = "Cratis.Arc.Chronicle.Commands.EventSourceAttribute`1";

    /// <summary>The generic attribute filtering a reactor or reducer to the events of an event source definition and stream.</summary>
    public const string FromEventSourceAttributeOfT = "Cratis.Chronicle.EventSources.FromEventSourceAttribute`1";

    /// <summary>The attribute declaring a type as an event source definition.</summary>
    public const string EventSourceDefinitionAttribute = "Cratis.Chronicle.EventSources.EventSourceAttribute";

    /// <summary>The generic attribute scoping a read model to one event stream.</summary>
    public const string ReadModelEventStreamAttribute = "Cratis.Chronicle.ReadModels.EventStreamAttribute`1";

    /// <summary>The attribute declaring a stream of an event source definition.</summary>
    public const string EventStreamDefinitionAttribute = "Cratis.Chronicle.EventSources.EventStreamAttribute";

    /// <summary>The attribute requiring a property of an event to be unique.</summary>
    public const string UniqueAttribute = "Cratis.Chronicle.Events.Constraints.UniqueAttribute";

    /// <summary>The interface a constraint declared in code implements.</summary>
    public const string Constraint = "Cratis.Chronicle.Events.Constraints.IConstraint";

    /// <summary>The interface a fluent projection implements.</summary>
    public const string ProjectionFor = "Cratis.Chronicle.Projections.IProjectionFor`1";

    /// <summary>The base class a specification derives from.</summary>
    public const string Specification = "Cratis.Specifications.Specification";

    /// <summary>The attribute configuring a projection.</summary>
    public const string ProjectionAttribute = "Cratis.Chronicle.Projections.ProjectionAttribute";

    /// <summary>The interface a reducer implements.</summary>
    public const string ReducerFor = "Cratis.Chronicle.Reducers.IReducerFor`1";

    /// <summary>The marker interface a reactor implements.</summary>
    public const string Reactor = "Cratis.Chronicle.Reactors.IReactor";

    /// <summary>The attribute configuring a reactor.</summary>
    public const string ReactorAttribute = "Cratis.Chronicle.Reactors.ReactorAttribute";

    /// <summary>The context of an event occurrence a reactor handler may take alongside the event.</summary>
    public const string EventContext = "Cratis.Chronicle.Events.EventContext";

    /// <summary>The interface a reactor implements to choose the event source its returned events are appended to.</summary>
    public const string CanProvideEventSourceId = "Cratis.Chronicle.Events.ICanProvideEventSourceId";

    /// <summary>The interface choosing the stream identifier of appended reactor events.</summary>
    public const string CanProvideEventStreamId = "Cratis.Chronicle.Events.ICanProvideEventStreamId";

    /// <summary>The marker interface for registered event source definitions.</summary>
    public const string EventSourceDefinition = "Cratis.Chronicle.EventSources.IEventSource";

    /// <summary>The attribute a reactor uses to execute the commands it returns as the system.</summary>
    public const string ExecuteCommandsAsSystemAttribute = "Cratis.Arc.Chronicle.Reactors.ExecuteCommandsAsSystemAttribute";

    /// <summary>The attribute filtering what an observer receives to events carrying a tag.</summary>
    public const string FilterEventsByTagAttribute = "Cratis.Chronicle.FilterEventsByTagAttribute";

    /// <summary>The attribute naming the event store whose inbox an observer or event belongs to.</summary>
    public const string EventStoreAttribute = "Cratis.Chronicle.Events.EventStoreAttribute";

    /// <summary>The attribute naming the event sequence an observer observes.</summary>
    public const string EventSequenceAttribute = "Cratis.Chronicle.EventSequences.EventSequenceAttribute";

    /// <summary>The attribute saying an observer observes the event log.</summary>
    public const string EventLogAttribute = "Cratis.Chronicle.EventSequences.EventLogAttribute";

    /// <summary>The attribute marking a reactor handler as running only while the reactor replays.</summary>
    public const string ReplayAttribute = "Cratis.Chronicle.Reactors.ReplayAttribute";

    /// <summary>The base type an aggregate root derives from.</summary>
    public const string AggregateRoot = "Cratis.Arc.Chronicle.Aggregates.AggregateRoot";

    /// <summary>The interface every aggregate root implements.</summary>
    public const string AggregateRootInterface = "Cratis.Arc.Chronicle.Aggregates.IAggregateRoot";

    /// <summary>The base type every FluentValidation validator derives from.</summary>
    public const string AbstractValidator = "FluentValidation.AbstractValidator`1";

    /// <summary>The base type of an ASP.NET Core controller.</summary>
    public const string ControllerBase = "Microsoft.AspNetCore.Mvc.ControllerBase";

    /// <summary>The attribute marking a controller method as taking its argument from the request body.</summary>
    public const string FromBodyAttribute = "Microsoft.AspNetCore.Mvc.FromBodyAttribute";

    /// <summary>The interface every transport level result of a controller method implements.</summary>
    public const string ActionResultInterface = "Microsoft.AspNetCore.Mvc.IActionResult";

    /// <summary>The base type the transport level results of a controller method derive from.</summary>
    public const string ActionResult = "Microsoft.AspNetCore.Mvc.ActionResult";

    /// <summary>The transport level result carrying the value a controller method really returns.</summary>
    public const string ActionResultOfT = "Microsoft.AspNetCore.Mvc.ActionResult`1";

    /// <summary>The token a query is handed to observe cancellation through.</summary>
    public const string CancellationToken = "System.Threading.CancellationToken";

    /// <summary>The everything a query is performed with, which the host fills in.</summary>
    public const string QueryContext = "Cratis.Arc.Queries.QueryContext";

    /// <summary>The sequence a specification appends the events it starts from to.</summary>
    public const string EventSequence = "Cratis.Chronicle.EventSequences.IEventSequence";

    /// <summary>The scenario a specification issues a command through in process.</summary>
    public const string CommandScenario = "Cratis.Arc.Testing.Commands.CommandScenario`1";

    /// <summary>The builder a specification states the state of one event source with.</summary>
    public const string CommandScenarioSourceGivenBuilder = "Cratis.Arc.Chronicle.Testing.Commands.CommandScenarioSourceGivenBuilder`1";

    /// <summary>The scenario a specification drives a read model through in process.</summary>
    public const string ReadModelScenario = "Cratis.Chronicle.Testing.ReadModels.ReadModelScenario`1";

    /// <summary>The builder a specification states the events one event source had seen with.</summary>
    public const string ReadModelSourceGivenBuilder = "Cratis.Chronicle.Testing.ReadModels.ReadModelSourceGivenBuilder`1";

    /// <summary>The builder a specification states the events one event source had seen into the event log of a scenario with.</summary>
    public const string EventSourceGivenBuilder = "Cratis.Chronicle.Testing.EventSequences.EventSourceGivenBuilder";

    /// <summary>The builder a specification appends the event under test through.</summary>
    public const string EventSourceWhenBuilder = "Cratis.Chronicle.Testing.EventSequences.EventSourceWhenBuilder";

    /// <summary>The scenario a specification appends events through in process, without a command pipeline.</summary>
    public const string EventScenario = "Cratis.Chronicle.Testing.EventSequences.EventScenario";

    /// <summary>The scenario a specification drives a reactor through in process.</summary>
    public const string ReactorScenario = "Cratis.Chronicle.Testing.Reactors.ReactorScenario`1";

    /// <summary>The builder a reactor scenario delivers the events of one event source through.</summary>
    public const string ReactorSourceGivenBuilder = "Cratis.Chronicle.Testing.Reactors.ReactorSourceGivenBuilder`1";

    /// <summary>The extensions a specification issues a command through over HTTP.</summary>
    public const string HttpClientExtensions = "Cratis.Chronicle.XUnit.Integration.HttpClientExtensions";

    /// <summary>The attribute marking a method as one assertion of a specification.</summary>
    public const string FactAttribute = "Xunit.FactAttribute";

    /// <summary>The page of a result a query is performed for, which the host fills in from the request.</summary>
    public const string Paging = "Cratis.Arc.Queries.Paging";

    /// <summary>The order a result is returned in, which the host fills in from the request.</summary>
    public const string Sorting = "Cratis.Arc.Queries.Sorting";

    /// <summary>The attribute giving a read model or a query a route of its own rather than the conventional one.</summary>
    public const string PathAttribute = "Cratis.Arc.Queries.ModelBound.PathAttribute";

    /// <summary>The interface a query reads a read model through, and the collaborator a generated query specification substitutes.</summary>
    public const string ReadModels = "Cratis.Chronicle.ReadModels.IReadModels";

    /// <summary>The base class of a specification against a running Chronicle host.</summary>
    internal const string IntegrationSpecification = "Cratis.Chronicle.XUnit.Integration.Specification`1";

    /// <summary>The base class of a specification against a running host with its own factory and startup.</summary>
    internal const string IntegrationSpecificationWithStartup = "Cratis.Chronicle.XUnit.Integration.Specification`3";

    /// <summary>The base class handing a shared context to the assertions of an integration specification.</summary>
    internal const string IntegrationGiven = "Cratis.Chronicle.XUnit.Integration.Given`1";

    /// <summary>The in-process host an integration specification can derive from.</summary>
    internal const string ChronicleOrleansFixture = "Cratis.Chronicle.XUnit.Integration.ChronicleOrleansFixture`1";

    /// <summary>The client host an integration specification can derive from.</summary>
    internal const string ChronicleClientFixture = "Cratis.Chronicle.XUnit.Integration.ChronicleClientFixture`1";

    /// <summary>The client host with its own factory and startup.</summary>
    internal const string ChronicleClientFixtureWithStartup = "Cratis.Chronicle.XUnit.Integration.ChronicleClientFixture`3";

    /// <summary>The event log that scenarios may write to.</summary>
    internal const string EventLog = "Cratis.Chronicle.EventSequences.IEventLog";

    /// <summary>The sequence used to queue writes in a transaction.</summary>
    internal const string TransactionalEventSequence = "Cratis.Chronicle.EventSequences.ITransactionalEventSequence";

    /// <summary>The extensions that write through a typed event source.</summary>
    internal const string EventSequenceEventSourceExtensions = "Cratis.Chronicle.EventSequences.EventSequenceEventSourceExtensions";

    /// <summary>The extensions for appending with a decision read.</summary>
    internal const string DecisionReadExtensions = "Cratis.Chronicle.ReadModels.DecisionReadExtensions";

    /// <summary>The extensions that perform event sequence operations.</summary>
    internal const string EventSequenceOperations = "Cratis.Chronicle.EventSequences.Operations.EventSequenceOperations";

    /// <summary>The extensions that configure a command scenario backed by Chronicle.</summary>
    internal const string CommandScenarioChronicleExtensions = "Cratis.Arc.Chronicle.Testing.Commands.CommandScenarioChronicleExtensions";

    /// <summary>The entry point to a command scenario's starting state.</summary>
    internal const string CommandScenarioChronicleGivenBuilder = "Cratis.Arc.Chronicle.Testing.Commands.CommandScenarioChronicleGivenBuilder`1";

    /// <summary>The entry point to a read-model scenario's starting state.</summary>
    internal const string ReadModelScenarioGivenBuilder = "Cratis.Chronicle.Testing.ReadModels.ReadModelScenarioGivenBuilder`1";

    /// <summary>The builder with which a read model is seeded for a composite key.</summary>
    internal const string ReadModelKeyGivenBuilder = "Cratis.Chronicle.Testing.ReadModels.ReadModelKeyGivenBuilder`1";

    /// <summary>The entry point to an event scenario's starting state.</summary>
    internal const string EventScenarioGivenBuilder = "Cratis.Chronicle.Testing.EventSequences.EventScenarioGivenBuilder";

    /// <summary>The entry point to an event scenario's action.</summary>
    internal const string EventScenarioWhenBuilder = "Cratis.Chronicle.Testing.EventSequences.EventScenarioWhenBuilder";

    /// <summary>The entry point to a reactor scenario's event and read-model fixtures.</summary>
    internal const string ReactorScenarioGivenBuilder = "Cratis.Chronicle.Testing.Reactors.ReactorScenarioGivenBuilder`1";

    /// <summary>
    /// The attribute marking an event that closes its stream.
    /// </summary>
    internal const string ClosesStreamAttribute = "Cratis.Chronicle.Events.Constraints.ClosesStreamAttribute";

    /// <summary>
    /// The result of executing a command through the pipeline.
    /// </summary>
    internal const string CommandResult = "Cratis.Arc.Commands.CommandResult";

    /// <summary>
    /// The stable receipt for a reactor delivery.
    /// </summary>
    internal const string ReactorDelivery = "Cratis.Chronicle.Reactors.ReactorDelivery";

    /// <summary>
    /// The identity of a reactor delivery receipt.
    /// </summary>
    internal const string DeliveryId = "Cratis.Chronicle.Reactors.DeliveryId";
}
