// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>
/// Reads a complete set of result assertions without inferring an expectation from the names of facts.
/// </summary>
internal static class RenderedQueryAssertions
{
    const string Equality = "Cratis.Specifications.ShouldEqualityExtensions";
    const string Collection = "Cratis.Specifications.ShouldCollectionExtensions";
    const string EnumerableType = "System.Linq.Enumerable";

    static readonly (Check Kind, ExpressionSyntax Text)[] _expressions =
    [
        (Check.Authorized, Parse("_result.IsAuthorized.ShouldBeTrue()")),
        (Check.NoExceptions, Parse("_result.HasExceptions.ShouldBeFalse()")),
        (Check.Valid, Parse("_result.IsValid.ShouldBeTrue()")),
        (Check.Invalid, Parse("_result.IsValid.ShouldBeFalse()")),
        (Check.NoData, Parse("_result.Data.ShouldBeNull()")),
        (Check.NoRows, Parse("(_result.Data is IEnumerable<object> rows && !Enumerable.Any(rows)).ShouldBeTrue()")),
        (Check.ValidationFailures, Parse("_result.ValidationResults.ShouldNotBeEmpty()"))
    ];

    static readonly ExpressionSyntax _firstError = Parse("Enumerable.First(_result.ValidationResults).Message.ShouldEqual");

    enum Check
    {
        Other = 0,
        Authorized = 1,
        NoExceptions = 2,
        Valid = 3,
        Invalid = 4,
        NoData = 5,
        NoRows = 6,
        ValidationFailures = 7,
        FirstError = 8
    }

    /// <summary>Reads the exact outcome defined by the scenario's facts.</summary>
    /// <param name="assertions">All of the scenario's asserted facts.</param>
    /// <param name="model">The model resolving the assertions.</param>
    /// <param name="collection">Whether the query returns rows rather than one instance.</param>
    /// <returns>The expected outcome, or null if the facts are not an exact supported set.</returns>
    internal static SpecificationQueryOutcome? Read(IMethodSymbol[] assertions, SemanticModel model, bool collection)
    {
        var found = new HashSet<Check>();
        string? message = null;
        foreach (var fact in assertions)
        {
            if (ExpressionOf(fact) is not { } expression || !RenderedQueryScenario.CallsOnly(expression, model, Equality, Collection, EnumerableType))
            {
                return null;
            }

            var kind = Match(expression, out var stated);
            if (kind == Check.Other || !found.Add(kind))
            {
                return null;
            }

            message ??= stated;
        }

        return Classify(found, collection, message);
    }

    static SpecificationQueryOutcome? Classify(HashSet<Check> found, bool collection, string? message)
    {
        if (found.SetEquals([Check.Authorized, Check.NoExceptions, Check.Valid, collection ? Check.NoRows : Check.NoData]))
        {
            return new SpecificationQueryOutcome.NoResult();
        }

        return found.SetEquals([Check.Authorized, Check.NoExceptions, Check.Invalid, Check.NoData, Check.ValidationFailures]) ||
               found.SetEquals([Check.Authorized, Check.NoExceptions, Check.Invalid, Check.NoData, Check.ValidationFailures, Check.FirstError])
            ? new SpecificationQueryOutcome.Error(message)
            : null;
    }

    static bool IsPlainFact(IMethodSymbol method) =>
        method is { IsStatic: false, ReturnsVoid: true, Arity: 0, Parameters.Length: 0 } &&
        method.GetAttributes() is [var attribute] && attribute.AttributeClass.Is(WellKnownTypeNames.FactAttribute);

    static ExpressionSyntax? ExpressionOf(IMethodSymbol fact) =>
        IsPlainFact(fact) &&
        fact.DeclaringSyntaxReferences is [var reference] && reference.GetSyntax() is MethodDeclarationSyntax
        {
            AttributeLists: [{ Attributes: [{ ArgumentList: null }] }],
            ExpressionBody.Expression: var expression
        }
            ? expression
            : null;

    static Check Match(ExpressionSyntax expression, out string? message)
    {
        message = null;
        foreach (var (kind, text) in _expressions)
        {
            if (SyntaxFactory.AreEquivalent(expression, text))
            {
                return kind;
            }
        }

        if (expression is InvocationExpressionSyntax
            {
                Expression: var receiver,
                ArgumentList.Arguments: [{ NameColon: null, Expression: LiteralExpressionSyntax literal }]
            } && literal.IsKind(SyntaxKind.StringLiteralExpression) &&
            SyntaxFactory.AreEquivalent(receiver, _firstError))
        {
            message = literal.Token.ValueText;
            return Check.FirstError;
        }

        return Check.Other;
    }

    static ExpressionSyntax Parse(string text) => SyntaxFactory.ParseExpression(text);
}
