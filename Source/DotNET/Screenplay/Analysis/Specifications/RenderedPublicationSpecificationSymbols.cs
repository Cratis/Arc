// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Specifications;

/// <summary>Proves the framework calls behind the template, especially extension methods whose receiver text is unchanged by rebinding.</summary>
internal static class RenderedPublicationSpecificationSymbols
{
    const string Sequence = "Cratis.Chronicle.EventSequences.IEventSequence";

    static readonly string[] _parseTypes = ["System.Guid", "System.DateOnly", "System.DateTimeOffset"];

    static readonly Dictionary<string, string> _owners = new(StringComparer.Ordinal)
    {
        ["For"] = "NSubstitute.Substitute",
        ["Any"] = "NSubstitute.Arg",
        ["Returns"] = "NSubstitute.SubstituteExtensions",
        ["DidNotReceiveWithAnyArgs"] = "NSubstitute.SubstituteExtensions",
        ["Arg"] = "NSubstitute.Core.CallInfo",
        ["ArgAt"] = "NSubstitute.Core.CallInfo",
        ["ShouldBeTrue"] = "Cratis.Specifications.ShouldEqualityExtensions",
        ["ShouldEqual"] = "Cratis.Specifications.ShouldEqualityExtensions",
        ["GetEventType"] = "Cratis.Chronicle.Events.EventTypeExtensions",
        ["GetEventTypeFor"] = "Cratis.Chronicle.Events.IEventTypes",
        ["GetEventSequence"] = "Cratis.Chronicle.IEventStore",
        ["GetFromSequenceNumber"] = Sequence,
        ["GetForEventSourceIdAndEventTypes"] = Sequence,
        ["Append"] = Sequence,
        ["Add"] = "System.Collections.Generic.List`1",
        ["FromResult"] = "System.Threading.Tasks.Task",
        ["CreateRange"] = "System.Collections.Immutable.ImmutableList",
        ["Where"] = "System.Linq.Enumerable",
        ["Contains"] = "System.Linq.Enumerable"
    };

    /// <summary>Checks the identity of every invocation and test attribute in the scenario.</summary>
    /// <param name="declaration">The scenario class.</param>
    /// <param name="model">The binding model for that class.</param>
    /// <param name="handler">The verified publication handler.</param>
    /// <returns>Whether all symbols match the Stage behavior.</returns>
    internal static bool Match(ClassDeclarationSyntax declaration, SemanticModel model, IMethodSymbol handler) =>
        declaration.DescendantNodes().OfType<AttributeSyntax>().All(attribute =>
            model.GetSymbolInfo(attribute).Symbol is IMethodSymbol constructor && IsExternal(constructor.ContainingType, "Xunit.FactAttribute", model.Compilation)) &&
        declaration.DescendantNodes().OfType<InvocationExpressionSyntax>().All(invocation =>
            model.GetSymbolInfo(invocation).Symbol is IMethodSymbol method && Matches(method, handler, model.Compilation));

    static bool Matches(IMethodSymbol method, IMethodSymbol handler, Compilation compilation)
    {
        var definition = (method.ReducedFrom ?? method).OriginalDefinition;
        if (SymbolEqualityComparer.Default.Equals(method, handler))
        {
            return true;
        }

        if (method.Name == "Parse")
        {
            return _parseTypes.Any(name => IsExternal(definition.ContainingType, name, compilation));
        }

        return _owners.TryGetValue(method.Name, out var owner) && IsExternal(definition.ContainingType, owner, compilation);
    }

    static bool IsExternal(INamedTypeSymbol type, string name, Compilation compilation) =>
        !SymbolEqualityComparer.Default.Equals(type.ContainingAssembly, compilation.Assembly) &&
        SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, compilation.GetTypeByMetadataName(name));
}
