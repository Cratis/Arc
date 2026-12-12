// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Validation;

/// <summary>
/// Finds the rule chains a validator's constructor declares.
/// </summary>
/// <param name="models">The <see cref="SemanticModels"/> every constructor is read through.</param>
/// <param name="diagnostics">The <see cref="ScreenplayDiagnostics"/> anything unmappable is reported to.</param>
/// <param name="paths">The paths of predicate implementations relative to the source root.</param>
/// <remarks>
/// Reading the constructor recovers what the runtime rule descriptor loses - which rules were declared for each
/// element of a collection, and which comparisons were made against something other than a number.
/// <para>
/// A validator declaring rules for a concept the project below it holds is written wherever it is, so which model
/// reads its constructor is asked rather than assumed.
/// </para>
/// </remarks>
public class ValidationReader(SemanticModels models, ScreenplayDiagnostics diagnostics, SourcePaths? paths)
{
    /// <summary>
    /// The call declaring a rule for a property.
    /// </summary>
    public const string RuleFor = "RuleFor";

    /// <summary>
    /// The call declaring a rule for each element of a collection property.
    /// </summary>
    public const string RuleForEach = "RuleForEach";

    readonly ValidationChainReader _chains = new(diagnostics, paths);

    /// <summary>
    /// Initializes a reader without implementation file paths for named predicates.
    /// </summary>
    /// <param name="models">The semantic models resolving validator source.</param>
    /// <param name="diagnostics">Where unmappable rules are reported.</param>
    public ValidationReader(SemanticModels models, ScreenplayDiagnostics diagnostics)
        : this(models, diagnostics, null)
    {
    }

    /// <summary>
    /// Determines whether a type is a validator, and of what.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns>The validated type, or <see langword="null"/> when the type is not a validator.</returns>
    public static ITypeSymbol? ValidatedTypeOf(ITypeSymbol type) =>
        type.FindBase(WellKnownTypeNames.AbstractValidator)?.TypeArguments[0];

    /// <summary>
    /// Reads every rule a validator declares.
    /// </summary>
    /// <param name="validator">The type declaring the validator.</param>
    /// <param name="location">Where the validator lives, for use in diagnostics.</param>
    /// <returns>The rules, in the order the source declares them.</returns>
    public IEnumerable<ValidationRuleModel> Read(INamedTypeSymbol validator, string location) => Read(validator, location, null);

    /// <summary>Reads property rules and optionally recovers exact whole-command requirements.</summary>
    /// <param name="validator">The type declaring the validator.</param>
    /// <param name="location">The diagnostic location.</param>
    /// <param name="requirements">Where to collect whole-command requirements.</param>
    /// <returns>The property validation rules.</returns>
    internal IEnumerable<ValidationRuleModel> Read(INamedTypeSymbol validator, string location, List<CommandRequirementModel>? requirements)
    {
        var rules = new List<ValidationRuleModel>();

        foreach (var constructor in validator.InstanceConstructors.Where(_ => _.DeclaringSyntaxReferences.Length > 0))
        {
            foreach (var reference in constructor.DeclaringSyntaxReferences)
            {
                ReadDeclaration(reference.GetSyntax(), location, rules, requirements);
            }
        }

        return rules;
    }

    /// <summary>
    /// Checks whether the default constructor rules were completely recovered.
    /// </summary>
    /// <param name="validator">The validator to inspect.</param>
    /// <returns>Whether generation may rely on its recovered rules.</returns>
    internal bool IsComplete(INamedTypeSymbol validator) => ValidationRecovery.IsComplete(validator, models);

    /// <summary>
    /// Preserves the complete validator when its rules cannot be represented by the language's algebra.
    /// </summary>
    /// <param name="validator">The original validator.</param>
    /// <returns>An opaque source attachment, or null when no portable source is available.</returns>
    internal ValidationRuleModel? SourceReference(INamedTypeSymbol validator) =>
        paths?.Relative(validator.SourceFilePath()) is { } path && !Path.IsPathRooted(path) && !path.Contains(':', StringComparison.Ordinal)
            ? new("Value", ValidationRuleKind.Rule, validator.Name, null) { SourceFilePath = path }
            : null;

    static IEnumerable<ExpressionSyntax> Registrations(SyntaxNode declaration)
    {
        var statements = declaration.DescendantNodes().OfType<ExpressionStatementSyntax>().Select(statement => statement.Expression);
        return declaration is ConstructorDeclarationSyntax { ExpressionBody.Expression: { } expression } ? statements.Prepend(expression) : statements;
    }

    /// <summary>
    /// Reads every rule chain within one constructor declaration.
    /// </summary>
    /// <param name="declaration">The declaration to read.</param>
    /// <param name="location">Where the validator lives, for use in diagnostics.</param>
    /// <param name="rules">The rules collected so far.</param>
    /// <param name="requirements">The whole-command requirements collected so far.</param>
    void ReadDeclaration(SyntaxNode declaration, string location, List<ValidationRuleModel> rules, List<CommandRequirementModel>? requirements)
    {
        if (models.For(declaration.SyntaxTree) is not { } semanticModel)
        {
            return;
        }

        foreach (var registration in Registrations(declaration))
        {
            var chain = InvocationChain.Unwind(registration);
            var forEach = chain is not null && string.Equals(chain.RootName, RuleForEach, StringComparison.Ordinal);

            if (chain is null || (!forEach && !string.Equals(chain.RootName, RuleFor, StringComparison.Ordinal)))
            {
                continue;
            }

            if (!forEach && ReadRequirement(chain, semanticModel, location, requirements))
            {
                continue;
            }
            _chains.Read(chain, forEach, semanticModel, location, rules);
        }
    }

    bool ReadRequirement(InvocationChain chain, SemanticModel model, string location, List<CommandRequirementModel>? requirements)
    {
        if (requirements is null || RenderedCommandRequirement.Read(chain, model, location, diagnostics) is not { } requirement)
        {
            return false;
        }
        requirements.Add(requirement);
        return true;
    }
}
