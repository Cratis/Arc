// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Types;
using Cratis.Arc.Screenplay.Emission;
using Cratis.Arc.Screenplay.Emission.Naming;
using Cratis.Arc.Screenplay.Emission.Types;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>Joins Stage's typed declaration metadata to the event source definitions in the same assembly.</summary>
internal static class StageEventSourceDeclarations
{
    const string IdentifierKey = "Cratis.Screenplay.EventSourceIdentifierType";
    const string StreamIdKey = "Cratis.Screenplay.StreamIdType";
    const string PartsKey = "Cratis.Screenplay.StreamIdParts";
    const string PartTypesKey = "Cratis.Screenplay.StreamIdPartTypes";

    static readonly HashSet<string> _keys = new([IdentifierKey, StreamIdKey, PartsKey, PartTypesKey], StringComparer.Ordinal);

    /// <summary>Reads explicitly described event sources independently of command mappings.</summary>
    /// <param name="whole">The application's compilations and symbol registries.</param>
    /// <param name="catalogs">The source definitions from each compilation, in the same order.</param>
    /// <param name="options">The selected analysis mode and application projects.</param>
    /// <returns>The event source declarations.</returns>
    internal static EventSourceDeclaration[] Read(WholeApplication whole, IReadOnlyList<ArtifactCatalog> catalogs, ScreenplayOptions options)
    {
        if (!whole.ExecutableRoutes && !options.AuthoringOnlyConstructs)
        {
            return [];
        }

        return whole.Compilations.Zip(catalogs)
            .Where(project => options.IncludesDeclarationsFrom(project.First))
            .SelectMany(project => ReadProject(project.First, project.Second, whole)).ToArray();
    }

    /// <summary>Reads the rendered declarations for a source from its own project metadata.</summary>
    /// <param name="definition">The source owning the selected stream.</param>
    /// <param name="compilation">The handler compilation carrying the rendered metadata.</param>
    /// <param name="models">The models resolving source declarations.</param>
    /// <param name="types">The type registry binding identity metadata.</param>
    /// <returns>The source declaration or null when the metadata is missing or ambiguous.</returns>
    internal static EventSourceDeclaration? ReadDefinition(INamedTypeSymbol definition, Compilation compilation, SemanticModels models, TypeRegistry types)
    {
        if (!SymbolEqualityComparer.Default.Equals(definition.ContainingAssembly, compilation.Assembly) || definition.ContainingNamespace.Name != "EventSources")
        {
            return null;
        }

        var stored = EventSourceNames.StoredSource(definition);
        var rows = ReadRows(compilation).ToLookup(row => row.Fields[0], StringComparer.Ordinal);
        return rows.Contains(stored) ? ReadSource(definition, rows[stored], stored, models, types) : null;
    }

    static IEnumerable<EventSourceDeclaration> ReadProject(Compilation compilation, ArtifactCatalog catalog, WholeApplication whole)
    {
        var metadata = ReadRows(compilation).ToLookup(row => row.Fields[0], StringComparer.Ordinal);
        if (metadata.Count == 0)
        {
            yield break;
        }

        var definitions = catalog.Types.Where(type => type.FindInterface("Cratis.Chronicle.EventSources.IEventSource") is not null &&
            type.GetAttribute(WellKnownTypeNames.EventSourceDefinitionAttribute)?.GetArgument(0) is string)
            .ToLookup(EventSourceNames.StoredSource, StringComparer.Ordinal);
        foreach (var rows in metadata)
        {
            if (definitions[rows.Key].ToList() is [var definition] && ReadSource(definition, rows, rows.Key, whole.Models, whole.Types) is { } source)
            {
                yield return source;
            }
        }
    }

    static EventSourceDeclaration? ReadSource(INamedTypeSymbol definition, IEnumerable<Row> rows, string stored, SemanticModels models, TypeRegistry types)
    {
        var source = EventSourceReader.SourceNameOf(definition, models);
        if (!CanDeclareName(source, stored, "Default"))
        {
            return null;
        }

        var identifiers = rows.Where(row => row.Key == IdentifierKey).ToList();
        var identifier = identifiers is [{ Fields: [_, var type] } identifierRow] ? Bind(type, identifierRow, types, streamId: false) : null;
        if (identifiers.Count > 0 && identifier is null)
        {
            return null;
        }

        var streams = ReadStreams(definition, rows, models, types);
        return identifier is not null || streams.Any(HasDeclaredKey) ? new(new(source, null, stored, null), identifier, streams) : null;
    }

    static CommandRouteModel[] ReadStreams(INamedTypeSymbol definition, IEnumerable<Row> rows, SemanticModels models, TypeRegistry types)
    {
        var byStoredName = rows.Where(row => row.Key != IdentifierKey && row.Fields.Length >= 2).ToLookup(row => row.Fields[1], StringComparer.Ordinal);

        return definition.GetAttributes(WellKnownTypeNames.EventStreamDefinitionAttribute)
            .Select(attribute => attribute.GetArgument(0)).OfType<string>().Distinct(StringComparer.Ordinal)
            .Select(stored => ReadStream(definition, stored, byStoredName[stored].ToArray(), models, types)).OfType<CommandRouteModel>()
            .GroupBy(stream => stream.Stream, StringComparer.Ordinal).Where(group => group.Count() == 1).Select(group => group.Single()).ToArray();
    }

    static bool CanDeclareName(string name, string stored, string reserved) => name != reserved && stored != reserved &&
        EventSourceNames.IdentityName(name) && EventSourceNames.Portable(stored);

    static bool HasDeclaredKey(CommandRouteModel stream) => stream.StreamIdType is not null || stream.StreamIdParts.Count > 0;

    static CommandRouteModel? ReadStream(INamedTypeSymbol definition, string stored, Row[] rows, SemanticModels models, TypeRegistry types)
    {
        if (EventSourceReader.ReadStoredDefinition(definition, stored, models) is not { Stream: { } name } binding || !CanDeclareName(name, stored, "All"))
        {
            return null;
        }

        var stream = new CommandRouteModel(binding.Source, name, null, null, null) { StoredSource = binding.StoredSource, StoredStream = stored };
        if (rows.Length == 0)
        {
            return stream;
        }
        if (rows is [{ Fields: [_, _, var scalar] } row] && row.Key == StreamIdKey)
        {
            return Bind(scalar, row, types, streamId: true) is { } type ? stream with { StreamIdType = type } : null;
        }

        return ReadParts(rows, types) is { } parts ? stream with { StreamIdParts = parts } : null;
    }

    static List<CommandStreamIdPartModel>? ReadParts(Row[] rows, TypeRegistry types)
    {
        if (rows.UniqueRow(PartsKey) is not { Fields: [_, _, .. var names] } || rows.UniqueRow(PartTypesKey) is not { Fields: [_, _, .. var rendered] } typeRow)
        {
            return null;
        }
        if (rows.Length != 2 || !ValidParts(names, rendered))
        {
            return null;
        }

        var parts = new List<CommandStreamIdPartModel>(names.Length);
        foreach (var (name, type) in names.Zip(rendered))
        {
            if (Bind(type, typeRow, types, streamId: true) is not { } bound)
            {
                return null;
            }

            // Declarations carry only the part's type and name, never a command mapping.
            parts.Add(new(name, bound, new LiteralSource(null)));
        }

        return parts;
    }

    static bool ValidParts(string[] names, string[] types) => names.Length >= 2 && names.Length == types.Length &&
        names.All(ScreenplayIdentifier.IsBareIdentifier) && names.Select(new ScreenplayNaming().ToPropertyName).Distinct(StringComparer.Ordinal).Count() == names.Length;

    static Row? UniqueRow(this Row[] rows, string key) => rows.Where(row => row.Key == key).ToList() is [var row] ? row : null;

    static TypeReferenceModel? Bind(string rendered, Row row, TypeRegistry types, bool streamId)
    {
        var syntax = SyntaxFactory.ParseTypeName(rendered);
        if (!IsRenderedType(syntax, rendered))
        {
            return null;
        }

        var bound = row.Model.GetSpeculativeTypeInfo(row.Position, syntax, SpeculativeBindingOption.BindAsTypeOrNamespace).Type;
        if (bound is not INamedTypeSymbol { TypeKind: not TypeKind.Error, Name.Length: > 1, NullableAnnotation: not NullableAnnotation.Annotated } named || !AcceptsType(named, streamId))
        {
            return null;
        }

        return types.WouldResolveTo(named) ? types.Resolve(named) : null;
    }

    static bool IsRenderedType(TypeSyntax syntax, string rendered) => !syntax.ContainsDiagnostics && syntax.ToString() == rendered &&
        (syntax is PredefinedTypeSyntax || (syntax is NameSyntax && rendered.StartsWith("global::", StringComparison.Ordinal)));

    static bool AcceptsType(INamedTypeSymbol symbol, bool streamId)
    {
        var backing = symbol.FindBase(WellKnownTypeNames.ConceptAs)?.TypeArguments.FirstOrDefault();
        if (!streamId)
        {
            return symbol.TypeKind == TypeKind.Enum || ((backing ?? symbol) is INamedTypeSymbol scalar && ScreenplayPrimitiveTypes.TryResolve(scalar.FullMetadataName(), out _));
        }

        return ProductionValues.Portable(symbol) && (backing is not null || symbol.SpecialType is not (SpecialType.System_Int32 or SpecialType.System_Int64));
    }

    static IEnumerable<Row> ReadRows(Compilation compilation)
    {
        var metadataType = compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly.GetTypeByMetadataName("System.Reflection.AssemblyMetadataAttribute");
        if (metadataType is null)
        {
            yield break;
        }

        foreach (var attribute in compilation.Assembly.GetAttributes().Where(attribute => SymbolEqualityComparer.Default.Equals(metadataType, attribute.AttributeClass)))
        {
            if (attribute.ConstructorArguments is [{ Value: string key }, { Value: string value }] && _keys.Contains(key) &&
                attribute.ApplicationSyntaxReference is { } reference)
            {
                yield return new(key, value.Split('|').Select(Decode).ToArray(), compilation.GetSemanticModel(reference.SyntaxTree), reference.Span.Start);
            }
        }
    }

    static string Decode(string field) => field.Replace("%7C", "|", StringComparison.Ordinal).Replace("%25", "%", StringComparison.Ordinal);

    sealed record Row(string Key, string[] Fields, SemanticModel Model, int Position);
}
