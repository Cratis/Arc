// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Detects a concurrency scope a handler states in code.
/// </summary>
/// <remarks>
/// An arbitrary expression cannot be evaluated, so any scope value or scoped envelope counts. The list shape Stage
/// renders for generated identifiers is proven separately and is not counted.
/// </remarks>
internal static class CodeConcurrencyScope
{
    const string Scope = "Cratis.Chronicle.EventSequences.Concurrency.ConcurrencyScope";

    /// <summary>
    /// Reports a scope stated in code, which the model does not carry.
    /// </summary>
    /// <param name="diagnostics">The diagnostic sink.</param>
    /// <param name="location">The command's diagnostic location.</param>
    internal static void Report(ScreenplayDiagnostics diagnostics, string location) => diagnostics.Warning(
        ScreenplayDiagnosticCodes.EventSourceNotRepresentable,
        "The command states an explicit concurrency scope in code, which was left out; the executable model has no concurrency syntax (PLAY0271), so the default check applies and may cover fewer events than the source. Protect the decision with protected command reads or a constraint, or keep the scope in code",
        location);

    /// <summary>
    /// Determines whether any of the handlers states a concurrency scope.
    /// </summary>
    /// <param name="handlers">The handler methods.</param>
    /// <param name="models">The semantic models.</param>
    /// <returns>True when a handler body holds an explicit scope.</returns>
    internal static bool IsStated(IEnumerable<IMethodSymbol> handlers, SemanticModels models) =>
        handlers.SelectMany(HandlerBodies.Of).Any(body => models.For(body.SyntaxTree) is { } model &&
            ReturnedEventList.Read(body, model) is null &&
            body.DescendantNodesAndSelf().OfType<ExpressionSyntax>().Any(expression => IsScope(expression, model)));

    static bool IsScope(ExpressionSyntax expression, SemanticModel model)
    {
        if (expression is not (BaseObjectCreationExpressionSyntax or InvocationExpressionSyntax or AwaitExpressionSyntax or IdentifierNameSyntax))
        {
            return false;
        }

        // A type name binds to the type too, and reading the sentinel for "no scope" states none.
        var symbol = model.GetSymbolInfo(expression).Symbol;
        if (symbol is ITypeSymbol || (symbol is IFieldSymbol field && string.Equals(field.Name, "NotSet", StringComparison.Ordinal)))
        {
            return false;
        }

        var type = model.GetTypeInfo(expression).Type;

        return type.Is(Scope) || type.Is(ReturnedEventList.ConcurrencyEvents);
    }
}
