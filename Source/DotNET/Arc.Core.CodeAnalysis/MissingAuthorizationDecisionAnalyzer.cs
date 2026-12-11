// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Arc.Queries.ModelBound;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cratis.Arc.CodeAnalysis;

/// <summary>
/// Opt-in analyzer requiring an explicit authorization decision on model-bound commands and exposed read-model queries.
/// </summary>
/// <remarks>
/// <para>
/// A decision is an Arc <c>[Authorize]</c> (including <c>[Roles]</c>) or <c>[AllowAnonymous]</c> attribute on the member,
/// or, when the member has none, on its declaring type or one of that type's base types. ASP.NET Core's attributes of the
/// same names count only in projects that reference Arc's ASP.NET Core integration, the only place they are enforced.
/// </para>
/// <para>
/// Commands are classes carrying <c>[Command]</c> (directly or inherited) with an instance <c>Handle</c> method. Queries are
/// the methods Arc's read-model discovery selects: static public methods on a type carrying <c>[ReadModel]</c> (directly or
/// inherited) that satisfy the query-selection rules, including <c>RequireQueryAttribute</c> opt-in, and return a supported shape.
/// </para>
/// <para>
/// The diagnostic is disabled by default and only declares a policy about explicitness; it does not treat Arc's
/// fallback authorization baselines as insecure.
/// </para>
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class MissingAuthorizationDecisionAnalyzer : DiagnosticAnalyzer
{
    const string ArcAllowAnonymous = "Cratis.Arc.Authorization.AllowAnonymousAttribute";
    const string ArcAuthorize = "Cratis.Arc.Authorization.AuthorizeAttribute";
    const string AspNetAllowAnonymous = "Microsoft.AspNetCore.Authorization.AllowAnonymousAttribute";
    const string AspNetAuthorize = "Microsoft.AspNetCore.Authorization.AuthorizeAttribute";
    const string CommandAttribute = "Cratis.Arc.Commands.ModelBound.CommandAttribute";
    const string AspNetIntegration = "Cratis.Arc.Authorization.AspNetAnonymousEvaluator";

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [DiagnosticDescriptors.ARC0034_MissingAuthorizationDecision];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var aspNet = start.Compilation.GetTypeByMetadataName(AspNetIntegration) is not null;
            start.RegisterSymbolAction(_ => AnalyzeType(_, aspNet), SymbolKind.NamedType);
            start.RegisterSymbolAction(_ => AnalyzeMethod(_, aspNet), SymbolKind.Method);
        });
    }

    static void AnalyzeType(SymbolAnalysisContext context, bool aspNet)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (!IsCommand(type) || HasDecision(type.GetAttributes(), aspNet) || HasInheritedDecision(type, aspNet))
        {
            return;
        }

        Report(context, "command", type);
    }

    static void AnalyzeMethod(SymbolAnalysisContext context, bool aspNet)
    {
        var method = (IMethodSymbol)context.Symbol;
        if (!IsExposedQuery(method) || HasDecision(method.GetAttributes(), aspNet) || HasInheritedDecision(method.ContainingType, aspNet, includeSelf: true))
        {
            return;
        }

        Report(context, "query method", method);
    }

    static void Report(SymbolAnalysisContext context, string kind, ISymbol symbol) =>
        context.ReportDiagnostic(Diagnostic.Create(
            DiagnosticDescriptors.ARC0034_MissingAuthorizationDecision,
            symbol.Locations.FirstOrDefault() ?? Location.None,
            kind,
            symbol.Name));

    static bool IsCommand(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class &&
        BaseChain(type).Any(_ => _.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == CommandAttribute)) &&
        BaseChain(type).Any(_ => _.GetMembers("Handle").OfType<IMethodSymbol>().Any(m =>
            !m.IsStatic && m.MethodKind == MethodKind.Ordinary && (SymbolEqualityComparer.Default.Equals(_, type) || m.DeclaredAccessibility != Accessibility.Private)));

    static bool IsExposedQuery(IMethodSymbol method)
    {
        var owner = method.ContainingType;
        return owner is not null &&
            ModelBoundQueryMethodSymbols.ReadModel(owner) is not null &&
            ModelBoundQueryMethodSymbols.IsCandidate(method) &&
            ModelBoundQueryMethodSymbols.IsSelected(method) &&
            ModelBoundQueryReturnTypes.IsSupported(method.ReturnType, owner);
    }

    static bool HasInheritedDecision(INamedTypeSymbol type, bool aspNet, bool includeSelf = false) =>
        BaseChain(type).Skip(includeSelf ? 0 : 1).Any(_ => HasDecision(_.GetAttributes(), aspNet));

    static IEnumerable<INamedTypeSymbol> BaseChain(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    static bool IsArcDecision(string name) =>
        string.Equals(name, ArcAllowAnonymous, StringComparison.Ordinal) || string.Equals(name, ArcAuthorize, StringComparison.Ordinal);

    static bool IsAspNetDecision(string name) =>
        string.Equals(name, AspNetAllowAnonymous, StringComparison.Ordinal) || string.Equals(name, AspNetAuthorize, StringComparison.Ordinal);

    static bool HasDecision(ImmutableArray<AttributeData> attributes, bool aspNet) =>
        attributes.Any(attribute =>
        {
            for (var current = attribute.AttributeClass; current is not null; current = current.BaseType)
            {
                var name = current.ToDisplayString();
                if (IsArcDecision(name) || (aspNet && IsAspNetDecision(name)))
                {
                    return true;
                }
            }

            return false;
        });
}
