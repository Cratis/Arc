// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Commands;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

#pragma warning disable MA0127 // String constants in syntax patterns are matched ordinally.

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Recovers the outcome only after the complete rendered command fixture and its facts are proved.</summary>
/// <param name="model">The model binding the fixture.</param>
/// <param name="scenario">The exact scenario field.</param>
/// <param name="command">The command named by that field.</param>
/// <param name="models">The models binding declarations outside the fixture.</param>
internal sealed partial class StageAppendScenario(SemanticModel model, IFieldSymbol scenario, INamedTypeSymbol command, SemanticModels models)
{
    const string Equality = "Cratis.Specifications.ShouldEqualityExtensions";
    const string Chronicle = "Cratis.Arc.Chronicle.Testing.Commands.CommandScenarioChronicleExtensions";
    const string AppendAssertion = "Cratis.Arc.Chronicle.Testing.Commands.CommandScenarioChronicleAssertionExtensions";

    readonly INamedTypeSymbol _fixture = scenario.ContainingType;
    readonly MappingSourceReader _literals = new(new ScreenplayDiagnostics());
    readonly Dictionary<ExpressionSyntax, LiteralSource> _arguments = [];
    readonly Dictionary<string, LiteralSource> _inputs = new(StringComparer.Ordinal);
    string? _identifier;

    /// <summary>Reads supported complete append expectations without merging partial proofs.</summary>
    /// <param name="declaration">The rendered fixture class.</param>
    /// <returns>The exact append outcome or null to preserve legacy analysis.</returns>
    internal StageAppendOutcome? Read(TypeDeclarationSyntax declaration)
    {
        if (!IsFixture(declaration) || ReadAction(declaration) is not { } action || ReadFacts(declaration, action.Result) is not { } facts ||
            ReadInputs(action.Command) is not { } source)
        {
            return null;
        }

        var events = ReadSplit(facts, source) ?? ReadIndexed(facts, source);
        return events is null ? null : new(_arguments, events);
    }

    static bool IsTrue(ExpressionSyntax? expression) => expression?.IsKind(SyntaxKind.TrueLiteralExpression) == true;

    static ExpressionSyntax? Receiver(InvocationExpressionSyntax call) => (call.Expression as MemberAccessExpressionSyntax)?.Expression;

    static bool IsScenarioInitializer(IFieldSymbol symbol, ExpressionSyntax initializer) =>
        symbol is { IsStatic: false, IsReadOnly: true } && initializer is ImplicitObjectCreationExpressionSyntax
            { ArgumentList.Arguments.Count: 0, Initializer: null };

    static bool IsResultInitializer(ExpressionSyntax initializer) => initializer is PostfixUnaryExpressionSyntax
        { Operand.RawKind: (int)SyntaxKind.NullLiteralExpression, RawKind: (int)SyntaxKind.SuppressNullableWarningExpression };

    static LiteralSource? StringLiteral(ExpressionSyntax expression) =>
        expression is LiteralExpressionSyntax { Token.Value: string text } literal && literal.IsKind(SyntaxKind.StringLiteralExpression) ? new(text) : null;

    bool IsFixture(TypeDeclarationSyntax declaration) => declaration is ClassDeclarationSyntax &&
        _fixture.BaseType.Is("Cratis.Specifications.Specification") &&
        _fixture.Interfaces is [var disposable] && disposable.Is("System.IDisposable");

    (ObjectCreationExpressionSyntax Command, IFieldSymbol Result)? ReadAction(TypeDeclarationSyntax declaration)
    {
        var steps = declaration.Members.OfType<MethodDeclarationSyntax>().Where(method => method.Identifier.ValueText == "Because").ToList();
        if (steps is not [{ ExpressionBody.Expression: AssignmentExpressionSyntax assignment }] ||
            !assignment.IsKind(SyntaxKind.SimpleAssignmentExpression) ||
            assignment.Left is not IdentifierNameSyntax result || model.GetSymbolInfo(result).Symbol is not IFieldSymbol { IsStatic: false } resultField)
        {
            return null;
        }
        return ReadExecute(assignment.Right) is { } creation ? (creation, resultField) : null;
    }

    ObjectCreationExpressionSyntax? ReadExecute(ExpressionSyntax expression) =>
        expression is AwaitExpressionSyntax { Expression: InvocationExpressionSyntax execute } &&
        CallIs(execute, "Execute", WellKnownTypeNames.CommandScenario) && Receiver(execute) is { } receiver && IsScenario(receiver) &&
        execute.ArgumentList.Arguments is [{ NameColon: null, Expression: ObjectCreationExpressionSyntax { Initializer: null } creation }] &&
        SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(creation).Type, command) ? creation : null;

    List<InvocationExpressionSyntax>? ReadFacts(TypeDeclarationSyntax declaration, IFieldSymbol result)
    {
        var facts = new List<InvocationExpressionSyntax>();
        var success = 0;
        var dispose = 0;
        foreach (var member in declaration.Members)
        {
            switch (member)
            {
                case FieldDeclarationSyntax { AttributeLists.Count: 0, Declaration.Variables: [var field] } when IsFixtureField(field, result):
                case MethodDeclarationSyntax { Identifier.ValueText: "Because", AttributeLists.Count: 0, ParameterList.Parameters.Count: 0 }:
                    break;
                case MethodDeclarationSyntax { Identifier.ValueText: "Dispose", AttributeLists.Count: 0, ParameterList.Parameters.Count: 0,
                    ExpressionBody.Expression: InvocationExpressionSyntax call } when IsDisposal(call):
                    dispose++;
                    break;
                case MethodDeclarationSyntax fact when ReadFact(fact) is { } call:
                    if (IsSuccess(call, result))
                    {
                        success++;
                    }
                    else
                    {
                        facts.Add(call);
                    }
                    break;
                default:
                    return null;
            }
        }

        return success == 1 && dispose == 1 ? facts : null;
    }

    bool IsSuccess(InvocationExpressionSyntax call, IFieldSymbol result) =>
        CallIs(call, "ShouldBeSuccessful", "Cratis.Arc.Testing.Commands.CommandResultShouldExtensions") &&
        call.ArgumentList.Arguments.Count == 0 && Receiver(call) is { } receiver && SameSymbol(receiver, result);

    bool IsDisposal(InvocationExpressionSyntax call) => Receiver(call) is { } receiver && IsScenario(receiver) &&
        call.ArgumentList.Arguments.Count == 0 && (CallIs(call, "Dispose", WellKnownTypeNames.CommandScenario) || CallIs(call, "Dispose", AppendAssertion));

    bool IsFixtureField(VariableDeclaratorSyntax field, IFieldSymbol result)
    {
        if (model.GetDeclaredSymbol(field) is not IFieldSymbol symbol || field.Initializer?.Value is not { } initializer)
        {
            return false;
        }
        return SymbolEqualityComparer.Default.Equals(symbol, scenario) ? IsScenarioInitializer(symbol, initializer) :
            SymbolEqualityComparer.Default.Equals(symbol, result) ? IsResultInitializer(initializer) : IsStaticFixture(symbol, initializer);
    }

    bool IsStaticFixture(IFieldSymbol symbol, ExpressionSyntax initializer) =>
        symbol is { IsStatic: true, IsReadOnly: true } && FixtureLiteral(initializer, symbol.Type) is not null;

    InvocationExpressionSyntax? ReadFact(MethodDeclarationSyntax method)
    {
        if (method.ParameterList.Parameters.Count != 0 || method.ExpressionBody is not { } body || !IsFactAttribute(method))
        {
            return null;
        }

        return body.Expression switch
        {
            InvocationExpressionSyntax call => call,
            AwaitExpressionSyntax { Expression: InvocationExpressionSyntax call } when CallIs(call, "ShouldHaveAppendedEvent", AppendAssertion) => call,
            _ => null
        };
    }

    bool IsFactAttribute(MethodDeclarationSyntax method) =>
        method.AttributeLists is [{ Attributes: [{ ArgumentList: null } attribute] }] &&
        model.GetSymbolInfo(attribute).Symbol is IMethodSymbol constructor && constructor.ContainingType.Is(WellKnownTypeNames.FactAttribute);

    string? ReadInputs(ObjectCreationExpressionSyntax creation)
    {
        if (model.GetSymbolInfo(creation).Symbol is not IMethodSymbol constructor || creation.ArgumentList is not { } arguments ||
            arguments.Arguments.Count != constructor.Parameters.Length || !PlainCommand(constructor))
        {
            return null;
        }

        if (!ReadArguments(arguments, constructor))
        {
            return null;
        }

        var stated = SpecificationValues.Stated(creation, constructor).ToList();
        foreach (var (name, expression) in stated)
        {
            _inputs.Add(name, _arguments[expression]);
        }
        _identifier = new CommandIdentifierReader(models, new ScreenplayDiagnostics()).Read(command, command.Name);
        return stated.SingleOrDefault(value => value.Name == _identifier) is
            { Expression: IdentifierNameSyntax { Identifier.ValueText: "_id" } id } && _arguments[id].Value is string { Length: > 0 } source ? source : null;
    }

    bool ReadArguments(ArgumentListSyntax arguments, IMethodSymbol constructor)
    {
        foreach (var (argument, parameter) in arguments.Arguments.Zip(constructor.Parameters))
        {
            if (argument.NameColon is not null || FixtureLiteral(argument.Expression, parameter.Type) is not { } value)
            {
                return false;
            }
            _arguments.Add(argument.Expression, value);
        }
        return true;
    }

    bool PlainCommand(IMethodSymbol constructor) => command.BaseType?.SpecialType == SpecialType.System_Object &&
        constructor.DeclaringSyntaxReferences is [var reference] &&
        reference.GetSyntax() is RecordDeclarationSyntax { ParameterList: not null, BaseList.Types: [var provider] } declaration &&
        models.For(provider.SyntaxTree)?.GetTypeInfo(provider.Type).Type.Is(WellKnownTypeNames.CanProvideEventSourceId) == true &&
        declaration.Members is [MethodDeclarationSyntax { Identifier.ValueText: "GetEventSourceId" }, MethodDeclarationSyntax { Identifier.ValueText: "Handle" }];

    LiteralSource? FixtureLiteral(ExpressionSyntax use, ITypeSymbol expected)
    {
        var expression = use is IdentifierNameSyntax identifier ? ReadStaticInitializer(identifier, expected) : use;
        if (expression is null)
        {
            return null;
        }
        return expected.SpecialType == SpecialType.System_String ? StringLiteral(expression) : ReadNonTextLiteral(expression, expected);
    }

    ExpressionSyntax? ReadStaticInitializer(IdentifierNameSyntax use, ITypeSymbol expected) =>
        model.GetSymbolInfo(use).Symbol is IFieldSymbol { IsStatic: true } field &&
        SymbolEqualityComparer.Default.Equals(field.Type, expected) &&
        RenderedFieldInitializer.Read(field, _fixture, model.Compilation) is { } initializer && initializer.SyntaxTree == use.SyntaxTree ? initializer : null;

    LiteralSource? ReadNonTextLiteral(ExpressionSyntax expression, ITypeSymbol expected)
    {
        if (expected is INamedTypeSymbol concept && concept.FindBase(WellKnownTypeNames.ConceptAs) is { TypeArguments: [var backing] } &&
            backing.SpecialType == SpecialType.System_Int64 && MappingSourceReader.ConceptValueOf(expression, model, concept, concept, backing, backing) is { } number)
        {
            return new RenderedNumericValues(_fixture, model).Read(number, backing);
        }

        return expected.Is("System.Guid") ? _literals.ReadQueryLiteral(expression, model, expected, expected) : null;
    }

    bool IsScenario(ExpressionSyntax expression) => expression is IdentifierNameSyntax && SameSymbol(expression, scenario);

    bool SameSymbol(ExpressionSyntax expression, ISymbol symbol) => SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(expression).Symbol, symbol);

    bool CallIs(InvocationExpressionSyntax call, string name, string owner) => model.GetSymbolInfo(call).Symbol is IMethodSymbol method &&
        method.Name == name && (method.ReducedFrom ?? method).ContainingType.OriginalDefinition.Is(owner);
}
