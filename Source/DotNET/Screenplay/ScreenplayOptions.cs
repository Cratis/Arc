// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Semantics;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay;

/// <summary>
/// Represents the options a Screenplay document is generated with.
/// </summary>
public record ScreenplayOptions
{
    /// <summary>
    /// The name used for the domain and module when nothing else can be resolved.
    /// </summary>
    public const string DefaultName = "Application";

    /// <summary>
    /// Gets the choice for scenarios that state personal or secret data.
    /// </summary>
    /// <remarks>When null, generation keeps its default behavior. Generated documents can contain marked values.</remarks>
    public MarkedScenarioValues? MarkedScenarioValues { get; init; }

    /// <summary>
    /// Gets the name of the domain the generated document belongs to.
    /// </summary>
    /// <remarks>
    /// Defaults to the name of the assembly being analyzed.
    /// </remarks>
    public string? Domain { get; init; }

    /// <summary>
    /// Gets the name of the module every discovered feature is placed within.
    /// </summary>
    /// <remarks>
    /// Defaults to the same value as <see cref="Domain"/>.
    /// </remarks>
    public string? Module { get; init; }

    /// <summary>
    /// Gets the number of leading namespace segments to skip when arranging slices into features.
    /// </summary>
    /// <remarks>
    /// Defaults to zero. Regardless of this value, a leading segment matching the module name is always dropped so
    /// that the module is never repeated as a feature.
    /// </remarks>
    public int? SegmentsToSkip { get; init; }

    /// <summary>
    /// Gets a value indicating whether the modules of the document are taken from the outermost namespace segment of
    /// each slice rather than from one name.
    /// </summary>
    /// <remarks>
    /// Resolved rather than configured. It is reached when nothing named a module and no single assembly names the
    /// application, which is how an application written as several projects arrives. The reasoning that leaves the
    /// domain unnamed there holds for the module too: none of the projects is the application, so one module would
    /// carry a name that belongs to nobody and would gather every project under it. The namespaces already say what
    /// the modules are. Naming a module still collapses the document into that one, which is the way to ask for it.
    /// <para>
    /// It is decided where the options resolve and carried from there, so the emission half reads the decision the
    /// entry point made rather than working one out again from a module that is empty because of that decision -
    /// which would fill the module in from the domain and hand back a document of one module after all.
    /// </para>
    /// </remarks>
    public bool ModulesFromNamespaceRoots { get; init; }

    /// <summary>
    /// Gets a value indicating whether additional authoring-only constructs are emitted.
    /// </summary>
    /// <remarks>
    /// Defaults to false. Legacy handler references remain available in either mode. Additional enabled constructs
    /// compile as authoring syntax but block executable binding with PLAY0268.
    /// </remarks>
    public bool AuthoringOnlyConstructs { get; init; }

    /// <summary>
    /// Gets the maximum executable model version whose admitted constructs are emitted.
    /// </summary>
    /// <remarks>
    /// Defaults to null, admitting the latest supported constructs. A cap below v5 withholds keyed read-model absence
    /// scenarios. A cap below v7 keeps commands in their legacy
    /// form without generated values or responses. A cap below v14 withholds equality query filters. A cap below
    /// v22 keeps legacy per-fact reaction batches and withholds batches requiring atomic appends. A cap below v84
    /// withholds toolbar items that open a declared screen as a dialog, which stay reported as SP0077. Earlier
    /// executable constructs and authoring-only admission limitations are unchanged; the cap does not guarantee
    /// that a document binds.
    /// </remarks>
    public SemanticVersion? MaximumExecutableModelVersion { get; init; }

    /// <summary>
    /// Gets the application projects allowed to contribute unused local declarations when project roles are known.
    /// </summary>
    internal IReadOnlySet<Compilation>? DeclarationCompilations { get; init; }

    /// <summary>
    /// Gets a value indicating whether every value has been filled in already.
    /// </summary>
    /// <remarks>
    /// Carried so that the options themselves say whether they have been resolved, rather than every reader working
    /// it out from the values it happens to look at.
    /// </remarks>
    private bool Resolved { get; init; }

    /// <summary>
    /// Resolves the options with every value filled in.
    /// </summary>
    /// <param name="fallbackName">The name to use for the domain when none is configured.</param>
    /// <returns>The resolved options.</returns>
    /// <remarks>
    /// Options resolve once, at whichever entry point sees them first, and every later call answers with the same
    /// options rather than resolving them again. What a name falls back to is a question only an entry point can
    /// answer - the assembly being analyzed when a generation asked for the document, the domain of the model when a
    /// host emitted one it already had - and a generation passes through both halves, so without this the emission
    /// half would resolve a second time against a fallback the analysis half never saw. The two answers agree today,
    /// which is the only reason nothing showed; agreeing is not something either half promises the other.
    /// </remarks>
    public ScreenplayOptions WithDefaults(string? fallbackName)
    {
        if (Resolved)
        {
            return this;
        }

        var domain = Coalesce(Domain, Coalesce(fallbackName, DefaultName));
        var fromNamespaceRoots = ModulesFromNamespaceRoots ||
            (string.IsNullOrWhiteSpace(Module) && string.IsNullOrWhiteSpace(fallbackName));

        return this with
        {
            Domain = domain,
            Module = fromNamespaceRoots ? null : Coalesce(Module, domain),
            SegmentsToSkip = SegmentsToSkip ?? 0,
            ModulesFromNamespaceRoots = fromNamespaceRoots,
            Resolved = true
        };
    }

    /// <summary>
    /// Determines whether a project may contribute unused local declarations.
    /// </summary>
    /// <param name="compilation">The project being considered for declaration recovery.</param>
    /// <returns>True for application projects, or when the caller supplied no project roles.</returns>
    internal bool IncludesDeclarationsFrom(Compilation compilation) => DeclarationCompilations?.Contains(compilation) ?? true;

    /// <summary>
    /// Gets the first of two values that carries content.
    /// </summary>
    /// <param name="value">The preferred value.</param>
    /// <param name="fallback">The value to fall back to.</param>
    /// <returns>The resolved value.</returns>
    static string Coalesce(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;
}
