// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Reactors;

/// <summary>
/// Reads the locals Stage lowers a reaction's property reads to: <c>var Name = @event.Name;</c> bound once and never changed.
/// </summary>
/// <remarks>
/// Only this exact shape is a pass-through: a single declarator with an initializer that reads a property of the triggering
/// event parameter, no other write to the local, and no way to change it through a reference. Anything else is code.
/// </remarks>
internal static class ReactionLocalAliases
{
    /// <summary>
    /// Determines whether a statement declares an alias of a property of the first parameter of the handler.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="model">The semantic model resolving the statement.</param>
    /// <returns>True when the statement is an alias declaration.</returns>
    internal static bool IsAliasDeclaration(StatementSyntax statement, SemanticModel model) =>
        statement is LocalDeclarationStatementSyntax { UsingKeyword.RawKind: 0, AwaitKeyword.RawKind: 0, Modifiers.Count: 0, Declaration.Variables: [{ Initializer: not null } declarator] } declaration &&
        declaration.Declaration.Type.IsVar &&
        model.GetDeclaredSymbol(declarator) is ILocalSymbol local &&
        Property(declarator.Initializer!.Value, model) is not null &&
        !IsChanged(local, declaration.Parent!, model);

    /// <summary>
    /// Reads the property of the triggering event a local is an unchanged copy of.
    /// </summary>
    /// <param name="local">The local.</param>
    /// <param name="model">The semantic model resolving the local.</param>
    /// <param name="trigger">The parameter carrying the triggering event.</param>
    /// <returns>The property, or <see langword="null"/> when the local is anything else.</returns>
    internal static IPropertySymbol? Read(ILocalSymbol local, SemanticModel model, IParameterSymbol trigger)
    {
        if (local.DeclaringSyntaxReferences is not [{ } reference] ||
            reference.GetSyntax() is not VariableDeclaratorSyntax { Initializer.Value: { } value, Parent: VariableDeclarationSyntax { Type.IsVar: true, Parent: LocalDeclarationStatementSyntax { Parent: { } scope } statement } } ||
            !IsAliasDeclaration(statement, model) ||
            Property(value, model) is not { } property ||
            !SymbolEqualityComparer.Default.Equals(OwnerOf(value, model), trigger) ||
            !SymbolEqualityComparer.Default.Equals(property.Type, local.Type))
        {
            return null;
        }

        return IsChanged(local, scope, model) ? null : property;
    }

    static IPropertySymbol? Property(ExpressionSyntax value, SemanticModel model) =>
        value is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax } member &&
        model.GetSymbolInfo(member).Symbol is IPropertySymbol { IsStatic: false, IsIndexer: false } property &&
        OwnerOf(value, model) is IParameterSymbol
            ? property
            : null;

    static ISymbol? OwnerOf(ExpressionSyntax value, SemanticModel model) =>
        value is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } ? model.GetSymbolInfo(receiver).Symbol : null;

    static bool IsChanged(ILocalSymbol local, SyntaxNode scope, SemanticModel model)
    {
        foreach (var use in scope.DescendantNodes().OfType<IdentifierNameSyntax>())
        {
            if (!SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(use).Symbol, local))
            {
                continue;
            }

            var parent = use.Parent;
            if ((parent is AssignmentExpressionSyntax assignment && assignment.Left == use) ||
                parent is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression } ||
                parent is PostfixUnaryExpressionSyntax ||
                parent is ArgumentSyntax { RefKindKeyword.RawKind: not 0 } ||
                parent is RefExpressionSyntax ||
                parent is MemberAccessExpressionSyntax ||
                parent is ConditionalAccessExpressionSyntax ||
                parent is AnonymousFunctionExpressionSyntax ||
                parent is QueryClauseSyntax)
            {
                return true;
            }
        }

        return scope.DescendantNodes().OfType<AnonymousFunctionExpressionSyntax>().Any() ||
            scope.DescendantNodes().OfType<LocalFunctionStatementSyntax>().Any();
    }
}
