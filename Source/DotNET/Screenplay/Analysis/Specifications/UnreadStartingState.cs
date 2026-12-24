// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Finds the first change to a scenario's starting state that its reader would not state.</summary>
/// <param name="models">The models owning the authored setup and its helpers.</param>
internal sealed class UnreadStartingState(SemanticModels models)
{
    const string GivenAlias = "Given";
    const string WhenAlias = "When";
    const string InitializeMethod = "InitializeAsync";

    readonly OverriddenSteps _overridden = new(models);

    enum ScenarioKind
    {
        Command = 0,
        Event = 1,
        ReadModel = 2,
        Reactor = 3
    }

    /// <summary>Rejects incomplete setup without replacing any reason the reader has already found.</summary>
    /// <param name="steps">The type the scenario's steps are written on.</param>
    /// <param name="draft">The scenario collected so far.</param>
    /// <param name="reactor">Whether the reactor reader will read the deliveries.</param>
    public void Reject(INamedTypeSymbol steps, SpecificationDraft draft, bool reactor = false)
    {
        if (draft.Unreadable is not null)
        {
            return;
        }

        var chain = SpecificationMembers.ChainOf(steps).Select(type => models.SourceOf(type.OriginalDefinition)).ToArray();
        var reads = new ReadableSteps(chain, KindOf(steps, reactor), ActionAt(draft));
        var reason = RootsOf(chain)
            .Select(body => FirstUnread(body, new(reads)))
            .FirstOrDefault(_ => _ is not null) ?? _overridden.NeverRun(chain);
        if (reason is not null)
        {
            draft.CannotReadStartingState(reason);
        }
    }

    static Location? ActionAt(SpecificationDraft draft) =>
        draft.When is { } action && draft.GetStateEvidence().TryGetValue(action, out var evidence) ? evidence.Source : null;

    static ScenarioKind KindOf(INamedTypeSymbol steps, bool reactor)
    {
        if (reactor)
        {
            return ScenarioKind.Reactor;
        }

        if (SpecificationMembers.ReadModelOf(steps) is not null)
        {
            return ScenarioKind.ReadModel;
        }

        return SpecificationMembers.HoldsAnEventScenario(steps) ? ScenarioKind.Event : ScenarioKind.Command;
    }

    static IEnumerable<Body> RootsOf(IEnumerable<INamedTypeSymbol> chain) => chain
        .SelectMany(type => type.DeclaringSyntaxReferences)
        .Select(_ => _.GetSyntax())
        .OfType<TypeDeclarationSyntax>()
        .SelectMany(declaration => declaration.Members.SelectMany(MemberRoots).Concat(PrimaryConstructorRoots(declaration)));

    static IEnumerable<Body> PrimaryConstructorRoots(TypeDeclarationSyntax declaration) =>
        declaration.BaseList is { } bases
            ? bases.Types.OfType<PrimaryConstructorBaseTypeSyntax>().Select(constructor => new Body(constructor, "a constructor"))
            : [];

    static IEnumerable<Body> MemberRoots(MemberDeclarationSyntax declaration) => declaration switch
    {
        ConstructorDeclarationSyntax constructor => ConstructorBodies(constructor),
        FieldDeclarationSyntax field => FieldRoots(field),
        PropertyDeclarationSyntax { Initializer: { } value } property => [Initializer(value, property.Identifier.ValueText)],
        MethodDeclarationSyntax method => StepRoots(method),
        _ => []
    };

    static IEnumerable<Body> FieldRoots(FieldDeclarationSyntax field) => field.Declaration.Variables
        .Where(_ => _.Initializer is not null).Select(_ => Initializer(_.Initializer!, _.Identifier.ValueText));

    static IEnumerable<Body> StepRoots(MethodDeclarationSyntax method)
    {
        var name = method.Identifier.ValueText;
        return IsSetupStep(method, name) && ((SyntaxNode?)method.Body ?? method.ExpressionBody?.Expression) is { } body
            ? [new(body, name, name)]
            : [];
    }

    static bool IsSetupStep(MethodDeclarationSyntax method, string name) =>
        name == SpecificationMembers.EstablishMethod || name == SpecificationMembers.BecauseMethod || name == InitializeMethod ||
        (IsAlias(name) && method.ParameterList.Parameters.Count == 0);

    static bool IsAlias(string name) => name == GivenAlias || name == WhenAlias;

    static IEnumerable<Body> ConstructorBodies(ConstructorDeclarationSyntax constructor)
    {
        if (constructor.Initializer is { } initializer)
        {
            yield return new(initializer, "a constructor");
        }

        if (((SyntaxNode?)constructor.Body ?? constructor.ExpressionBody?.Expression) is { } body)
        {
            yield return new(body, "a constructor");
        }
    }

    static Body Initializer(EqualsValueClauseSyntax value, string member) => new(value.Value, $"the initializer of '{member}'");

    static bool IsFact(SyntaxNode body, SemanticModel model) =>
        body.Parent?.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } declaration &&
        model.GetDeclaredSymbol(declaration)?.GetAttribute(WellKnownTypeNames.FactAttribute) is not null;

    static IEnumerable<Body> BodiesOf(IMethodSymbol source, string place) => source.MethodKind == MethodKind.Constructor
        ? source.DeclaringSyntaxReferences.Select(_ => _.GetSyntax()).OfType<ConstructorDeclarationSyntax>().SelectMany(ConstructorBodies)
        : HandlerBodies.Of(source).Select(body => new Body(body, place));

    static bool IsCalled(IdentifierNameSyntax name)
    {
        ExpressionSyntax expression = name.Parent is MemberAccessExpressionSyntax access && access.Name == name ? access : name;
        return expression.Parent is InvocationExpressionSyntax invocation && invocation.Expression == expression;
    }

    static bool PassesSetup(Call call) => PassesSetup(call.Invocation.ArgumentList, call.Model) ||
        (call.Invocation.Expression is MemberAccessExpressionSyntax access && ReceivesSetup(access.Expression, call.Model)) ||
        (call.Model.GetOperation(call.Invocation) is IInvocationOperation operation && ScenarioStartingStateCalls.CarriesSetup(operation.Instance?.Type));

    static bool ReceivesSetup(ExpressionSyntax receiver, SemanticModel model) =>
        ScenarioStartingStateCalls.CarriesSetup(model.GetTypeInfo(receiver).Type) ||
        (MappingSourceReader.Unwrap(receiver) is BaseObjectCreationExpressionSyntax creation && PassesSetup(creation.ArgumentList, model));

    static bool PassesSetup(ArgumentListSyntax? arguments, SemanticModel model) => arguments?.Arguments.Any(argument => ScenarioStartingStateCalls.CarriesSetup(model.GetTypeInfo(argument.Expression).Type)) == true;

    static string UnreadSeed(string call) => $"it gives starting state with '{call}', which Arc does not read";

    static string UnreadAction(Body body, IMethodSymbol method, string call) =>
        body.Step == SpecificationMembers.EstablishMethod
            ? EarlierAction(method, call)
            : $"{body.Place} uses '{call}', which Arc does not read as this scenario's action";

    static string EarlierAction(IMethodSymbol method, string call) => method.Name == SpecificationCalls.EventsMethod
        ? $"it appends events with '{call}' before the append it is about, and Arc does not read what that append changed"
        : $"it runs a command with '{call}' before the one it is about, and Arc does not read what that command changed";

    static string MisplacedSeed(Body body, ReadableSteps reads, string call) =>
        $"{body.Place} gives starting state with '{call}', and Arc " + (body.CalledStep
            ? "does not read starting state from a step that is called this way"
            : "reads starting state only directly in " +
                (reads.Kind is ScenarioKind.ReadModel or ScenarioKind.Reactor ? "Establish or Because" : "Establish"));

    static bool ReadsAction(ReadableSteps reads, Body body, Call call) =>
        body.Step == SpecificationMembers.BecauseMethod && reads.Action is { } action &&
        action.SourceTree == call.Invocation.SyntaxTree && action.SourceSpan == call.Invocation.Span;

    static bool AllowsSeed(ReadableSteps reads, Body body, Call call) =>
        reads.Kind == ScenarioKind.Reactor ? AllowsReactorStep(body, call) : AllowsStep(reads, body, call);

    static bool AllowsReactorStep(Body body, Call call) =>
        call.Method.ContainingType.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) && IsExplicitStep(body.Step);

    static bool IsExplicitStep(string? step) => step == SpecificationMembers.EstablishMethod || step == SpecificationMembers.BecauseMethod;

    static bool IsLifecycle(string name) => IsExplicitStep(name) || name == InitializeMethod;

    static bool AllowsStep(ReadableSteps reads, Body body, Call call) =>
        !call.Method.ContainingType.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) && ReadsSeedAtStep(reads, body, call);

    static bool ReadsSeedAtStep(ReadableSteps reads, Body body, Call call) => body.Step switch
    {
        SpecificationMembers.EstablishMethod => true,
        SpecificationMembers.BecauseMethod => reads.Kind == ScenarioKind.ReadModel || (reads.Kind == ScenarioKind.Event && ReadsAction(reads, body, call)),
        _ => false
    };

    string? FirstUnread(Body body, Traversal traversal)
    {
        if (models.For(body.Node.SyntaxTree) is not { } model || IsFact(body.Node, model))
        {
            return null;
        }

        return body.Node.DescendantNodesAndSelf(descendIntoChildren: _ => _ is not LocalFunctionStatementSyntax)
            .Select(node => CheckNode(body, traversal, model, node))
            .FirstOrDefault(_ => _ is not null);
    }

    string? CheckNode(Body body, Traversal traversal, SemanticModel model, SyntaxNode node) => node switch
    {
        BaseObjectCreationExpressionSyntax creation => CheckCreation(traversal, model, creation),
        ConstructorInitializerSyntax initializer => FollowConstructor(traversal, model, initializer, initializer.ArgumentList),
        PrimaryConstructorBaseTypeSyntax initializer => FollowConstructor(traversal, model, initializer, initializer.ArgumentList),
        InvocationExpressionSyntax invocation when model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method =>
            CheckCall(body, traversal, new(invocation, method, model)),
        IdentifierNameSyntax name => CheckDelegate(body, traversal, model, name),
        _ => null
    };

    string? CheckDelegate(Body body, Traversal traversal, SemanticModel model, IdentifierNameSyntax name)
    {
        var step = name.Identifier.ValueText;
        if (!IsLifecycle(step) || IsCalled(name))
        {
            return null;
        }

        // Only a bound method counts: nameof() offers its method group as candidates and runs nothing.
        return model.GetSymbolInfo(name).Symbol is IMethodSymbol { MethodKind: MethodKind.Ordinary } method && IsOnChain(traversal, method)
            ? $"{body.Place} uses '{step}' as a delegate, and Arc cannot tell when or how often it runs"
            : null;
    }

    bool IsOnChain(Traversal traversal, IMethodSymbol method) =>
        traversal.Reads.Chain.Contains(models.SourceOf(method.OriginalDefinition.ContainingType.OriginalDefinition), SymbolEqualityComparer.Default);

    string? CheckCall(Body body, Traversal traversal, Call call)
    {
        if (call.Method.GetAttribute(WellKnownTypeNames.FactAttribute) is not null)
        {
            return null;
        }

        var kind = ScenarioStartingStateCalls.Classify(call.Method);
        if (kind == ScenarioStartingStateCalls.Kind.Ignored)
        {
            return FollowCall(body, traversal, call);
        }

        if (ScenarioStartingStateCalls.IsSubstituteSetup(call.Invocation, call.Method, call.Model))
        {
            return null;
        }

        var label = ScenarioStartingStateCalls.LabelOf(call.Method);
        return kind switch
        {
            ScenarioStartingStateCalls.Kind.UnreadSeed => UnreadSeed(label),
            ScenarioStartingStateCalls.Kind.Action => ReadsAction(traversal.Reads, body, call) ? null : UnreadAction(body, call.Method, label),
            _ => AllowsSeed(traversal.Reads, body, call) ? null : MisplacedSeed(body, traversal.Reads, label)
        };
    }

    string? CheckCreation(Traversal traversal, SemanticModel model, BaseObjectCreationExpressionSyntax creation) =>
        ScenarioStartingStateCalls.InitialStateOf(creation, model) is { } label
            ? UnreadSeed(label)
            : FollowConstructor(traversal, model, creation, creation.ArgumentList);

    string? FollowConstructor(Traversal traversal, SemanticModel model, SyntaxNode construction, ArgumentListSyntax? arguments) =>
        PassesSetup(arguments, model) && model.GetSymbolInfo(construction).Symbol is IMethodSymbol constructor
            ? Follow(traversal, constructor, "a constructor")
            : null;

    string? FollowCall(Body body, Traversal traversal, Call call)
    {
        var original = (call.Method.ReducedFrom ?? call.Method).OriginalDefinition;
        var owner = models.SourceOf(original.ContainingType.OriginalDefinition);
        var onChain = traversal.Reads.Chain.Contains(owner, SymbolEqualityComparer.Default);
        if (onChain && IsLifecycle(original.Name))
        {
            return FollowStepCall(body, traversal, call, original);
        }

        return onChain || SymbolEqualityComparer.Default.Equals(body.HelperOwner, owner) || PassesSetup(call)
            ? Follow(traversal, original, $"'{original.Name}'")
            : null;
    }

    string? FollowStepCall(Body body, Traversal traversal, Call call, IMethodSymbol step)
    {
        if (LifecycleCalls.RunsAsWritten(body.Node, body.Step, call.Invocation, call.Model))
        {
            return null;
        }

        var receiver = call.Invocation.Expression is MemberAccessExpressionSyntax { Expression: BaseExpressionSyntax } ? "base." : string.Empty;
        var onScenario = call.Invocation.Expression is IdentifierNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax };
        var target = onScenario ? _overridden.MostDerived(traversal.Reads.Chain, step) : step;
        var reason = Follow(traversal, target, $"{body.Place} calls '{receiver}{step.Name}', which", calledStep: true);

        return reason is not null && body.Step == InitializeMethod && LifecycleCalls.RepeatedStep(body.Node, call.Model) is { } repeated
            ? $"{InitializeMethod} calls '{repeated}' more than once, and Arc does not read what the repeated call changed"
            : reason;
    }

    string? Follow(Traversal traversal, IMethodSymbol method, string place, bool calledStep = false)
    {
        var original = method.OriginalDefinition;
        var source = original.DeclaringSyntaxReferences.Length > 0 ? original : models.SourceOf(original);
        if (source is null || !traversal.Visited.Add(source))
        {
            return null;
        }

        var owner = models.SourceOf(source.ContainingType.OriginalDefinition);
        return BodiesOf(source, place)
            .Select(body => FirstUnread(body with { HelperOwner = owner, CalledStep = calledStep }, traversal))
            .FirstOrDefault(_ => _ is not null);
    }

    readonly record struct Body(SyntaxNode Node, string Place, string? Step = null, INamedTypeSymbol? HelperOwner = null, bool CalledStep = false);

    readonly record struct Call(InvocationExpressionSyntax Invocation, IMethodSymbol Method, SemanticModel Model);

    sealed record Traversal(ReadableSteps Reads)
    {
        public HashSet<IMethodSymbol> Visited { get; } = new(SymbolEqualityComparer.Default);
    }

    sealed record ReadableSteps(IReadOnlyList<INamedTypeSymbol> Chain, ScenarioKind Kind, Location? Action);
}
