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
    const string InitializeMethod = "InitializeAsync";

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
        var reads = new ReadableSteps(chain, KindOf(steps, reactor));
        var reason = RootsOf(chain)
            .Select(body => FirstUnread(body, new(reads)))
            .FirstOrDefault(_ => _ is not null);
        if (reason is not null)
        {
            draft.CannotRead(reason);
        }
    }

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
            ? bases.Types.OfType<PrimaryConstructorBaseTypeSyntax>().Select(constructor => new Body(constructor.ArgumentList, "a constructor"))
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
        return name is SpecificationMembers.EstablishMethod or SpecificationMembers.BecauseMethod or InitializeMethod &&
            ((SyntaxNode?)method.Body ?? method.ExpressionBody?.Expression) is { } body
            ? [new(body, name, name)]
            : [];
    }

    static IEnumerable<Body> ConstructorBodies(ConstructorDeclarationSyntax constructor)
    {
        if (constructor.Initializer is { } initializer)
        {
            yield return new(initializer.ArgumentList, "a constructor");
        }

        if (((SyntaxNode?)constructor.Body ?? constructor.ExpressionBody?.Expression) is { } body)
        {
            yield return new(body, "a constructor");
        }
    }

    static Body Initializer(EqualsValueClauseSyntax value, string member) => new(value.Value, $"the initializer of '{member}'");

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

    static bool IsFact(SyntaxNode body, SemanticModel model) =>
        body.Parent?.FirstAncestorOrSelf<MethodDeclarationSyntax>() is { } declaration &&
        model.GetDeclaredSymbol(declaration)?.GetAttribute(WellKnownTypeNames.FactAttribute) is not null;

    string? CheckNode(Body body, Traversal traversal, SemanticModel model, SyntaxNode node) => node switch
    {
        BaseObjectCreationExpressionSyntax creation when ScenarioStartingStateCalls.InitialStateOf(creation, model) is { } label => UnreadSeed(label),
        InvocationExpressionSyntax invocation when model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method =>
            CheckCall(body, traversal, new(invocation, method, model)),
        _ => null
    };

    string? CheckCall(Body body, Traversal traversal, Call call)
    {
        if (call.Method.GetAttribute(WellKnownTypeNames.FactAttribute) is not null)
        {
            return null;
        }

        var kind = ScenarioStartingStateCalls.Classify(call.Method);
        if (kind == ScenarioStartingStateCalls.Kind.Ignored)
        {
            return Follow(body, traversal, call);
        }

        if (ScenarioStartingStateCalls.IsSubstituteSetup(call.Invocation, call.Method, call.Model))
        {
            return null;
        }

        var label = ScenarioStartingStateCalls.LabelOf(call.Method);
        return kind switch
        {
            ScenarioStartingStateCalls.Kind.UnreadSeed => UnreadSeed(label),
            ScenarioStartingStateCalls.Kind.Action => body.Step == SpecificationMembers.BecauseMethod ? null : EarlierAction(call.Method, label),
            _ => traversal.Reads.Allows(body, call) ? null : MisplacedSeed(body, traversal.Reads, label)
        };
    }

    string? Follow(Body body, Traversal traversal, Call call)
    {
        var original = (call.Method.ReducedFrom ?? call.Method).OriginalDefinition;
        var owner = models.SourceOf(original.ContainingType.OriginalDefinition);
        if (!traversal.Reads.Chain.Contains(owner, SymbolEqualityComparer.Default) && !PassesSetup(call.Invocation, call.Model))
        {
            return null;
        }

        var source = original.DeclaringSyntaxReferences.Length > 0 ? original : models.SourceOf(original);
        if (source is null || !traversal.Visited.Add(source))
        {
            return null;
        }

        return HandlerBodies.Of(source)
            .Select(helper => FirstUnread(new(helper, $"'{source.Name}'", body.Step, InHelper: true), traversal))
            .FirstOrDefault(_ => _ is not null);
    }

    static bool PassesSetup(InvocationExpressionSyntax call, SemanticModel model) =>
        (call.Expression is MemberAccessExpressionSyntax access && ScenarioStartingStateCalls.CarriesSetup(model.GetTypeInfo(access.Expression).Type)) ||
        (model.GetOperation(call) is IInvocationOperation operation && ScenarioStartingStateCalls.CarriesSetup(operation.Instance?.Type)) ||
        call.ArgumentList.Arguments.Any(argument => ScenarioStartingStateCalls.CarriesSetup(model.GetTypeInfo(argument.Expression).Type));

    static string UnreadSeed(string call) => $"it gives starting state with '{call}', which Arc does not read";

    static string EarlierAction(IMethodSymbol method, string call) => method.Name == SpecificationCalls.EventsMethod
        ? $"it appends events with '{call}' before the append it is about, and Arc does not read what that append changed"
        : $"it runs a command with '{call}' before the one it is about, and Arc does not read what that command changed";

    static string MisplacedSeed(Body body, ReadableSteps reads, string call) =>
        $"{body.Place} gives starting state with '{call}', and Arc reads starting state only directly in " +
        (reads.Kind is ScenarioKind.ReadModel or ScenarioKind.Reactor ? "Establish or Because" : "Establish");

    readonly record struct Body(SyntaxNode Node, string Place, string? Step = null, bool InHelper = false);

    readonly record struct Call(InvocationExpressionSyntax Invocation, IMethodSymbol Method, SemanticModel Model);

    sealed record Traversal(ReadableSteps Reads)
    {
        public HashSet<IMethodSymbol> Visited { get; } = new(SymbolEqualityComparer.Default);
    }

    enum ScenarioKind
    {
        Command,
        Event,
        ReadModel,
        Reactor
    }

    sealed record ReadableSteps(IReadOnlyList<INamedTypeSymbol> Chain, ScenarioKind Kind)
    {
        public bool Allows(Body body, Call call) => !body.InHelper && (Kind == ScenarioKind.Reactor ? AllowsReactorStep(body, call) : AllowsStep(body, call));

        static bool AllowsReactorStep(Body body, Call call) =>
            call.Method.ContainingType.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) && body.Step is
                SpecificationMembers.EstablishMethod or SpecificationMembers.BecauseMethod;

        bool AllowsStep(Body body, Call call) => !call.Method.ContainingType.Is(WellKnownTypeNames.ReactorSourceGivenBuilder) && (body.Step switch
        {
            SpecificationMembers.EstablishMethod => true,
            SpecificationMembers.BecauseMethod => Kind == ScenarioKind.ReadModel || (Kind == ScenarioKind.Event && SpecificationCalls.IsAppendAction(call.Invocation, call.Method, call.Model)),
            _ => false
        });
    }
}
