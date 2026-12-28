// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Arc.Screenplay.Analysis.Captures;
using Cratis.Arc.Screenplay.Analysis.Projections;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Publications;

/// <summary>
/// Recovers the publication of a public event a reactor is the rendering of.
/// </summary>
/// <param name="models">The <see cref="SemanticModels"/> the reactor is read through.</param>
/// <remarks>
/// Recovery is all or nothing, like <see cref="CaptureReader"/>: the parameters are read from the reactor, the reactor
/// is rendered from them by <see cref="PublicationTemplate"/>, and only a reactor identical to its rendering is a
/// publication. Only the argument forms Stage renders for an event property, a text constant and an unmapped property
/// are recovered; any other form, such as a number or a nested path, leaves the reactor as it is.
/// </remarks>
public class PublicationReader(SemanticModels models)
{
    static readonly SymbolDisplayFormat _qualified = SymbolDisplayFormat.FullyQualifiedFormat;

    /// <summary>
    /// Determines whether a type is declared as the reactor of a publication, which is a claim that it is one.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns>True when the type is a reactor that is not a capture and declares the failure only a publication declares.</returns>
    public static bool Claims(INamedTypeSymbol type) =>
        type.HasAttribute(WellKnownTypeNames.ReactorAttribute) &&
        !CaptureReader.Claims(type) &&
        type.GetTypeMembers("PublicationAppendFailed").Length == 1;

    /// <summary>
    /// Recovers the publication a reactor is the rendering of.
    /// </summary>
    /// <param name="type">The reactor type.</param>
    /// <returns>The publication as a projection targeting the public event, or <see langword="null"/> when the reactor is not exactly a publication.</returns>
    public ProjectionModel? Read(INamedTypeSymbol type) =>
        Verify(type) is { } verified ? ModelOf(type, verified.Shape, verified.From) : null;

    /// <summary>Gets the shape only when the reactor exactly matches the publication renderer.</summary>
    /// <param name="type">The reactor type.</param>
    /// <returns>The verified shape, or null when the reactor is not recovered.</returns>
    internal PublicationShape? VerifiedShape(INamedTypeSymbol type) => Verify(type)?.Shape;

    static ClassDeclarationSyntax Rendered(PublicationShape shape) =>
        CSharpSyntaxTree.ParseText(PublicationTemplate.Render(shape)).GetRoot().DescendantNodes().OfType<ClassDeclarationSyntax>().First();

    static ProjectionModel ModelOf(INamedTypeSymbol reactor, PublicationShape shape, List<ProjectionFromModel> from) =>
        new(
            reactor.Name,
            shape.TargetType[(shape.TargetType.LastIndexOf('.') + 1)..],
            Reactors.ReactorReader.EventLogSequence,
            ProjectionAutoMapMode.Inherit,
            false,
            new ProjectionScopeModel(
                from,
                null,
                [],
                [],
                [],
                [],
                []))
        {
            DeclaredAt = SourceOrigin.Of(reactor)
        };

    static bool IsPlainText(string text) =>
        text.Length > 0 &&
        text.All(character => !char.IsControl(character) && character is not ('"' or '\\' or ')')) &&
        !string.Equals(text, "null", StringComparison.Ordinal) &&
        !bool.TryParse(text, out _) &&
        !double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out _) &&
        text == text.Trim();

    static bool IsText(ITypeSymbol type) => type.SpecialType == SpecialType.System_String;

    static bool IsTextConcept(ITypeSymbol type) =>
        type.FindBase(WellKnownTypeNames.ConceptAs) is { TypeArguments: [{ SpecialType: SpecialType.System_String }] };

    (PublicationShape Shape, List<ProjectionFromModel> From)? Verify(INamedTypeSymbol type)
    {
        var declaration = Claims(type) && type.DeclaringSyntaxReferences.Length == 1 ? type.DeclaringSyntaxReferences[0].GetSyntax() as ClassDeclarationSyntax : null;
        var shape = declaration is null ? null : ShapeOf(type, declaration);

        if (shape is null || !QualifiedTokens.Of(declaration!, models.For(declaration!.SyntaxTree)).SequenceEqual(QualifiedTokens.Of(Rendered(shape.Value.Shape), null)))
        {
            return null;
        }

        return shape;
    }

    (PublicationShape Shape, List<ProjectionFromModel> From)? ShapeOf(INamedTypeSymbol type, ClassDeclarationSyntax declaration)
    {
        var handlers = type.GetMembers().OfType<IMethodSymbol>().Where(method => method.MethodKind == MethodKind.Ordinary && method.DeclaredAccessibility == Accessibility.Public).ToList();
        var model = models.For(declaration.SyntaxTree);
        if (model is null || handlers.Count == 0 || type.GetAttribute(WellKnownTypeNames.ReactorAttribute)?.GetArgument(0) is not string identity)
        {
            return null;
        }

        INamedTypeSymbol? target = null;
        var read = new List<PublicationHandler>();
        var from = new List<ProjectionFromModel>();
        foreach (var handler in handlers)
        {
            if (handler.Parameters is not [{ Type: INamedTypeSymbol source }, _] || !Events.EventReader.IsEvent(source) || handler.DeclaringSyntaxReferences.Length != 1)
            {
                return null;
            }

            if (handler.Name != $"On{source.Name}" ||
                declaration.Members.OfType<MethodDeclarationSyntax>().FirstOrDefault(method => method.Identifier.Text == handler.Name)?
                    .DescendantNodes().OfType<VariableDeclaratorSyntax>().FirstOrDefault(variable => variable.Identifier.Text == "published")?
                    .Initializer?.Value is not ObjectCreationExpressionSyntax creation ||
                model.GetSymbolInfo(creation).Symbol is not IMethodSymbol { DeclaredAccessibility: Accessibility.Public } constructor || !Events.EventReader.IsEvent(constructor.ContainingType))
            {
                return null;
            }

            target ??= constructor.ContainingType;
            if (!SymbolEqualityComparer.Default.Equals(target, constructor.ContainingType) || ArgumentsOf(creation, constructor, source, model) is not { } arguments)
            {
                return null;
            }

            var publicationHandler = new PublicationHandler(handler.Name, source.ToDisplayString(_qualified), source.Name, [.. arguments.Select(argument => argument.Argument)]);
            read.Add(publicationHandler);
            var mapped = arguments.Where(argument => argument.Argument.Kind != PublicationValueKind.Previous).ToArray();
            from.Add(new([publicationHandler.SourceName], null, null, mapped.ToDictionary(argument => argument.Argument.Property, argument => argument.Expression, StringComparer.Ordinal))
            {
                SourcePropertyOrder = [.. mapped.Select(argument => argument.Argument.Property)]
            });
        }

        return (new PublicationShape(type.Name, identity, target!.ToDisplayString(_qualified), Tags.Of(target), read), from);
    }

    List<(PublicationArgument Argument, string Expression)>? ArgumentsOf(ObjectCreationExpressionSyntax creation, IMethodSymbol constructor, INamedTypeSymbol source, SemanticModel model)
    {
        var expressions = creation.ArgumentList?.Arguments.Select(argument => argument.Expression).ToList() ?? [];
        if (expressions.Count != constructor.Parameters.Length || expressions.Count == 0)
        {
            return null;
        }

        var arguments = new List<(PublicationArgument, string)>();
        foreach (var parameter in constructor.Parameters)
        {
            var property = CaptureArguments.PropertyOf(parameter, constructor.ContainingType);
            if (property is null || ArgumentOf(expressions[parameter.Ordinal], property, source, model) is not { } argument)
            {
                return null;
            }

            arguments.Add(argument);
        }

        return arguments;
    }

    (PublicationArgument, string)? ArgumentOf(ExpressionSyntax expression, IPropertySymbol property, INamedTypeSymbol source, SemanticModel model)
    {
        switch (expression)
        {
            case MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "@event" }, Name: IdentifierNameSyntax name }:
                var read = source.GetMembers(name.Identifier.Text).OfType<IPropertySymbol>().FirstOrDefault(member =>
                    !member.IsStatic && member.DeclaredAccessibility == Accessibility.Public && SymbolEqualityComparer.Default.Equals(member.Type, property.Type));
                return read is null
                    ? null
                    : (new PublicationArgument(property.Name, PublicationValueKind.EventProperty, read.Name), ProjectionPaths.Convert(read.Name)!);

            case ConditionalAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: "previous" }, WhenNotNull: MemberBindingExpressionSyntax { Name.Identifier.Text: var previous } }
                when previous == property.Name:
                return (new PublicationArgument(property.Name, PublicationValueKind.Previous, previous), string.Empty);

            case LiteralExpressionSyntax literal when literal.IsKind(SyntaxKind.StringLiteralExpression) && IsText(property.Type) && IsPlainText(literal.Token.ValueText):
                return (new PublicationArgument(property.Name, PublicationValueKind.Text, literal.Token.ValueText), ProjectionExpressions.Value(literal.Token.ValueText));

            case ObjectCreationExpressionSyntax { ArgumentList.Arguments: [{ Expression: LiteralExpressionSyntax inner }] } concept
                when inner.IsKind(SyntaxKind.StringLiteralExpression) && IsTextConcept(property.Type) && IsPlainText(inner.Token.ValueText) &&
                     SymbolEqualityComparer.Default.Equals(model.GetTypeInfo(concept).Type, property.Type):
                return (new PublicationArgument(property.Name, PublicationValueKind.Text, inner.Token.ValueText, property.Type.ToDisplayString(_qualified)), ProjectionExpressions.Value(inner.Token.ValueText));

            default:
                return null;
        }
    }
}
