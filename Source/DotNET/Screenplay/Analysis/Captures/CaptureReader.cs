// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Model;
using Cratis.Screenplay.Semantics;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Captures;

/// <summary>
/// Recovers the stateful once-only capture of foreign events a reactor is the rendering of.
/// </summary>
/// <param name="models">The <see cref="SemanticModels"/> the reactor is read through.</param>
/// <remarks>
/// Recovery is all or nothing: the parameters of the capture are read from the reactor, the reactor is rendered
/// from them by <see cref="CaptureTemplate"/>, and only a reactor identical to its rendering is a capture. A reactor
/// that differs in any way - another comparison, another destination, an extra effect - stays an ordinary reactor.
/// </remarks>
public class CaptureReader(SemanticModels models)
{
    const string OnceOnlyAttribute = "Cratis.Chronicle.Reactors.OnceOnlyAttribute";

    static readonly SymbolDisplayFormat _qualified = SymbolDisplayFormat.FullyQualifiedFormat;

    /// <summary>
    /// Gets the diagnostics explaining why a recovered capture stays in code.
    /// </summary>
    internal ScreenplayDiagnostics Diagnostics { get; init; } = new();

    /// <summary>
    /// Gets the maximum executable model version the generated document may require.
    /// </summary>
    internal SemanticVersion? MaximumExecutableModelVersion { get; init; }

    /// <summary>
    /// Determines whether a type is declared as the reactor of a capture, which is a claim that it is one.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns>True when the type carries the attributes every capture reactor carries.</returns>
    public static bool Claims(INamedTypeSymbol type) =>
        type.HasAttribute(WellKnownTypeNames.ReactorAttribute) &&
        type.HasAttribute(OnceOnlyAttribute) &&
        type.HasAttribute(WellKnownTypeNames.EventStoreAttribute);

    /// <summary>
    /// Recovers the capture a reactor is the rendering of.
    /// </summary>
    /// <param name="type">The reactor type.</param>
    /// <returns>The <see cref="CaptureModel"/>, or <see langword="null"/> when the reactor is not exactly a capture.</returns>
    public CaptureModel? Read(INamedTypeSymbol type)
    {
        var declaration = Claims(type) && type.DeclaringSyntaxReferences.Length == 1 ? type.DeclaringSyntaxReferences[0].GetSyntax() as ClassDeclarationSyntax : null;
        var shape = declaration is null ? null : ShapeOf(type, declaration);

        if (shape is null || !QualifiedTokens.Of(declaration!, models.For(declaration!.SyntaxTree)).SequenceEqual(QualifiedTokens.Of(Rendered(shape), null)))
        {
            return null;
        }

        var required = shape.KeyIsEventSource ? SemanticVersion.V33 : SemanticVersion.V32;
        if (MaximumExecutableModelVersion is { } cap && !cap.IsAtLeast(required))
        {
            Diagnostics.Warning(
                ScreenplayDiagnosticCodes.ReactionMetadataVersionCap,
                $"The typed capture '{type.Name}' requires ESM v{required}, but ScreenplayOptions.MaximumExecutableModelVersion is capped at ESM v{cap}; left as a reaction with its whole file reference",
                type.ToDisplayString());

            return null;
        }

        return ModelOf(shape, type);
    }

    static ClassDeclarationSyntax Rendered(CaptureShape shape) =>
        CSharpSyntaxTree.ParseText(CaptureTemplate.Render(shape)).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().First();

    static CaptureModel ModelOf(CaptureShape shape, INamedTypeSymbol reactor)
    {
        var appends = shape.Appends.Select(append => new CaptureAppendModel(
            NameOf(append.Type),
            [.. append.Mappings.Select(mapping => new CaptureMappingModel(mapping.Property, mapping.Field))],
            append.When)).ToList();

        return new(reactor.Name, shape.Key, shape.KeyIsEventSource, [.. shape.Sources.Select(source => NameOf(source.Type))], appends[0].Event, appends[0].Mappings)
        {
            Appends = appends
        };
    }

    static string NameOf(string qualified) => qualified[(qualified.LastIndexOf('.') + 1)..];

    static bool FromOrigin(INamedTypeSymbol source, INamedTypeSymbol reactor)
    {
        if (source.Namespace() != reactor.Namespace())
        {
            return false;
        }

        return source.GetAttribute(WellKnownTypeNames.EventStoreAttribute)?.GetArgument(0) is string origin &&
            reactor.GetAttribute(WellKnownTypeNames.EventStoreAttribute)?.GetArgument(0) is string declared &&
            origin == declared;
    }

    static bool KeyedByIdentity(INamedTypeSymbol source, string key) =>
        source.GetMembers().OfType<IPropertySymbol>().FirstOrDefault(property => property.Name.Equals(key, StringComparison.OrdinalIgnoreCase))?.Type is { } type &&
        (type.SpecialType == SpecialType.System_String || type.FindBase(WellKnownTypeNames.EventSourceIdOfT) is not null);

    static List<string>? PropertiesOf(INamedTypeSymbol source)
    {
        var properties = source.GetMembers().OfType<IPropertySymbol>().Where(property => !property.IsStatic && !property.IsImplicitlyDeclared && property.DeclaredAccessibility == Accessibility.Public).ToList();

        return properties.Count == 0 || properties.Exists(property => property.Type.SpecialType != SpecialType.System_String && property.Type.AllInterfaces.Any(_ => _.SpecialType == SpecialType.System_Collections_IEnumerable))
            ? null
            : [.. properties.Select(property => property.Name)];
    }

    static CaptureShape ShapeOf(INamedTypeSymbol type, List<CaptureSource> sources, (string Key, List<CaptureAppend> Appends) captured) =>
        new(
            type.Name,
            (string)type.GetAttribute(WellKnownTypeNames.EventStoreAttribute)!.GetArgument(0)!,
            type.GetAttribute(WellKnownTypeNames.ReactorAttribute)!.GetArgument(0) as string ?? string.Empty,
            sources[0].Handler,
            sources[0].Type,
            sources[0].Properties,
            captured.Key,
            type.GetMembers("CaptureKeyIsNotTheEventSource").Length > 0,
            captured.Appends[0].Type,
            captured.Appends[0].Mappings)
        {
            Sources = sources,
            Appends = captured.Appends
        };

    static string? KeyOf(ClassDeclarationSyntax declaration) =>
        declaration.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(method => method.Identifier.Text == "Previous")?
            .DescendantNodes().OfType<LiteralExpressionSyntax>().FirstOrDefault(literal => literal.IsKind(SyntaxKind.StringLiteralExpression))?.Token.ValueText;

    static List<ObjectCreationExpressionSyntax> AppendsOf(ClassDeclarationSyntax declaration, string handler) =>
        [.. declaration.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(method => method.Identifier.Text == handler)?
            .DescendantNodes().OfType<ObjectCreationExpressionSyntax>().Where(creation => creation.Type.ToString().EndsWith("EventForEventSourceId", StringComparison.Ordinal)) ?? []];

    /// <summary>
    /// Reads the guard Stage renders for an append: the literals of the condition are its parameters and the template proves the rest.
    /// </summary>
    /// <param name="creation">The append the guard is read for.</param>
    /// <returns>Whether the guard is one of Stage's, and its condition when there is one.</returns>
    static (bool Recognised, CaptureWhenModel? When) WhenOf(ObjectCreationExpressionSyntax creation)
    {
        if (creation.Ancestors().OfType<IfStatementSyntax>().FirstOrDefault() is not { } guard)
        {
            return (true, null);
        }

        var condition = guard.Condition;
        var literals = condition.DescendantNodes().OfType<LiteralExpressionSyntax>().Where(literal => literal.IsKind(SyntaxKind.StringLiteralExpression)).Select(literal => literal.Token.ValueText).ToList();
        var calls = condition.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(call => (call.Expression as IdentifierNameSyntax)?.Identifier.Text).OfType<string>().ToList();

        return (condition, literals, calls) switch
        {
            (IsPatternExpressionSyntax, [], []) => (true, new CaptureWhenModel(CaptureConditionKind.Added, string.Empty)),
            (_, [var field], ["Changed"]) => (true, new CaptureWhenModel(CaptureConditionKind.Changed, field)),
            (_, [var field, var from, _, var to], ["Text", "Text"]) => (true, new CaptureWhenModel(CaptureConditionKind.Transition, field, from, to)),
            _ => (false, null)
        };
    }

    static List<IMethodSymbol>? HandlersOf(INamedTypeSymbol type)
    {
        var handlers = type.GetMembers().OfType<IMethodSymbol>().Where(method => method.MethodKind == MethodKind.Ordinary && method.DeclaredAccessibility == Accessibility.Public).ToList();

        return handlers.Count > 0 && handlers.TrueForAll(handler => handler.Parameters is [{ Type: INamedTypeSymbol source }, _, _] && FromOrigin(source, type))
            ? handlers
            : null;
    }

    CaptureShape? ShapeOf(INamedTypeSymbol type, ClassDeclarationSyntax declaration)
    {
        var handlers = HandlersOf(type);
        var key = KeyOf(declaration);
        if (handlers is null || key is null)
        {
            return null;
        }

        var sources = new List<CaptureSource>();
        foreach (var handler in handlers)
        {
            var source = (INamedTypeSymbol)handler.Parameters[0].Type;
            var properties = PropertiesOf(source);
            if (properties is null || !KeyedByIdentity(source, key))
            {
                return null;
            }

            sources.Add(new(handler.Name, source.ToDisplayString(_qualified), properties));
        }

        var appends = AppendsOf(declaration, sources[0].Handler).ConvertAll(creation => AppendOf(declaration, creation));

        return appends.Count > 0 && appends.TrueForAll(append => append is not null)
            ? ShapeOf(type, sources, (key, [.. appends.Select(append => append!)]))
            : null;
    }

    CaptureAppend? AppendOf(ClassDeclarationSyntax declaration, ObjectCreationExpressionSyntax creation)
    {
        var (recognised, when) = WhenOf(creation);
        var appended = creation.ArgumentList?.Arguments.Count == 2 ? creation.ArgumentList.Arguments[1].Expression as ObjectCreationExpressionSyntax : null;
        var constructed = appended is null || !recognised ? null : CaptureArguments.Read(models.For(declaration.SyntaxTree), appended);

        return constructed is { } value ? new CaptureAppend(value.Type.ToDisplayString(_qualified), value.Arguments, when) : null;
    }
}
