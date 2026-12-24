// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Reads the two halves of a Stage keyed removal specification. Neither half can stand in for the whole.
/// </summary>
internal static class RenderedReadModelAbsence
{
    const string Projected = "_is_projected";
    const string Companion = Projected + "_without_";
    const string AppendSource = "when-append";
    const string GivenBuilder = "Cratis.Chronicle.Testing.ReadModels.ReadModelScenarioGivenBuilder`1";
    const string EqualityExtensions = "Cratis.Specifications.ShouldEqualityExtensions";

    /// <summary>
    /// Claims rendered pairs in the same slice, withholding both classes if either cannot be read exactly.
    /// </summary>
    /// <param name="types">The source types in the compilation.</param>
    /// <param name="placement">The slices under which specifications can be recovered.</param>
    /// <param name="models">The semantic models supplying exact source symbols.</param>
    /// <param name="reader">The reader identifying supported specification fixtures.</param>
    /// <param name="diagnostics">The destination for refusals.</param>
    /// <returns>The handled types, with the merged specification at its primary fixture only.</returns>
    internal static IReadOnlyDictionary<INamedTypeSymbol, SpecificationModel?> Read(
        IEnumerable<INamedTypeSymbol> types,
        SpecificationPlacement placement,
        SemanticModels models,
        SpecificationReader reader,
        ScreenplayDiagnostics diagnostics)
    {
        var results = new Dictionary<INamedTypeSymbol, SpecificationModel?>(SymbolEqualityComparer.Default);
        var candidates = types.Where(type => Identity(type) is not null && reader.IsSpecification(type) &&
            SpecificationMembers.ReadModelOf(type) is not null);
        foreach (var group in candidates.GroupBy(type => Identity(type)!.Value).Where(group => group.Any(IsCompanion)))
        {
            var present = group.Where(type => !IsCompanion(type)).ToArray();
            var absent = group.Where(IsCompanion).ToArray();
            string? refusal = null;
            var specification = present is [var positive] && absent is [var negative] && group.All(type => placement.SliceOf(type) == group.Key.Slice)
                ? ReadPair(group.Key, positive, negative, models, out refusal)
                : null;
            foreach (var type in group)
            {
                results.Add(type, IsCompanion(type) ? null : specification);
            }

            if (specification is null)
            {
                var reason = refusal ?? "its rendered read-model removal companions do not prove one exact setup, append and keyed outcome";
                diagnostics.Warning(
                    ScreenplayDiagnosticCodes.UnreadableSpecification,
                    $"The scenario '{group.Key.Name}' was left out because {reason}",
                    absent[0].ToDisplayString());
            }
        }

        return results;
    }

    static bool IsCompanion(INamedTypeSymbol type) => type.Name.Contains(Companion, StringComparison.Ordinal);

    static (string Slice, string Name)? Identity(INamedTypeSymbol type)
    {
        var name = type.Name;
        var space = type.ContainingNamespace;
        if (type.ContainingType is not null || space.Name != name || !name.StartsWith("when_", StringComparison.Ordinal))
        {
            return null;
        }

        var end = name.IndexOf(Companion, StringComparison.Ordinal);
        if (end < 0)
        {
            end = name.EndsWith(Projected, StringComparison.Ordinal) ? name.Length - Projected.Length : -1;
        }

        return end > "when_".Length ? (space.ContainingNamespace.ToDisplayString(), name["when_".Length..end]) : null;
    }

    static SpecificationModel? ReadPair((string Slice, string Name) identity, INamedTypeSymbol positive, INamedTypeSymbol negative, SemanticModels models, out string? refusal)
    {
        refusal = null;
        var (readModel, key) = SharedReadModel(identity.Slice, positive, negative);
        if (readModel is null || key is null ||
            ReadFixture(positive, readModel, key, models) is not { } present || ReadFixture(negative, readModel, key, models) is not { } absent)
        {
            return null;
        }

        if (!SameSetup(present, absent) || Present(present, key) is not { } remaining || Absent(absent) is not { } removed ||
            !ExpectedKeys(present.Seeds, remaining, removed))
        {
            return null;
        }

        var marked = new SpecificationMarkedValues(models);
        if (marked.LeavesOut && marked.Protects(key))
        {
            refusal = SpecificationMarkedValues.Reason($"{readModel.Name}.{key.Name}");
            return null;
        }

        if (marked.LeavesOut && present.Event.DeclaredProperties().FirstOrDefault() is { } property && marked.Protects(property))
        {
            refusal = SpecificationMarkedValues.Reason($"{present.Event.Name}.{property.Name}");
            return null;
        }

        var given = present.Seeds.Select(seed => ReadModel(readModel, key, seed)).ToArray();
        var append = new SpecificationStateModel(present.Event.Name, SpecificationStateKind.Event, [present.Append]);
        var absence = new SpecificationStateModel(readModel.Name, SpecificationStateKind.AbsentReadModel, []) { For = new(removed) };
        return new(identity.Name, given, append, [absence, ReadModel(readModel, key, remaining)], []);
    }

    static (INamedTypeSymbol? ReadModel, IPropertySymbol? Key) SharedReadModel(string slice, INamedTypeSymbol positive, INamedTypeSymbol negative) =>
        SpecificationMembers.ReadModelOf(positive) is INamedTypeSymbol readModel && Same(readModel, SpecificationMembers.ReadModelOf(negative)) &&
        readModel.ContainingNamespace.ToDisplayString() == slice && readModel.DeclaredProperties().ToArray() is [var key] &&
        MemberAttributes.Has(key, Projections.ModelBoundNames.Key)
            ? (readModel, key)
            : default;

    static bool SameSetup(Fixture present, Fixture absent) =>
        present.Body.Setup.IsEquivalentTo(absent.Body.Setup) && present.Seeds.SequenceEqual(absent.Seeds) &&
        Same(present.Event, absent.Event) && present.Append == absent.Append;

    static bool ExpectedKeys(IReadOnlyList<string> seeds, string remaining, string removed) =>
        remaining != removed && seeds.Contains(remaining, StringComparer.Ordinal) && seeds.Contains(removed, StringComparer.Ordinal);

    static SpecificationStateModel ReadModel(INamedTypeSymbol readModel, IPropertySymbol key, string value) =>
        new(readModel.Name, SpecificationStateKind.ReadModel, [new(key.Name, new LiteralSource(value))]);

    static Fixture? ReadFixture(INamedTypeSymbol type, INamedTypeSymbol readModel, IPropertySymbol key, SemanticModels models)
    {
        if (type.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()).ToArray() is not [ClassDeclarationSyntax declaration] ||
            models.For(declaration.SyntaxTree) is not { } model || !IsRendererClass(type, declaration))
        {
            return null;
        }

        var (setup, fact, dispose) = Methods(declaration, model);
        if (setup is null || fact is null || dispose is null || ScenarioField(declaration, model) is not { } scenario ||
            !DisposesScenario(dispose, scenario, model))
        {
            return null;
        }

        var fields = new Dictionary<IFieldSymbol, string>(SymbolEqualityComparer.Default);
        foreach (var field in declaration.Members.OfType<FieldDeclarationSyntax>().SelectMany(field => field.Declaration.Variables).Skip(1))
        {
            if (model.GetDeclaredSymbol(field) is not IFieldSymbol { IsStatic: true } symbol || FieldText(symbol, type, model.Compilation) is not { } text)
            {
                return null;
            }

            fields.Add(symbol, text);
        }

        return ReadSetup(new(scenario, model, setup, fact, fields), readModel, key);
    }

    static bool IsRendererClass(INamedTypeSymbol type, ClassDeclarationSyntax declaration) =>
        declaration is { AttributeLists.Count: 0, ParameterList: null } && type.BaseType.Is(WellKnownTypeNames.Specification) &&
        declaration.Members.All(member => member is FieldDeclarationSyntax or MethodDeclarationSyntax);

    static (BlockSyntax? Setup, InvocationExpressionSyntax? Fact, InvocationExpressionSyntax? Dispose) Methods(ClassDeclarationSyntax declaration, SemanticModel model) =>
        declaration.Members.OfType<MethodDeclarationSyntax>().ToArray() is
            [{ Identifier.ValueText: "Establish", Body: { } setup, AttributeLists.Count: 0 } establish,
             { ExpressionBody.Expression: InvocationExpressionSyntax fact } assertion,
             { Identifier.ValueText: "Dispose", ExpressionBody.Expression: InvocationExpressionSyntax dispose, AttributeLists.Count: 0 }] &&
        model.GetDeclaredSymbol(establish) is { IsStatic: false, IsAsync: true, Parameters.Length: 0 } && IsFact(assertion, model)
            ? (setup, fact, dispose)
            : default;

    static bool IsFact(MethodDeclarationSyntax assertion, SemanticModel model) =>
        model.GetDeclaredSymbol(assertion) is { Parameters.Length: 0, ReturnsVoid: true, IsStatic: false } method &&
        method.GetAttributes() is [var attribute] && attribute.AttributeClass.Is(WellKnownTypeNames.FactAttribute) &&
        attribute.ApplicationSyntaxReference?.GetSyntax() is AttributeSyntax { ArgumentList: null or { Arguments.Count: 0 } };

    static IFieldSymbol? ScenarioField(ClassDeclarationSyntax declaration, SemanticModel model) =>
        declaration.Members.OfType<FieldDeclarationSyntax>().SelectMany(field => field.Declaration.Variables).FirstOrDefault() is
            { Initializer.Value: ImplicitObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: 0, Initializer: null } } variable &&
        model.GetDeclaredSymbol(variable) is IFieldSymbol { IsStatic: false, IsReadOnly: true } scenario && scenario.Type.Is(WellKnownTypeNames.ReadModelScenario)
            ? scenario
            : null;

    static bool DisposesScenario(InvocationExpressionSyntax dispose, IFieldSymbol scenario, SemanticModel model) =>
        Receiver(dispose, model, "Dispose", WellKnownTypeNames.ReadModelScenario, 0) is { } receiver && Same(scenario, model.GetSymbolInfo(receiver).Symbol);

    static Fixture? ReadSetup(FixtureBody body, INamedTypeSymbol readModel, IPropertySymbol key)
    {
        var statements = body.Setup.Statements;
        if (statements.Count < 3 || ReadAppend(statements[^1], body) is not ({ } eventType, { } append))
        {
            return null;
        }

        var seeds = new List<string>();
        foreach (var statement in statements.Take(statements.Count - 1))
        {
            if (ReadSeed(statement, body, readModel, key) is not { } id || id == AppendSource || seeds.Contains(id, StringComparer.Ordinal))
            {
                return null;
            }

            seeds.Add(id);
        }

        return new(body, seeds, eventType, append);
    }

    static (INamedTypeSymbol? EventType, PropertyMappingModel? Append) ReadAppend(StatementSyntax statement, FixtureBody body) =>
        Statement(statement, body, "Events") is ({ } marker, { } creation) && TextLiteral(marker) == AppendSource &&
        body.Model.GetTypeInfo(creation).Type is INamedTypeSymbol eventType && eventType.HasAttribute(WellKnownTypeNames.EventTypeAttribute) &&
        eventType.DeclaredProperties().ToArray() is [var property] && ConstructedValue(creation, property, body) is { } value
            ? (eventType, new(property.Name, new LiteralSource(value)))
            : default;

    static string? ReadSeed(StatementSyntax statement, FixtureBody body, INamedTypeSymbol readModel, IPropertySymbol key) =>
        Statement(statement, body, "ReadModel") is ({ } source, { } creation) && Same(readModel, body.Model.GetTypeInfo(creation).Type) &&
        ReadText(source, body) is { } id && id == ConstructedValue(creation, key, body)
            ? id
            : null;

    static (ExpressionSyntax? Source, ObjectCreationExpressionSyntax? Creation) Statement(StatementSyntax statement, FixtureBody body, string action)
    {
        var model = body.Model;
        return statement is ExpressionStatementSyntax { Expression: AwaitExpressionSyntax { Expression: InvocationExpressionSyntax call } } &&
            Receiver(call, model, action, WellKnownTypeNames.ReadModelSourceGivenBuilder, 1) is InvocationExpressionSyntax forSource &&
            Receiver(forSource, model, "ForEventSource", GivenBuilder, 1) is MemberAccessExpressionSyntax given &&
            IsMember(given, model, "Given", WellKnownTypeNames.ReadModelScenario) && Same(body.Scenario, model.GetSymbolInfo(given.Expression).Symbol)
            ? (forSource.ArgumentList.Arguments[0].Expression, call.ArgumentList.Arguments[0].Expression as ObjectCreationExpressionSyntax)
            : default;
    }

    static string? ConstructedValue(ObjectCreationExpressionSyntax creation, IPropertySymbol property, FixtureBody body) =>
        creation is { Initializer: null, ArgumentList.Arguments: [var argument] } &&
        property.Type.SpecialType == SpecialType.System_String &&
        property.DeclaringSyntaxReferences.Select(reference => reference.GetSyntax()).ToArray() is [ParameterSyntax parameter] &&
        body.Model.GetSymbolInfo(creation).Symbol is IMethodSymbol { Parameters: [var assigned] } &&
        assigned.DeclaringSyntaxReferences.Any(reference => reference.SyntaxTree == parameter.SyntaxTree && reference.Span == parameter.Span)
        ? ReadText(argument.Expression, body)
        : null;

    static string? Present(Fixture fixture, IPropertySymbol key)
    {
        var (scenario, model, _, fact, _) = fixture.Body;
        return Receiver(fact, model, "ShouldEqual", EqualityExtensions, 1) is MemberAccessExpressionSyntax member &&
            Same(key, model.GetSymbolInfo(member).Symbol) &&
            member.Expression is PostfixUnaryExpressionSyntax { Operand: InvocationExpressionSyntax lookup } suppression &&
            suppression.IsKind(SyntaxKind.SuppressNullableWarningExpression) &&
            Receiver(lookup, model, "InstanceForEventSourceId", WellKnownTypeNames.ReadModelScenario, 1) is { } receiver &&
            Same(scenario, model.GetSymbolInfo(receiver).Symbol) &&
            ReadText(lookup.ArgumentList.Arguments[0].Expression, fixture.Body) is { } id &&
            id == ReadText(fact.ArgumentList.Arguments[0].Expression, fixture.Body)
            ? id
            : null;
    }

    static string? Absent(Fixture fixture)
    {
        var body = fixture.Body;
        return Receiver(body.Fact, body.Model, "ShouldBeFalse", EqualityExtensions, 0) is InvocationExpressionSyntax contains &&
            Receiver(contains, body.Model, "ContainsKey", "System.Collections.Generic.IReadOnlyDictionary`2", 1) is MemberAccessExpressionSyntax instances &&
            IsMember(instances, body.Model, "Instances", WellKnownTypeNames.ReadModelScenario) &&
            Same(body.Scenario, body.Model.GetSymbolInfo(instances.Expression).Symbol)
            ? ReadText(contains.ArgumentList.Arguments[0].Expression, body)
            : null;
    }

    static ExpressionSyntax? Receiver(InvocationExpressionSyntax call, SemanticModel model, string name, string owner, int arguments) =>
        call.ArgumentList.Arguments.Count == arguments && call.Expression is MemberAccessExpressionSyntax access &&
        model.GetSymbolInfo(call).Symbol is IMethodSymbol method && method.Name == name && (method.ReducedFrom ?? method).ContainingType.Is(owner)
            ? access.Expression
            : null;

    static bool IsMember(MemberAccessExpressionSyntax access, SemanticModel model, string name, string owner) =>
        model.GetSymbolInfo(access).Symbol is IPropertySymbol property && property.Name == name && property.ContainingType.Is(owner);

    static string? ReadText(ExpressionSyntax expression, FixtureBody body) => TextLiteral(expression) ??
        (expression is IdentifierNameSyntax && body.Model.GetSymbolInfo(expression).Symbol is IFieldSymbol field
            ? body.Fields.GetValueOrDefault(field)
            : null);

    static string? FieldText(IFieldSymbol field, INamedTypeSymbol type, Compilation compilation) =>
        field.Type.SpecialType == SpecialType.System_String ? TextLiteral(RenderedFieldInitializer.Read(field, type, compilation)) : null;

    static string? TextLiteral(ExpressionSyntax? expression) =>
        expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression) ? literal.Token.ValueText : null;

    static bool Same(ISymbol? left, ISymbol? right) => SymbolEqualityComparer.Default.Equals(left, right);

    sealed record FixtureBody(
        IFieldSymbol Scenario,
        SemanticModel Model,
        BlockSyntax Setup,
        InvocationExpressionSyntax Fact,
        IReadOnlyDictionary<IFieldSymbol, string> Fields);

    sealed record Fixture(FixtureBody Body, IReadOnlyList<string> Seeds, INamedTypeSymbol Event, PropertyMappingModel Append);
}
