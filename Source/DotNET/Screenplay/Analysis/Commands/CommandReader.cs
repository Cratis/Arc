// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis.Policies;
using Cratis.Arc.Screenplay.Analysis.Validation;
using Cratis.Arc.Screenplay.Model;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Analysis.Commands;

/// <summary>
/// Reads the model-bound commands a slice declares.
/// </summary>
/// <param name="properties">The <see cref="PropertyReader"/> reading the input of each command.</param>
/// <param name="produces">The <see cref="ProducesReader"/> reading what each command produces.</param>
/// <param name="validators">The <see cref="ValidatorCatalog"/> holding the rules declared for each command.</param>
/// <param name="paths">The <see cref="SourcePaths"/> rewriting the path of the file each command lives in.</param>
/// <param name="identifiers">The reader resolving the command's event source identity.</param>
/// <remarks>
/// The input of a command is what the record itself declares. The parameters of its handler are infrastructure -
/// injected services and current state - and are never part of what a caller sends, which is exactly the mistake a
/// reflection-based reading of the handler signature makes.
/// </remarks>
public class CommandReader(
    PropertyReader properties,
    ProducesReader produces,
    ValidatorCatalog validators,
    SourcePaths paths,
    CommandIdentifierReader? identifiers)
{
    /// <summary>
    /// The name of the method handling a command.
    /// </summary>
    public const string HandleMethod = "Handle";

    /// <summary>
    /// Initializes a reader without event source identity analysis.
    /// </summary>
    /// <param name="properties">The reader of command properties.</param>
    /// <param name="produces">The reader of command productions.</param>
    /// <param name="validators">The catalog of validators.</param>
    /// <param name="paths">The source paths relative to the project root.</param>
    public CommandReader(PropertyReader properties, ProducesReader produces, ValidatorCatalog validators, SourcePaths paths)
        : this(properties, produces, validators, paths, null)
    {
    }

    /// <summary>Gets the optional reader of authoring-only constructs.</summary>
    public CommandAuthoringReader? Authoring { get; init; }

    /// <summary>
    /// Gets the optional diagnostic sink for concurrency mappings left in code.
    /// </summary>
    public ScreenplayDiagnostics? Diagnostics { get; init; }

    /// <summary>
    /// Gets the semantic models resolving definition names.
    /// </summary>
    internal SemanticModels? Models { get; init; }

    /// <summary>Gets the whole-application proof of anonymous named policies.</summary>
    internal AnonymousPolicyClassification? AnonymousPolicies { get; init; }

    /// <summary>
    /// Determines whether a type is a model-bound command.
    /// </summary>
    /// <param name="type">The type to check.</param>
    /// <returns>True when the type is a command.</returns>
    public static bool IsCommand(ITypeSymbol type) => type.HasAttribute(WellKnownTypeNames.CommandAttribute);

    /// <summary>
    /// Reads a command.
    /// </summary>
    /// <param name="type">The type declaring the command.</param>
    /// <param name="location">Where the command lives, for use in diagnostics.</param>
    /// <returns>The <see cref="CommandModel"/>.</returns>
    public CommandModel Read(INamedTypeSymbol type, string location)
    {
        var handlers = Handlers(type);
        var identifier = identifiers?.Read(type, location);
        var authoring = Authoring?.Read(type, handlers, identifier, location);
        if (validators.RequirementsFor(type) is { Count: > 0 } requirements)
        {
            authoring ??= new();
            authoring = authoring with { Requirements = [.. requirements, .. authoring.Requirements] };
        }

        var request = new ProducesReadRequest(type, location, [], authoring is null ? null : Authoring?.Sources, authoring?.Identifier is not null);
        var productions = produces.ReadWithRoutes(request, handlers, authoring?.Route);
        if (authoring is not null && productions.Route is { } recovered)
        {
            authoring = authoring with { Route = recovered };
        }

        // A handler left as attached code keeps its scope; stated productions replace the code and drop it.
        if (Diagnostics is not null && Models is not null && productions.Productions.Any() && CodeConcurrencyScope.IsStated(handlers, Models))
        {
            CodeConcurrencyScope.Report(Diagnostics, $"{location}.{type.Name}");
        }

        return new(
            type.Name,
            Documentation.SummaryOf(type),
            properties.Read(type),
            AuthorizationReader.Read(type, null, AnonymousPolicies),
            validators.For(type),
            productions.Productions,
            ConcurrencyReader.Read(type, Diagnostics, location) ?? EventSourceReader.ReadConcurrency(type, Models),
            paths.Relative(type.SourceFilePath()),
            EventSourceReader.Read(type, Models))
        {
            DeclaredAt = SourceOrigin.Of(type),
            Identifier = identifier,
            Availability = AvailabilityReader.Read(type),
            Authoring = authoring,
            HasNoFactBehavior = Authoring?.HasNoFactBehavior(handlers, authoring) == true,
            HasAuthoringRoute = type.HasAttribute(WellKnownTypeNames.EventSourceTypeAttribute) || type.HasAttribute(WellKnownTypeNames.EventStreamTypeAttribute)
        };
    }

    /// <summary>
    /// Gets the handler methods a command declares.
    /// </summary>
    /// <param name="type">The type declaring the command.</param>
    /// <returns>The handlers, ordered so that the same command always reads the same way.</returns>
    static IReadOnlyList<IMethodSymbol> Handlers(INamedTypeSymbol type) =>
    [
        .. type.GetMembers(HandleMethod)
            .OfType<IMethodSymbol>()
            .Where(_ => _ is { MethodKind: MethodKind.Ordinary, IsStatic: false })
            .OrderBy(_ => _.ToDisplayString(), StringComparer.Ordinal)
    ];
}
