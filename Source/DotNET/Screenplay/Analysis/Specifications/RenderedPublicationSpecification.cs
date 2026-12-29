// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Captures;
using Cratis.Arc.Screenplay.Analysis.Publications;
using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Recovers a direct delivery to a verified outbound publication, not a general reactor scenario.</summary>
/// <param name="models">Source semantic models.</param>
/// <param name="diagnostics">The diagnostic sink.</param>
internal sealed class RenderedPublicationSpecification(SemanticModels models, ScreenplayDiagnostics diagnostics)
{
    readonly PublicationReader _publications = new(models);

    /// <summary>Reads claimed publication scenarios, retaining refusals so no other reader can reinterpret them.</summary>
    /// <param name="types">The source types.</param>
    /// <param name="placement">The owning slices.</param>
    /// <param name="models">Source semantic models.</param>
    /// <param name="diagnostics">The diagnostic sink.</param>
    /// <returns>The scenarios keyed by class, with a null entry for each refusal.</returns>
    internal static IReadOnlyDictionary<INamedTypeSymbol, SpecificationModel?> Read(
        IReadOnlyList<INamedTypeSymbol> types, SpecificationPlacement placement, SemanticModels models, ScreenplayDiagnostics diagnostics)
    {
        var reader = new RenderedPublicationSpecification(models, diagnostics);
        var scenarios = new Dictionary<INamedTypeSymbol, SpecificationModel?>(SymbolEqualityComparer.Default);
        foreach (var type in types)
        {
            if (reader.Claim(type) is not { } claimed)
            {
                continue;
            }

            var scenario = reader.Read(type, claimed, placement.SliceOf(type), out var refusal);
            if (scenario is null)
            {
                var reason = refusal ?? $"it does not match the rendered single-event specification of '{claimed.Reactor.Name}'";
                diagnostics.Warning(
                    ScreenplayDiagnosticCodes.UnreadableSpecification,
                    $"The scenario '{type.Name}' was left out because {reason}",
                    type.ToDisplayString());
            }

            scenarios.Add(type, scenario);
        }

        return scenarios;
    }

    /// <summary>Qualifies a type for use in the template.</summary>
    /// <param name="type">The bound type.</param>
    /// <returns>The fully qualified type name.</returns>
    internal static string Qualified(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    static Delivery? DeliveryOf(ScenarioContext context, INamedTypeSymbol reactor, PublicationShape shape)
    {
        if (context.Declaration.Members.OfType<MethodDeclarationSyntax>().Where(method => method.Identifier.ValueText == "Because").ToList() is not
            [{ Body.Statements: [ExpressionStatementSyntax { Expression: AwaitExpressionSyntax { Expression: InvocationExpressionSyntax call } }] }] ||
            context.Model.GetSymbolInfo(call).Symbol is not IMethodSymbol { Parameters: [{ Type: INamedTypeSymbol source }, _] } handler ||
            !SymbolEqualityComparer.Default.Equals(handler.ContainingType, reactor) ||
            !shape.Handlers.Any(candidate => candidate.Name == handler.Name && candidate.SourceType == Qualified(source)) ||
            call.ArgumentList.Arguments is not [{ Expression: ObjectCreationExpressionSyntax @event },
                { Expression: WithExpressionSyntax { Initializer.Expressions: [AssignmentExpressionSyntax { Right: var eventSource }, _] } }])
        {
            return null;
        }

        return new(handler, source, @event, eventSource);
    }

    static string? NameOf(INamedTypeSymbol type)
    {
        var words = type.Name.Split('_');
        return words is ["when", _, ..] && words.Skip(1).All(word => word.Length > 0 && word.All(character => character is >= 'a' and <= 'z'))
            ? new ScreenplayNaming().ToDeclarationName(string.Join('_', words.Skip(1)))
            : null;
    }

    static bool InPublicationSlice(INamedTypeSymbol type, INamedTypeSymbol reactor, string? slice) =>
        slice == type.ContainingNamespace.ContainingNamespace.ToDisplayString() && slice == reactor.ContainingNamespace.ToDisplayString();

    static string WordsOf(string name) => string.Join('_', name.Split('_', StringSplitOptions.RemoveEmptyEntries).SelectMany(SplitWords)).ToLowerInvariant();

    static IEnumerable<string> SplitWords(string name)
    {
        var boundaries = Enumerable.Range(1, name.Length - 1).Where(index => char.IsUpper(name[index]) &&
            (!char.IsUpper(name[index - 1]) || (index + 1 < name.Length && char.IsLower(name[index + 1]))));
        return boundaries.Prepend(0).Zip(boundaries.Append(name.Length), (start, end) => name[start..end]);
    }

    static PropertyMappingModel[] Mappings(IEnumerable<RenderedPublicationValue> values) =>
        values.Select(value => new PropertyMappingModel(value.Property!, value.Literal)).ToArray();

    static string? MarkedProperty(SpecificationMarkedValues marked, INamedTypeSymbol type, IEnumerable<RenderedPublicationValue> values)
    {
        var property = type.DeclaredProperties().FirstOrDefault(candidate => marked.Protects(candidate) && values.Any(value => value.Property == candidate.Name));
        if (property is not null)
        {
            return SpecificationMarkedValues.Reason($"{type.Name}.{property.Name}");
        }

        var fixture = values.FirstOrDefault(value => marked.Protects(value.Type) ||
            value.Field?.DeclaringSyntaxReferences.Any(reference => marked.States(reference.GetSyntax().GetLocation())) == true);
        return fixture is null ? null : SpecificationMarkedValues.Reason($"{type.Name}.{fixture.Property}");
    }

    (INamedTypeSymbol Reactor, PublicationShape Shape)? Claim(INamedTypeSymbol type)
    {
        if (type is not { TypeKind: TypeKind.Class, IsAbstract: false, ContainingType: null, DeclaringSyntaxReferences.Length: 1 } ||
            type.ContainingNamespace.Name != type.Name || !type.BaseType.Is(WellKnownTypeNames.Specification) ||
            type.GetMembers("_published").OfType<IFieldSymbol>().FirstOrDefault() is null ||
            type.GetMembers("_reactor").OfType<IFieldSymbol>().FirstOrDefault() is not { IsStatic: false, Type: INamedTypeSymbol reactor } ||
            _publications.VerifiedShape(models.SourceOf(reactor)) is not { } shape)
        {
            return null;
        }

        return (reactor, shape);
    }

    SpecificationModel? Read(INamedTypeSymbol type, (INamedTypeSymbol Reactor, PublicationShape Shape) claimed, string? slice, out string? refusal)
    {
        refusal = null;
        if (!InPublicationSlice(type, claimed.Reactor, slice) || claimed.Shape.Tags.Count != 0 || NameOf(type) is not { } name ||
            ContextOf(type) is not { } context || DeliveryOf(context, claimed.Reactor, claimed.Shape) is not { } delivery)
        {
            return null;
        }

        return Recover(name, context, claimed.Shape, delivery, out refusal);
    }

    SpecificationModel? Recover(string name, ScenarioContext context, PublicationShape shape, Delivery delivery, out string? refusal)
    {
        refusal = null;
        if (context.Model.Compilation.GetTypeByMetadataName(shape.TargetType["global::".Length..]) is not { } target ||
            ReadBody(context, target, delivery) is not { } body ||
            !RenderedPublicationSpecificationSymbols.Match(context.Declaration, context.Model, delivery.Handler))
        {
            return null;
        }

        var template = RenderedPublicationSpecificationTemplate.Render(
            context.Type.Name,
            Qualified(delivery.Handler.ContainingType),
            delivery.Handler.Name,
            Qualified(delivery.Source),
            Qualified(target),
            body.EventSource.Use,
            body.Inputs.Select(value => value.Use),
            body.Fixtures,
            body.Outputs.Select(value => (value.Property!, WordsOf(value.Property!), value.Use)));
        var expected = SyntaxFactory.ParseMemberDeclaration(template)!;
        if (!QualifiedTokens.Of(context.Declaration, context.Model).SequenceEqual(QualifiedTokens.Of(expected, null), StringComparer.Ordinal))
        {
            return null;
        }

        refusal = MarkedValue(context, delivery, target, body);
        if (refusal is not null)
        {
            return null;
        }

        var action = new SpecificationStateModel(delivery.Source.Name, SpecificationStateKind.Event, Mappings(body.Inputs)) { For = body.EventSource.Literal };
        var expectedEvent = new SpecificationStateModel(target.Name, SpecificationStateKind.Event, Mappings(body.Outputs));
        return new(name, [], action, [expectedEvent], [])
        {
            Publication = shape.TypeName,
            PublicationTarget = SourceOrigin.Of(models.SourceOf(delivery.Handler.ContainingType)),
            DeclaredAt = SourceOrigin.Of(context.Type)
        };
    }

    string? MarkedValue(ScenarioContext context, Delivery delivery, INamedTypeSymbol target, ScenarioBody body)
    {
        var marked = new SpecificationMarkedValues(models);
        if (!marked.LeavesOut)
        {
            return null;
        }

        var sourceType = body.EventSource.Type;
        return marked.Refusal(sourceType.Name, delivery.EventSource, context.Model, sourceType) ??
            MarkedProperty(marked, delivery.Source, body.Inputs) ??
            MarkedProperty(marked, target, body.Outputs);
    }

    ScenarioContext? ContextOf(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences[0].GetSyntax() is ClassDeclarationSyntax declaration &&
        models.For(declaration.SyntaxTree) is { } model &&
        !model.GetDiagnostics(declaration.Span).Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            ? new(type, declaration, model)
            : null;

    ScenarioBody? ReadBody(ScenarioContext context, INamedTypeSymbol target, Delivery delivery)
    {
        var values = new RenderedPublicationSpecificationValues(context.Type, context.Model, models, diagnostics);
        var inputs = values.Inputs(delivery.Event, delivery.Source);
        var eventSource = values.EventSource(delivery.EventSource);
        var outputs = values.Expectations(context.Declaration, target);
        return inputs is not null && eventSource is not null && outputs is not null &&
            values.Fixtures([.. inputs, eventSource, .. outputs]) is { } fixtures
            ? new(inputs, eventSource, outputs, fixtures)
            : null;
    }

    sealed record ScenarioContext(INamedTypeSymbol Type, ClassDeclarationSyntax Declaration, SemanticModel Model);
    sealed record Delivery(IMethodSymbol Handler, INamedTypeSymbol Source, ObjectCreationExpressionSyntax Event, ExpressionSyntax EventSource);
    sealed record ScenarioBody(IReadOnlyList<RenderedPublicationValue> Inputs, RenderedPublicationValue EventSource,
        IReadOnlyList<RenderedPublicationValue> Outputs, IReadOnlyList<string> Fixtures);
}
