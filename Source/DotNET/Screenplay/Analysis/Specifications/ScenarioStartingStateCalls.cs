// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Classifies scenario setup by the declaring symbols, independently of the spelling at the call site.</summary>
internal static class ScenarioStartingStateCalls
{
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

        return IsScenarioOrBuilder(declaring) && !IsHarmless(name) ? Kind.UnreadSeed : Kind.Ignored;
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

        return call.Ancestors().OfType<InvocationExpressionSyntax>()
                   .Any(wrapper => IsSubstituteCall(wrapper, model, "Returns", "When", "InOrder")) ||
               (call.Expression is MemberAccessExpressionSyntax access && access.Expression.DescendantNodesAndSelf()
                   .OfType<InvocationExpressionSyntax>().Any(receiver => IsSubstituteCall(receiver, model, "Received", "DidNotReceive")));
    }

    static bool IsAction(IMethodSymbol method, INamedTypeSymbol declaring) =>
        (SpecificationCalls.IsExecution(method) && method.Name != SpecificationCalls.ValidateMethod) ||
        (declaring.Is(WellKnownTypeNames.EventSourceWhenBuilder) && method.Name == SpecificationCalls.EventsMethod);

    static bool IsReadableSeed(IMethodSymbol method, INamedTypeSymbol declaring) =>
        SpecificationCalls.IsGivenEvents(method) || SpecificationCalls.IsGivenReadModel(method) || SpecificationCalls.IsSeedingTheEventLog(method) ||
        (declaring.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) && method.Name is SpecificationCalls.EventsMethod or SpecificationCalls.ReadModelMethod);

    static bool IsSubstituteCall(InvocationExpressionSyntax invocation, SemanticModel model, params string[] prefixes) =>
        model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method &&
        string.Equals(method.ContainingAssembly?.Name, "NSubstitute", StringComparison.Ordinal) &&
        prefixes.Any(prefix => method.Name.StartsWith(prefix, StringComparison.Ordinal));

    static Kind ClassifySequence(IMethodSymbol method, INamedTypeSymbol declaring)
    {
        var name = method.Name;
        if (name is "Prepare" || StartsWithAny(name, "Get", "Has", "Is", "Verify"))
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
        OnExtension(type, WellKnownTypeNames.CommandScenarioChronicleExtensions) && name == "AppendConcurrently" ||
        OnExtension(type, WellKnownTypeNames.EventSequenceEventSourceExtensions) && name is "Append" or "AppendMany" or "AppendPrepared" ||
        OnExtension(type, WellKnownTypeNames.DecisionReadExtensions) && name == "AppendMany" ||
        OnExtension(type, WellKnownTypeNames.EventSequenceOperations) && name == "Perform";

    static bool OnExtension(INamedTypeSymbol type, string name) => type.Is(name) || type.ContainingType.Is(name);

    static bool IsScenarioOrBuilder(ITypeSymbol? type) => (type as INamedTypeSymbol)?.FullMetadataName() is
        WellKnownTypeNames.CommandScenario or WellKnownTypeNames.CommandScenarioChronicleGivenBuilder or WellKnownTypeNames.CommandScenarioSourceGivenBuilder or
        WellKnownTypeNames.ReadModelScenario or WellKnownTypeNames.ReadModelScenarioGivenBuilder or WellKnownTypeNames.ReadModelSourceGivenBuilder or WellKnownTypeNames.ReadModelKeyGivenBuilder or
        WellKnownTypeNames.EventScenario or WellKnownTypeNames.EventScenarioGivenBuilder or WellKnownTypeNames.EventSourceGivenBuilder or WellKnownTypeNames.EventScenarioWhenBuilder or WellKnownTypeNames.EventSourceWhenBuilder or
        WellKnownTypeNames.ReactorScenario or WellKnownTypeNames.ReactorScenarioGivenBuilder or WellKnownTypeNames.ReactorSourceGivenBuilder;

    static bool IsHarmless(string name) => name is
        "ScenarioTime" or "Clock" or "Tenant" or "PinGeneratedValue" or "AllowGeneration" or "WithPrincipal" or "WithClaims" or
        "Unauthenticated" or "UseDecisionReads" or "EnableDecisionReads" or "WithProjection" or "WithStrictEventSubscription" or "WithStrictFidelity" or
        SpecificationCalls.ValidateMethod or "ForEventSource" or "ForEventSourceId" or "ForKey" or "OnStream" or "WithTags" or "OnRoute" ||
        StartsWithAny(name, "Instance", "Should", "Dispose");

    static bool StartsWithAny(string name, params string[] prefixes) => prefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    /// <summary>How a call affects what a scenario states.</summary>
    internal enum Kind
    {
        /// <summary>The call is unrelated or allowed.</summary>
        Ignored,

        /// <summary>The call gives state the reader can read if placed directly in the appropriate step.</summary>
        ReadableSeed,

        /// <summary>The call gives state the reader never reads.</summary>
        UnreadSeed,

        /// <summary>The call can be the action a scenario is about, but cannot give starting state.</summary>
        Action
    }
}
