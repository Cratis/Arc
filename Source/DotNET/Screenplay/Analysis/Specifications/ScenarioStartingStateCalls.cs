// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Classifies scenario setup by the declaring symbols, independently of the spelling at the call site.</summary>
internal static class ScenarioStartingStateCalls
{
    static readonly FrozenSet<string> _scenarioTypes = new[]
    {
        WellKnownTypeNames.CommandScenario,
        WellKnownTypeNames.CommandScenarioChronicleGivenBuilder,
        WellKnownTypeNames.CommandScenarioSourceGivenBuilder,
        WellKnownTypeNames.ReadModelScenario,
        WellKnownTypeNames.ReadModelScenarioGivenBuilder,
        WellKnownTypeNames.ReadModelSourceGivenBuilder,
        WellKnownTypeNames.ReadModelKeyGivenBuilder,
        WellKnownTypeNames.EventScenario,
        WellKnownTypeNames.EventScenarioGivenBuilder,
        WellKnownTypeNames.EventSourceGivenBuilder,
        WellKnownTypeNames.EventScenarioWhenBuilder,
        WellKnownTypeNames.EventSourceWhenBuilder,
        WellKnownTypeNames.ReactorScenario,
        WellKnownTypeNames.ReactorScenarioGivenBuilder,
        WellKnownTypeNames.ReactorSourceGivenBuilder
    }.ToFrozenSet(StringComparer.Ordinal);

    static readonly FrozenSet<string> _harmlessNames = new[]
    {
        "ScenarioTime", "Clock", "Tenant", "PinGeneratedValue", "AllowGeneration", "WithPrincipal", "WithClaims",
        "Unauthenticated", "UseDecisionReads", "EnableDecisionReads", "WithProjection", "WithStrictEventSubscription", "WithStrictFidelity",
        SpecificationCalls.ValidateMethod, "ForEventSource", "ForEventSourceId", "ForKey", "OnStream", "WithTags", "OnRoute"
    }.ToFrozenSet(StringComparer.Ordinal);

    /// <summary>How a call affects what a scenario states.</summary>
    internal enum Kind
    {
        /// <summary>The call is unrelated or allowed.</summary>
        Ignored = 0,

        /// <summary>The call gives state the reader can read if placed directly in the appropriate step.</summary>
        ReadableSeed = 1,

        /// <summary>The call gives state the reader never reads.</summary>
        UnreadSeed = 2,

        /// <summary>The call can be the action a scenario is about, but cannot give starting state.</summary>
        Action = 3
    }

    /// <summary>Classifies a resolved call without deciding whether its location can be read.</summary>
    /// <param name="method">The method being called.</param>
    /// <returns>Whether the call changes the scenario and how the reader handles that change.</returns>
    public static Kind Classify(IMethodSymbol method)
    {
        var declaring = (method.ReducedFrom ?? method).ContainingType;
        var name = method.Name;
        if (IsExtensionSeed(declaring, name))
        {
            return Kind.UnreadSeed;
        }

        if (IsSequence(declaring))
        {
            return ClassifySequence(method, declaring);
        }

        if (IsAction(method, declaring))
        {
            return Kind.Action;
        }

        if (IsReadableSeed(method, declaring))
        {
            return Kind.ReadableSeed;
        }

        return IsScenarioOrBuilder(declaring) && !IsHarmless(declaring, name) ? Kind.UnreadSeed : Kind.Ignored;
    }

    /// <summary>Checks whether a value's type can carry scenario setup to a helper.</summary>
    /// <param name="type">The receiver or argument type.</param>
    /// <returns>Whether the type is a scenario, builder, or event sequence.</returns>
    public static bool CarriesSetup(ITypeSymbol? type) => IsScenarioOrBuilder(type) || IsSequence(type);

    /// <summary>Names the unread call without revealing the values it was given.</summary>
    /// <param name="method">The method being called.</param>
    /// <returns>A name distinguishing the call from any supported form.</returns>
    public static string LabelOf(IMethodSymbol method) =>
        method.ContainingType.Is(WellKnownTypeNames.ReadModelKeyGivenBuilder) && method.Name == SpecificationCalls.ReadModelMethod
            ? "Given.ForKey(...).ReadModel"
            : method.Name;

    /// <summary>Names construction with a starting read model, if one was supplied.</summary>
    /// <param name="creation">The explicit or target-typed creation.</param>
    /// <param name="model">The model resolving its constructor and arguments.</param>
    /// <returns>The constructor label, or null if there is no starting model.</returns>
    public static string? InitialStateOf(BaseObjectCreationExpressionSyntax creation, SemanticModel model)
    {
        if (model.GetOperation(creation) is not IObjectCreationOperation { Constructor: { } constructor } operation ||
            !constructor.ContainingType.Is(WellKnownTypeNames.ReadModelScenario))
        {
            return null;
        }

        var initialState = operation.Arguments.FirstOrDefault(_ => !_.IsImplicit && _.Parameter?.Name == "initialState");
        return initialState is null || initialState.Value.ConstantValue is { HasValue: true, Value: null }
            ? null
            : $"new {constructor.ContainingType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}(initialState)";
    }

    /// <summary>Checks whether a call arranges or verifies a substitute rather than changing the scenario.</summary>
    /// <param name="call">The event sequence call.</param>
    /// <param name="method">Its resolved method.</param>
    /// <param name="model">The model resolving surrounding calls.</param>
    /// <returns>Whether the call is an NSubstitute setup or check.</returns>
    public static bool IsSubstituteSetup(InvocationExpressionSyntax call, IMethodSymbol method, SemanticModel model)
    {
        var declaring = (method.ReducedFrom ?? method).ContainingType;
        if (!IsSequence(declaring) && !IsExtensionSeed(declaring, method.Name))
        {
            return false;
        }

        return IsConfiguredCall(call, model) || IsInsideSubstituteCallback(call, model) || IsReceivedCheck(call, model);
    }

    static bool IsConfiguredCall(InvocationExpressionSyntax call, SemanticModel model) =>
        call.Ancestors().OfType<InvocationExpressionSyntax>().Any(wrapper =>
            IsSubstituteCall(wrapper, model, "Returns", "Throws") && HasConfiguredReceiver(wrapper, call, model));

    static bool HasConfiguredReceiver(InvocationExpressionSyntax wrapper, InvocationExpressionSyntax call, SemanticModel model)
    {
        if (model.GetSymbolInfo(wrapper).Symbol is not IMethodSymbol method)
        {
            return false;
        }

        if (method.ReducedFrom is not null && wrapper.Expression is MemberAccessExpressionSyntax access)
        {
            return MappingSourceReader.Unwrap(access.Expression) == call;
        }

        // Static spelling of the same extension: the argument bound to `this` is the configured call.
        return method.IsExtensionMethod && wrapper.ArgumentList.Arguments.Any(argument =>
            MappingSourceReader.Unwrap(argument.Expression) == call &&
            model.GetOperation(argument) is IArgumentOperation { Parameter.Ordinal: 0 });
    }

    static bool IsInsideSubstituteCallback(InvocationExpressionSyntax call, SemanticModel model) =>
        call.Ancestors().OfType<AnonymousFunctionExpressionSyntax>().Any(callback =>
            callback.Parent is ArgumentSyntax { Parent.Parent: InvocationExpressionSyntax wrapper } && IsSubstituteCall(wrapper, model, "When", "InOrder"));

    static bool IsReceivedCheck(InvocationExpressionSyntax call, SemanticModel model) =>
        call.Expression is MemberAccessExpressionSyntax access &&
        MappingSourceReader.Unwrap(access.Expression) is InvocationExpressionSyntax receiver &&
        IsSubstituteCall(receiver, model, "Received", "DidNotReceive");

    static bool IsAction(IMethodSymbol method, INamedTypeSymbol declaring) =>
        (SpecificationCalls.IsExecution(method) && method.Name != SpecificationCalls.ValidateMethod) ||
        (declaring.Is(WellKnownTypeNames.EventSourceWhenBuilder) && method.Name == SpecificationCalls.EventsMethod);

    static bool IsReadableSeed(IMethodSymbol method, INamedTypeSymbol declaring) =>
        SpecificationCalls.IsGivenEvents(method) || SpecificationCalls.IsGivenReadModel(method) || SpecificationCalls.IsSeedingTheEventLog(method) ||
        (declaring.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) && IsReactorSeed(method.Name));

    static bool IsReactorSeed(string name) => name == SpecificationCalls.EventsMethod || name == SpecificationCalls.ReadModelMethod;

    static bool IsSubstituteCall(InvocationExpressionSyntax invocation, SemanticModel model, params string[] prefixes) =>
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method &&
        string.Equals(method.ContainingAssembly?.Name, "NSubstitute", StringComparison.Ordinal) &&
        prefixes.Any(prefix => method.Name.StartsWith(prefix, StringComparison.Ordinal));

    static Kind ClassifySequence(IMethodSymbol method, INamedTypeSymbol declaring)
    {
        var name = method.Name;
        if (name == "Prepare" || StartsWithAny(name, "Get", "Has", "Is", "Verify"))
        {
            return Kind.Ignored;
        }

        return !IsOrImplements(declaring, WellKnownTypeNames.TransactionalEventSequence) && SpecificationCalls.IsGivenEvents(method)
            ? Kind.ReadableSeed
            : Kind.UnreadSeed;
    }

    static bool IsSequence(ITypeSymbol? type) =>
        IsOrImplements(type, WellKnownTypeNames.EventSequence) ||
        IsOrImplements(type, WellKnownTypeNames.EventLog) ||
        IsOrImplements(type, WellKnownTypeNames.TransactionalEventSequence);

    static bool IsOrImplements(ITypeSymbol? type, string name) => type.Is(name) || type?.FindInterface(name) is not null;

    static bool IsExtensionSeed(INamedTypeSymbol type, string name) =>
        (OnExtension(type, WellKnownTypeNames.CommandScenarioChronicleExtensions) && name == "AppendConcurrently") ||
        (OnExtension(type, WellKnownTypeNames.EventSequenceEventSourceExtensions) && IsTypedAppend(name)) ||
        (OnExtension(type, WellKnownTypeNames.DecisionReadExtensions) && name == "AppendMany") ||
        (OnExtension(type, WellKnownTypeNames.EventSequenceOperations) && name == "Perform");

    static bool IsTypedAppend(string name) => name == "Append" || name == "AppendMany" || name == "AppendPrepared";

    static bool OnExtension(INamedTypeSymbol type, string name) => type.Is(name) || type.ContainingType.Is(name);

    static bool IsScenarioOrBuilder(ITypeSymbol? type) => type is INamedTypeSymbol named && _scenarioTypes.Contains(named.FullMetadataName());

    static bool IsHarmless(INamedTypeSymbol declaring, string name) =>
        _harmlessNames.Contains(name) || StartsWithAny(name, "Instance", "Should", "Dispose") ||
        (declaring.Is(WellKnownTypeNames.EventScenario) && IsAtRestRead(name));

    static bool IsAtRestRead(string name) => name == "ReadContentAtRest" || name == "ReadAppendedGenerationAtRest";

    static bool StartsWithAny(string name, params string[] prefixes) => prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));
}
