// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Cratis.Arc.CodeAnalysis;

/// <summary>
/// Analyzer that keeps vertical slices small and self-contained: no service locator (ARC0035), at most six dependencies on a handler (ARC0036) and no HTTP request types (ARC0037).
/// A slice type is a type with a Cratis command or read model attribute, or a reactor, reducer or projection.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public class SliceBoundaryAnalyzer : DiagnosticAnalyzer
{
    const int MaximumDependencies = 6;

    static readonly ImmutableHashSet<string> _serviceLocatorTypes =
    [
        "System.IServiceProvider",
        "Microsoft.Extensions.DependencyInjection.IServiceScopeFactory",
        "Microsoft.Extensions.DependencyInjection.IServiceScope",
        "Microsoft.Extensions.DependencyInjection.IServiceProviderIsService",
    ];

    static readonly ImmutableHashSet<string> _serviceLocatorMethods =
    [
        "GetService",
        "GetServices",
        "GetRequiredService",
        "GetKeyedService",
        "GetRequiredKeyedService",
        "CreateScope",
        "CreateAsyncScope",
    ];

    static readonly ImmutableHashSet<string> _httpTypes =
    [
        "Microsoft.AspNetCore.Http.IHttpContextAccessor",
        "Microsoft.AspNetCore.Http.HttpContext",
        "Microsoft.AspNetCore.Http.HttpRequest",
        "Microsoft.AspNetCore.Http.IHeaderDictionary",
        "Microsoft.AspNetCore.Http.HeaderDictionary",
    ];

    enum Kind
    {
        None = 0,
        Command = 1,
        ReadModel = 2,
        Reactor = 3,
        Other = 4
    }

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
    [
        DiagnosticDescriptors.ARC0035_NoServiceLocatorInSlice,
        DiagnosticDescriptors.ARC0036_TooManyHandlerDependencies,
        DiagnosticDescriptors.ARC0037_NoHttpRequestInSlice,
    ];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeDeclaredType, SyntaxKind.Parameter, SyntaxKind.PropertyDeclaration, SyntaxKind.VariableDeclaration);
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        context.RegisterSymbolAction(AnalyzeDependencies, SymbolKind.NamedType);
    }

    static void AnalyzeDeclaredType(SyntaxNodeAnalysisContext context)
    {
        var typeSyntax = context.Node switch
        {
            ParameterSyntax parameter => parameter.Type,
            PropertyDeclarationSyntax property => property.Type,
            VariableDeclarationSyntax variable => variable.Type,
            _ => null
        };

        if (typeSyntax?.IsVar ?? true)
        {
            return;
        }

        if (context.SemanticModel.GetTypeInfo(typeSyntax, context.CancellationToken).Type is not INamedTypeSymbol type)
        {
            return;
        }

        var name = type.OriginalDefinition.ToDisplayString();
        var isLocator = _serviceLocatorTypes.Contains(name);
        var isHttp = _httpTypes.Contains(name);
        if (!isLocator && !isHttp)
        {
            return;
        }

        if (!IsInSlice(context.Node, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(
            isLocator ? DiagnosticDescriptors.ARC0035_NoServiceLocatorInSlice : DiagnosticDescriptors.ARC0037_NoHttpRequestInSlice,
            typeSyntax.GetLocation(),
            type.Name));
    }

    static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var invocation = (InvocationExpressionSyntax)context.Node;
        var name = invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
            IdentifierNameSyntax identifier => identifier.Identifier.ValueText,
            GenericNameSyntax generic => generic.Identifier.ValueText,
            _ => null
        };

        if (name is null || !_serviceLocatorMethods.Contains(name))
        {
            return;
        }

        if (context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol is not IMethodSymbol method)
        {
            return;
        }

        var containing = method.ContainingType?.ToDisplayString();
        if (containing is not ("Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions" or "System.IServiceProvider" or "Microsoft.Extensions.DependencyInjection.IServiceScopeFactory" or "Microsoft.Extensions.DependencyInjection.IKeyedServiceProvider" or "Microsoft.Extensions.DependencyInjection.ServiceProviderKeyedServiceExtensions" or "Microsoft.Extensions.DependencyInjection.AsyncServiceScope"))
        {
            return;
        }

        if (!IsInSlice(invocation, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.ARC0035_NoServiceLocatorInSlice, invocation.GetLocation(), name));
    }

    static void AnalyzeDependencies(SymbolAnalysisContext context)
    {
        if (context.Symbol is not INamedTypeSymbol type)
        {
            return;
        }

        var kind = SliceKind(type);
        if (kind == Kind.None)
        {
            return;
        }

        foreach (var member in type.GetMembers().OfType<IMethodSymbol>())
        {
            var role = kind switch
            {
                Kind.Command when member.Name == "Handle" && member.DeclaredAccessibility == Accessibility.Public && !member.IsStatic => "Command handler",
                Kind.ReadModel when member.MethodKind == MethodKind.Ordinary && member.IsStatic && member.DeclaredAccessibility == Accessibility.Public && !member.ReturnsVoid => "Query method",
                Kind.Reactor when member.MethodKind == MethodKind.Constructor && !member.IsStatic && !member.IsImplicitlyDeclared => "Reactor constructor",
                _ => null
            };

            if (role is null || member.Locations.FirstOrDefault() is not { IsInSource: true } location)
            {
                continue;
            }

            var count = member.Parameters.Count(IsDependency);
            if (count > MaximumDependencies)
            {
                context.ReportDiagnostic(Diagnostic.Create(DiagnosticDescriptors.ARC0036_TooManyHandlerDependencies, location, role, member.Name == ".ctor" ? type.Name : member.Name, count, MaximumDependencies));
            }
        }
    }

    static bool IsDependency(IParameterSymbol parameter) =>
        !parameter.HasExplicitDefaultValue &&
        !IsData(parameter.Type) &&
        !parameter.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "Cratis.Arc.Commands.ModelBound.GeneratedValueAttribute");

    /// <summary>
    /// Checks for a type that carries data. The registered services are not known here, but a value type (a CancellationToken included),
    /// a string and a record, which every concept is, are never services.
    /// </summary>
    /// <param name="type">The type of a parameter.</param>
    /// <returns>True if the type carries data, false if it can be a service.</returns>
    static bool IsData(ITypeSymbol type) =>
        type.IsValueType ||
        type.IsRecord ||
        type.SpecialType == SpecialType.System_String ||
        type switch
        {
            IArrayTypeSymbol array => IsData(array.ElementType),
            INamedTypeSymbol { IsGenericType: true } collection when IsCollection(collection) => collection.TypeArguments.All(IsData),
            _ => false
        };

    static bool IsCollection(INamedTypeSymbol type) =>
        type.ContainingNamespace.ToDisplayString().StartsWith("System.Collections.", StringComparison.Ordinal);

    static bool IsInSlice(SyntaxNode node, SyntaxNodeAnalysisContext context)
    {
        for (var declaration = node.FirstAncestorOrSelf<TypeDeclarationSyntax>(); declaration is not null; declaration = declaration.Parent?.FirstAncestorOrSelf<TypeDeclarationSyntax>())
        {
            if (context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is INamedTypeSymbol symbol && SliceKind(symbol) != Kind.None)
            {
                return true;
            }
        }

        return false;
    }

    static Kind SliceKind(INamedTypeSymbol type)
    {
        foreach (var attribute in type.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            var @namespace = attributeClass?.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (!@namespace.StartsWith("Cratis.", StringComparison.Ordinal))
            {
                continue;
            }

            if (attributeClass!.Name == "CommandAttribute")
            {
                return Kind.Command;
            }

            if (attributeClass.Name == "ReadModelAttribute")
            {
                return Kind.ReadModel;
            }
        }

        foreach (var @interface in type.AllInterfaces)
        {
            var @namespace = @interface.ContainingNamespace?.ToDisplayString() ?? string.Empty;
            if (!@namespace.StartsWith("Cratis.Chronicle", StringComparison.Ordinal))
            {
                continue;
            }

            switch (@interface.Name)
            {
                case "IReactor":
                    return Kind.Reactor;
                case "IReducerFor":
                case "IProjectionFor":
                    return Kind.Other;
            }
        }

        return Kind.None;
    }
}
