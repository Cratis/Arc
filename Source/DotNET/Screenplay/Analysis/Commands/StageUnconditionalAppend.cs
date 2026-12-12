// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Events;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>Proves Stage's guarded, returned event list and its explicitly wrapped effects.</summary>
/// <param name="body">The complete handler body.</param>
/// <param name="model">The semantic model of the handler.</param>
internal sealed class StageUnconditionalAppend(BlockSyntax body, SemanticModel model)
{
    /// <summary>Proves that an enclosing branch adds the event under an unchanged literal-true guard.</summary>
    /// <param name="creation">The event under analysis.</param>
    /// <param name="node">The node whose parent is the candidate branch.</param>
    /// <param name="body">The handler body.</param>
    /// <param name="model">The semantic model binding the guard, list and return.</param>
    /// <returns>Whether the branch itself imposes no condition.</returns>
    internal static bool Matches(SyntaxNode creation, SyntaxNode node, SyntaxNode body, SemanticModel model) =>
        node.Parent is IfStatementSyntax { Parent: BlockSyntax block } branch && branch.Statement == node && block == body &&
        new StageUnconditionalAppend(block, model).MatchesBody(creation, branch);

    /// <summary>Proves the returned OneOf list and its guarded appends, leaving a prefix for route-check validation.</summary>
    /// <param name="command">The command declaring the handler.</param>
    /// <returns>The ordered event envelopes and the start of the list-building statements, or null.</returns>
    internal (ExplicitEventDestination[] Events, int PrefixLength)? ReadCheckedList(INamedTypeSymbol command)
    {
        if (body.Statements.LastOrDefault() is not ReturnStatementSyntax { Expression: InvocationExpressionSyntax } || ReadTail() is not { } tail || ReadAppends(tail) is not { } items)
        {
            return null;
        }

        var conditions = new ProducesConditionResolver(new());
        var scope = new ProducesScope(model, command, null, null);
        if (tail.Branches.Any(branch => !IsTrueGuard(branch.Condition) && !IsRenderedCondition(branch.Condition, conditions, scope)))
        {
            return null;
        }

        return (items, tail.FirstGuard);
    }

    /// <summary>Proves that the guarded list returns only envelopes for the command's stored identifier.</summary>
    /// <param name="envelope">The event envelope under analysis.</param>
    /// <param name="scope">The command and already recovered read guards.</param>
    /// <param name="identifier">The independently proven command identifier.</param>
    /// <returns>Whether the envelope uses the same destination as the command.</returns>
    internal bool CarriesCommandDestination(ExplicitEventDestination envelope, ProducesScope scope, string identifier)
    {
        if (ReadTail(minimumBranches: 1) is not { } tail || !HasProvenPrefix(tail, scope.ConsumedGuards))
        {
            return false;
        }

        return ReturnsOnlyCommandDestinations(envelope, tail, scope.Command, identifier) && HaveKnownConditions(tail, scope);
    }

    static bool IsEventSequence(ITypeSymbol type) => type is INamedTypeSymbol sequence &&
        sequence.Is("System.Collections.Generic.IEnumerable`1") && sequence.TypeArguments[0].Is(EventWrapperType.MetadataName);

    static bool IsSuccessFactory(IMethodSymbol method) =>
        method.IsStatic && string.Equals(method.Name, "FromT0", StringComparison.Ordinal) && IsSuccessUnion(method.ContainingType);

    static bool IsSuccessUnion(INamedTypeSymbol type) => type.Is("OneOf.OneOf`2") &&
        IsEventSequence(type.TypeArguments[0]) && type.TypeArguments[1].Is("Cratis.Arc.Validation.ValidationResult");

    static VariableDeclaratorSyntax? DeclaredLocal(StatementSyntax statement) =>
        statement is LocalDeclarationStatementSyntax { Declaration.Variables: [var local] } ? local : null;

    static bool IsKnownGuard(ExpressionSyntax condition, StatementSyntax declaration, ProducesConditionResolver conditions, ProducesScope scope) =>
        DeclaredLocal(declaration)?.Initializer?.Value is ParenthesizedExpressionSyntax && conditions.ReadGuard(condition, scope, string.Empty) is not null;

    bool IsRenderedCondition(ExpressionSyntax guard, ProducesConditionResolver conditions, ProducesScope scope) =>
        model.GetSymbolInfo(guard).Symbol is ILocalSymbol local && local.DeclaringSyntaxReferences is [var reference] &&
        reference.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: ParenthesizedExpressionSyntax { Expression: InvocationExpressionSyntax equality } } &&
        model.GetSymbolInfo(equality).Symbol is IMethodSymbol { IsStatic: true, ContainingType.SpecialType: SpecialType.System_Object } method && method.Name == "Equals" &&
        conditions.ReadGuard(guard, scope, string.Empty) is not null;

    bool MatchesBody(SyntaxNode creation, IfStatementSyntax branch) =>
        IsTrueGuard(branch.Condition) && ReadTail() is { } tail && ReadAppends(tail) is { } items &&
        Array.IndexOf(tail.Branches, branch) is var index && index >= 0 && items[index].Event == creation;

    bool IsTrueGuard(ExpressionSyntax condition) =>
        condition is IdentifierNameSyntax && model.GetSymbolInfo(condition).Symbol is ILocalSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Boolean } guard &&
        guard.DeclaringSyntaxReferences is [var reference] && reference.GetSyntax() is VariableDeclaratorSyntax { Initializer.Value: LiteralExpressionSyntax literal } &&
        literal.IsKind(SyntaxKind.TrueLiteralExpression) && CommandAuthoringReader.IsUnchanged(guard, body, model);

    bool ReturnsOnlyCommandDestinations(ExplicitEventDestination envelope, ListTail tail, ITypeSymbol command, string identifier) =>
        ReadAppends(tail) is { } items && items.Contains(envelope) && items.All(item => AddressesIdentifier(item, command, identifier));

    bool HaveKnownConditions(ListTail tail, ProducesScope scope)
    {
        var conditions = new ProducesConditionResolver(new());
        return tail.Branches.Select((branch, index) => (branch.Condition, Declaration: body.Statements[tail.FirstGuard + index]))
            .All(slot => IsTrueGuard(slot.Condition) || IsKnownGuard(slot.Condition, slot.Declaration, conditions, scope));
    }

    bool HasProvenPrefix(ListTail tail, IReadOnlySet<SyntaxNode>? guards) => tail.FirstGuard == 0 ||
        (tail.ReturnUse.Parent is ArgumentSyntax && guards is not null && body.Statements.Take(tail.FirstGuard).All(guards.Contains));

    bool AddressesIdentifier(ExplicitEventDestination envelope, ITypeSymbol command, string identifier) =>
        envelope.Wrapper.Initializer is null && envelope.Destination is IdentifierNameSyntax &&
        model.GetSymbolInfo(envelope.Destination).Symbol is IPropertySymbol property && property.Name == identifier &&
        SymbolEqualityComparer.Default.Equals(property.ContainingType, command) && ConditionReader.IsSnapshotProperty(envelope.Destination, model);

    ListTail? ReadTail(int minimumBranches = 2)
    {
        if (body.Statements.LastOrDefault() is not ReturnStatementSyntax { Expression: { } returned } || ReturnedList(returned) is not { } listUse)
        {
            return null;
        }

        // Stage emits the guard declarations in append order, then the list, the branches and the return.
        var branches = body.Statements.Reverse().Skip(1).TakeWhile(statement => statement is IfStatementSyntax).Cast<IfStatementSyntax>().Reverse().ToArray();
        var listIndex = body.Statements.Count - branches.Length - 2;
        var firstGuard = listIndex - branches.Length;
        return branches.Length >= minimumBranches && firstGuard >= 0 && ReadEmptyList(listIndex, listUse) is { } list
            ? new(list, listUse, firstGuard, branches)
            : null;
    }

    IdentifierNameSyntax? ReturnedList(ExpressionSyntax returned) => returned switch
    {
        IdentifierNameSyntax list when model.GetTypeInfo(list).ConvertedType is { } type && IsEventSequence(type) => list,
        InvocationExpressionSyntax { ArgumentList.Arguments: [{ Expression: IdentifierNameSyntax list }] } call when
            model.GetSymbolInfo(call).Symbol is IMethodSymbol factory && IsSuccessFactory(factory) &&
            SymbolEqualityComparer.Default.Equals(factory.ReturnType, model.GetTypeInfo(call).ConvertedType) => list,
        _ => null
    };

    ILocalSymbol? ReadEmptyList(int index, IdentifierNameSyntax listUse) =>
        DeclaredLocal(body.Statements[index]) is { Initializer.Value: ObjectCreationExpressionSyntax { ArgumentList.Arguments.Count: 0, Initializer: null } initializer } declaration &&
        model.GetDeclaredSymbol(declaration) is ILocalSymbol { Type: INamedTypeSymbol type } local &&
        type.Is("System.Collections.Generic.List`1") && type.TypeArguments[0].Is(EventWrapperType.MetadataName) &&
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(listUse).Symbol, local) &&
        SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(initializer).Type, type) ? local : null;

    ExplicitEventDestination[]? ReadAppends(ListTail tail)
    {
        var items = new ExplicitEventDestination[tail.Branches.Length];
        var uses = new HashSet<SyntaxNode> { tail.ReturnUse };
        for (var index = 0; index < tail.Branches.Length; index++)
        {
            var append = tail.Branches[index];
            if (!MatchesGuard(append, DeclaredLocal(body.Statements[tail.FirstGuard + index])) || ReadAppend(append, tail.List) is not { } addition)
            {
                return null;
            }
            items[index] = addition.Item;
            uses.Add(addition.Receiver);
        }

        return body.DescendantNodes().OfType<IdentifierNameSyntax>().All(identifier =>
            uses.Contains(identifier) || !SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(identifier).Symbol, tail.List)) ? items : null;
    }

    bool MatchesGuard(IfStatementSyntax branch, VariableDeclaratorSyntax? declaration) =>
        declaration?.Initializer is not null && branch.Condition is IdentifierNameSyntax &&
        model.GetDeclaredSymbol(declaration) is ILocalSymbol { RefKind: RefKind.None, Type.SpecialType: SpecialType.System_Boolean } guard &&
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(branch.Condition).Symbol, guard);

    (IdentifierNameSyntax Receiver, ExplicitEventDestination Item)? ReadAppend(IfStatementSyntax branch, ILocalSymbol list)
    {
        if (branch is not { Else: null, Statement: BlockSyntax { Statements: [ExpressionStatementSyntax { Expression: InvocationExpressionSyntax call }] } })
        {
            return null;
        }
        if (call.Expression is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax receiver } || !IsListAdd(call, receiver, list))
        {
            return null;
        }

        return call.ArgumentList.Arguments is [{ Expression: BaseObjectCreationExpressionSyntax wrapper }] &&
            ExplicitEventDestination.Read(wrapper, model) is { } item ? (receiver, item) : null;
    }

    bool IsListAdd(InvocationExpressionSyntax call, IdentifierNameSyntax receiver, ILocalSymbol list) =>
        SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(receiver).Symbol, list) &&
        model.GetSymbolInfo(call).Symbol is IMethodSymbol { IsStatic: false } method && string.Equals(method.Name, "Add", StringComparison.Ordinal) &&
        SymbolEqualityComparer.Default.Equals(method.ContainingType, list.Type);

    sealed record ListTail(ILocalSymbol List, IdentifierNameSyntax ReturnUse, int FirstGuard, IfStatementSyntax[] Branches);
}
