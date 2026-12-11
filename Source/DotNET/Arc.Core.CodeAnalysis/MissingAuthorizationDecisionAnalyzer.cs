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

    static readonly string[] _generatedSuffixes = [".designer.cs", ".generated.cs", ".g.cs", ".g.i.cs"];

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
        var owner = method.ContainingType;
        if (owner is null || !IsExposed(method))
        {
            return;
        }

        // Every overload is judged on its own: Arc may select any of them for a registered name.
        if (HasDecision(method.GetAttributes(), aspNet) || HasInheritedDecision(owner, aspNet, includeSelf: true))
        {
            return;
        }

        Report(context, "query method", method);
    }

    static void Report(SymbolAnalysisContext context, string kind, ISymbol symbol)
    {
        var location = symbol.Locations.FirstOrDefault(_ => IsUserSource(_, context.Options));
        if (location is null)
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.ARC0034_MissingAuthorizationDecision, location, kind, symbol.Name));
    }

    /// <summary>
    /// Classifies a location the way Roslyn classifies generated code: the 'generated_code' editorconfig setting wins,
    /// otherwise the well-known file names and header comments are used.
    /// </summary>
    /// <param name="location">The location.</param>
    /// <param name="options">The analyzer options carrying per-tree editorconfig values.</param>
    /// <returns>Whether the location is in source that is not generated.</returns>
    static bool IsUserSource(Location location, AnalyzerOptions options)
    {
        if (!location.IsInSource || location.SourceTree is not { } tree)
        {
            return false;
        }

        if (options.AnalyzerConfigOptionsProvider.GetOptions(tree).TryGetValue("generated_code", out var setting))
        {
            if (string.Equals(setting, "true", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (string.Equals(setting, "false", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return !IsGeneratedByConvention(tree);
    }

    static bool IsGeneratedByConvention(SyntaxTree tree)
    {
        var name = Path.GetFileName(tree.FilePath ?? string.Empty);
        if (name.StartsWith("TemporaryGeneratedFile_", StringComparison.OrdinalIgnoreCase) ||
            _generatedSuffixes.Any(_ => name.EndsWith(_, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        foreach (var trivia in tree.GetRoot().GetLeadingTrivia())
        {
            if (trivia.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.SingleLineCommentTrivia) || trivia.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.MultiLineCommentTrivia))
            {
                var text = trivia.ToString();
                if (text.Contains("<auto-generated", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("<autogenerated", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("generated by", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            else if (!trivia.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(Microsoft.CodeAnalysis.CSharp.SyntaxKind.EndOfLineTrivia))
            {
                break;
            }
        }

        return false;
    }


    static bool IsCommand(INamedTypeSymbol type) =>
        type.TypeKind == TypeKind.Class &&
        BaseChain(type).Any(_ => _.GetAttributes().Any(a => string.Equals(a.AttributeClass?.ToDisplayString(), CommandAttribute, StringComparison.Ordinal))) &&
        BaseChain(type).Any(_ => _.GetMembers("Handle").OfType<IMethodSymbol>().Any(m =>
            !m.IsStatic && m.MethodKind == MethodKind.Ordinary && IsEmitted(m) &&
            (SymbolEqualityComparer.Default.Equals(_, type) || m.DeclaredAccessibility != Accessibility.Private)));

    static bool IsEmitted(IMethodSymbol method) => !method.IsPartialDefinition || method.PartialImplementationPart is not null;

    /// <summary>
    /// Mirrors what Arc's query discovery can expose: the runtime return and generic rules. Whether generated metadata or
    /// the reflection scan serves a method is not modelled, so any method either could serve counts as exposed.
    /// </summary>
    /// <param name="method">The candidate query method.</param>
    /// <returns>Whether Arc may expose the method.</returns>
    static bool IsExposed(IMethodSymbol method)
    {
        var owner = method.ContainingType;
        return owner is not null && !IsOpenGeneric(owner) && ModelBoundQueryMethodSymbols.ReadModel(owner) is not null &&
            IsSelectedCandidate(method) && HasRuntimeReturnShape(method, owner);
    }


    static bool IsOpenGeneric(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.TypeParameters.Length > 0)
            {
                return true;
            }
        }

        return false;
    }

    static bool IsSelectedCandidate(IMethodSymbol method) =>
        ModelBoundQueryMethodSymbols.IsCandidate(method) && ModelBoundQueryMethodSymbols.IsSelected(method);

    /// <summary>
    /// ReadModelExtensions.IsValidQueryFor: Task of T unwrapped once; then T, anything assignable to a covariant
    /// IEnumerable of T, IAsyncEnumerable of T, ISubject of T, or ISubject of such an enumerable. A by-ref return is a different runtime type.
    /// </summary>
    /// <param name="method">The method.</param>
    /// <param name="owner">The read model.</param>
    /// <returns>Whether reflection accepts the return type.</returns>
    static bool HasRuntimeReturnShape(IMethodSymbol method, INamedTypeSymbol owner)
    {
        if (method.ReturnsByRef || method.ReturnsByRefReadonly)
        {
            return false;
        }

        var result = method.ReturnType is INamedTypeSymbol task && IsGeneric(task, "System.Threading.Tasks.Task`1") ? task.TypeArguments[0] : method.ReturnType;
        if (SymbolEqualityComparer.Default.Equals(result, owner) || IsEnumerableOfOwner(result, owner))
        {
            return true;
        }

        if (result is not INamedTypeSymbol named)
        {
            return false;
        }

        if (IsGeneric(named, "System.Collections.Generic.IAsyncEnumerable`1"))
        {
            return SymbolEqualityComparer.Default.Equals(named.TypeArguments[0], owner);
        }

        return IsGeneric(named, "System.Reactive.Subjects.ISubject`1") &&
            (SymbolEqualityComparer.Default.Equals(named.TypeArguments[0], owner) || IsEnumerableOfOwner(named.TypeArguments[0], owner));
    }

    static bool IsEnumerableOfOwner(ITypeSymbol type, INamedTypeSymbol owner)
    {
        if (type is IArrayTypeSymbol array && ConvertsToOwner(array.ElementType, owner))
        {
            return true;
        }

        var candidates = type is INamedTypeSymbol named ? type.AllInterfaces.Concat([named]) : type.AllInterfaces;
        return candidates.Any(_ => IsGeneric(_, "System.Collections.Generic.IEnumerable`1") && ConvertsToOwner(_.TypeArguments[0], owner));
    }

    /// <summary>
    /// IEnumerable of T is covariant over reference types.
    /// </summary>
    /// <param name="element">The element type.</param>
    /// <param name="owner">The read model.</param>
    /// <returns>Whether the element is the owner or a reference-type subtype.</returns>
    static bool ConvertsToOwner(ITypeSymbol element, INamedTypeSymbol owner)
    {
        if (SymbolEqualityComparer.Default.Equals(element, owner))
        {
            return true;
        }

        return element.IsReferenceType && owner.IsReferenceType && BaseChain(element).Any(_ => SymbolEqualityComparer.Default.Equals(_, owner));
    }

    static bool IsGeneric(INamedTypeSymbol type, string metadataName) =>
        type.IsGenericType && string.Equals($"{type.ContainingNamespace.ToDisplayString()}.{type.MetadataName}", metadataName, StringComparison.Ordinal);

    static bool HasInheritedDecision(INamedTypeSymbol type, bool aspNet, bool includeSelf = false) =>
        BaseChain(type).Select((t, index) => (Type: t, Index: index))
            .Any(_ => (_.Index > 0 || includeSelf) && HasDecision(_.Type.GetAttributes(), aspNet, inherited: _.Index > 0));

    static IEnumerable<INamedTypeSymbol> BaseChain(ITypeSymbol type)
    {
        for (var current = type as INamedTypeSymbol; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    static bool IsArcDecision(string name) =>
        string.Equals(name, ArcAllowAnonymous, StringComparison.Ordinal) || string.Equals(name, ArcAuthorize, StringComparison.Ordinal);

    static bool IsAspNetDecision(string name) =>
        string.Equals(name, AspNetAllowAnonymous, StringComparison.Ordinal) || string.Equals(name, AspNetAuthorize, StringComparison.Ordinal);

    /// <summary>
    /// An attribute declared on a base type only applies to the derived type when the concrete attribute is Inherited.
    /// </summary>
    /// <param name="attributes">The declared attributes.</param>
    /// <param name="aspNet">Whether ASP.NET Core attributes count.</param>
    /// <param name="inherited">Whether the attributes come from a base type.</param>
    /// <returns>Whether one is a decision.</returns>
    static bool HasDecision(ImmutableArray<AttributeData> attributes, bool aspNet, bool inherited = false) =>
        attributes.Any(attribute =>
        {
            if (inherited && !IsInheritable(attribute.AttributeClass))
            {
                return false;
            }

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

    static bool IsInheritable(INamedTypeSymbol? attributeClass)
    {
        for (var current = attributeClass; current is not null; current = current.BaseType)
        {
            var usage = current.GetAttributes().FirstOrDefault(_ => string.Equals(_.AttributeClass?.ToDisplayString(), "System.AttributeUsageAttribute", StringComparison.Ordinal));
            if (usage is not null)
            {
                var inherited = usage.NamedArguments.FirstOrDefault(_ => string.Equals(_.Key, "Inherited", StringComparison.Ordinal));
                return inherited.Key is null || inherited.Value.Value is not false;
            }
        }

        return true;
    }
}
