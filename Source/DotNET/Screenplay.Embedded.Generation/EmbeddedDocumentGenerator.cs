// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Analysis;
using Cratis.Arc.Screenplay.Emission;
using Cratis.Arc.Screenplay.Emission.Validation;
using Cratis.Arc.Screenplay.Model;
using Cratis.Arc.Screenplay.Verification;
using Microsoft.CodeAnalysis;

namespace Cratis.Arc.Screenplay.Embedded.Generation;

/// <summary>
/// Represents an implementation of <see cref="IEmbeddedDocumentGenerator"/>.
/// </summary>
/// <param name="analyzer">The <see cref="IApplicationModelAnalyzer"/> recovering the model from the source.</param>
/// <param name="emitter">The <see cref="IScreenplayEmitter"/> turning each scope of the model into a document.</param>
/// <param name="verifier">The <see cref="IScreenplayVerifier"/> every generated document is read back with.</param>
/// <remarks>
/// The three halves of the existing generator are reused as they are. The source is analyzed once - analyzing it
/// per document would be the same work repeated and could recover different models for the same application - and
/// every document is emitted from a narrowed view of that one model and then read back with the compiler the
/// language ships. Only the final assembly document is bound: it holds the whole application, whereas scoped
/// documents have symbolic imports the executable binder does not admit. Nothing is embedded that the Screenplay
/// compiler has not accepted.
/// </remarks>
public class EmbeddedDocumentGenerator(
    IApplicationModelAnalyzer analyzer,
    IScreenplayEmitter emitter,
    IScreenplayVerifier verifier) : IEmbeddedDocumentGenerator
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EmbeddedDocumentGenerator"/> class with everything wired up.
    /// </summary>
    public EmbeddedDocumentGenerator()
        : this(new ApplicationModelAnalyzer(), new ScreenplayEmitter(), new ScreenplayVerifier())
    {
    }

    /// <inheritdoc/>
    public EmbeddedDocumentGeneration Generate(Compilation compilation, EmbeddedDocumentOptions options) =>
        Generate([compilation], options);

    /// <inheritdoc/>
    public EmbeddedDocumentGeneration Generate(IReadOnlyList<Compilation> compilations, EmbeddedDocumentOptions options)
    {
        ArgumentNullException.ThrowIfNull(compilations);

        var resolved = options.Resolve();
        var analysis = analyzer.Analyze(compilations, ScreenplayOptionsFor(DocumentScopes.Root(resolved), resolved));

        return Generate(analysis.Model, resolved, analysis.Diagnostics);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A diagnostic about the model itself - a slice that declares nothing, a projection that cannot be expressed -
    /// is reported once however many documents hold that part of the application. Repeating it per document would
    /// say the same defect exists several times, which is the opposite of what the reader needs from a build log.
    /// A diagnostic naming a document, such as one the Screenplay compiler rejected, names its own scope and so
    /// stays distinct.
    /// </remarks>
    public EmbeddedDocumentGeneration Generate(
        ApplicationModel model,
        EmbeddedDocumentOptions options,
        IEnumerable<ScreenplayDiagnostic> analyzed)
    {
        var resolved = options.Resolve();
        var reported = analyzed as IReadOnlyList<ScreenplayDiagnostic> ?? [.. analyzed];
        var diagnostics = new ScreenplayDiagnostics();
        diagnostics.AddRange(reported);

        var verify = !SourceDidNotCompile(reported);

        // Concepts belong to the whole application, even in documents without their exercised carrier commands.
        model = new ExecutableValidationRules(diagnostics).Apply(model);
        var scopes = DocumentScopes.Of(model, resolved);

        // Admit the assembly before starting children so a refused assembly cannot leave arranged or verified
        // fragments behind. Reuse its result; independent child scopes still run side by side in scope order.
        var refusals = reported.Where(IsAnonymousRefusal).ToArray();
        var root = Produce(model, scopes[0], scopes, resolved, verify, refusals);
        var produced = root.EmissionDiagnostics.Any(IsAnonymousRefusal)
            ? scopes.Select(scope => new ProducedDocument(scope, string.Empty, root.EmissionDiagnostics, null)).ToList()
            : scopes.Skip(1).AsParallel().AsOrdered()
                .Select(scope => Produce(model, scope, scopes, resolved, verify, refusals))
                .AsSequential().Prepend(root).ToList();

        var documents = new List<GeneratedDocument>();
        foreach (var document in produced)
        {
            diagnostics.AddRange(document.EmissionDiagnostics);

            ReportDocumentThatDoesNotCompile(document, diagnostics, resolved.AuthoringOnlyConstructs);
            documents.Add(new(document.Scope.Document, document.Source));
        }

        return new(documents, [.. diagnostics.All.Distinct()]);
    }

    static bool IsAnonymousRefusal(ScreenplayDiagnostic diagnostic) =>
        diagnostic.Severity == ScreenplayDiagnosticSeverity.Error &&
        (diagnostic.Code == ScreenplayDiagnosticCodes.AnonymousAuthorizationNotRepresentable ||
         diagnostic.Code == ScreenplayDiagnosticCodes.AmbiguousAnonymousPolicyRegistration);

    /// <summary>
    /// Gets the options one scope of the model is emitted with.
    /// </summary>
    /// <param name="scope">The scope of the document.</param>
    /// <param name="options">The resolved options the documents are generated with.</param>
    /// <returns>The resolved <see cref="ScreenplayOptions"/>.</returns>
    static ScreenplayOptions ScreenplayOptionsFor(DocumentScope scope, EmbeddedDocumentOptions options) =>
        new ScreenplayOptions
        {
            Domain = options.AssemblyName,
            Module = scope.ModuleName,
            SegmentsToSkip = scope.SegmentsToSkip,
            AuthoringOnlyConstructs = options.AuthoringOnlyConstructs,
            MaximumExecutableModelVersion = options.MaximumExecutableModelVersion,
            MarkedScenarioValues = options.MarkedScenarioValues
        }.WithDefaults(options.AssemblyName);

    /// <summary>
    /// Gets a value indicating whether the source the model was recovered from did not compile.
    /// </summary>
    /// <param name="diagnostics">What recovering the model reported.</param>
    /// <returns>True when nothing recovered can be trusted, false otherwise.</returns>
    /// <remarks>
    /// A model recovered from symbols the C# compiler never accepted describes an application that does not exist,
    /// so a document the Screenplay compiler rejects is the consequence already reported rather than a second
    /// defect - the same bargain the existing generator strikes, and for the same reason.
    /// </remarks>
    static bool SourceDidNotCompile(IEnumerable<ScreenplayDiagnostic> diagnostics) =>
        diagnostics.Any(_ =>
            _.Code == ScreenplayDiagnosticCodes.SourceDidNotCompile &&
            _.Severity == ScreenplayDiagnosticSeverity.Error);

    /// <summary>
    /// Reports what reading back the document of one scope found.
    /// </summary>
    /// <param name="document">The printed document and its scope.</param>
    /// <param name="diagnostics">The diagnostics to report to.</param>
    /// <param name="authoringOnlyConstructs">Whether additional authoring-only constructs were requested.</param>
    /// <remarks>
    /// Embedding a document nobody can open is worse than failing the build, because the failure then surfaces in
    /// an application rather than in the build that produced it. Every document is read back, including the ones
    /// scoping narrows. Binding defects in the whole-application document are Information here so a generator
    /// limitation cannot break a consumer's build; the end-to-end gate rejects SP0056 regardless of severity.
    /// </remarks>
    static void ReportDocumentThatDoesNotCompile(ProducedDocument document, ScreenplayDiagnostics diagnostics, bool authoringOnlyConstructs)
    {
        if (document.Verification is not { } verification)
        {
            return;
        }

        var scope = document.Scope;
        if (verification.Compiles)
        {
            foreach (var error in verification.UnexpectedBindingErrors(authoringOnlyConstructs))
            {
                var detail = GeneratedDocumentDiagnostic.WithheldText(document.Source, error) ?? $"{error.Code}: '{error.Message}' on line {error.Location.Line}, column {error.Location.Column}";
                diagnostics.Information(
                    ScreenplayDiagnosticCodes.DocumentDidNotBind,
                    $"The generated document for '{scope.Id}' did not bind - {detail}. That is the generator being wrong rather than anything the source declared, and the document is returned as it stands so the line can be read",
                    scope.Namespace);
            }

            return;
        }

        var first = verification.Errors[0];

        var firstDetail = GeneratedDocumentDiagnostic.WithheldText(document.Source, first) ?? $"'{first.Message}' on line {first.Location.Line}";
        diagnostics.Error(
            ScreenplayDiagnosticCodes.DocumentDidNotCompile,
            $"The generated document for '{scope.Id}' did not compile - {verification.Errors.Count} error(s), the first being {firstDetail}. That is the generator being wrong rather than anything the source declared, and nothing is embedded that the Screenplay compiler has not accepted",
            scope.Namespace);
    }

    /// <summary>
    /// Emits the document of one scope and, when asked, reads it back with the Screenplay compiler.
    /// </summary>
    /// <param name="model">The model of the whole application.</param>
    /// <param name="scope">The scope of the document.</param>
    /// <param name="scopes">Every scope the application is split into.</param>
    /// <param name="options">The resolved options the documents are generated with.</param>
    /// <param name="verify">Whether the document is read back.</param>
    /// <param name="refusals">Explicit refusal errors already reported during analysis.</param>
    /// <returns>The <see cref="ProducedDocument"/>.</returns>
    ProducedDocument Produce(
        ApplicationModel model,
        DocumentScope scope,
        IReadOnlyList<DocumentScope> scopes,
        EmbeddedDocumentOptions options,
        bool verify,
        ScreenplayDiagnostic[] refusals)
    {
        var documentOptions = ScreenplayOptionsFor(scope, options);
        var emission = emitter.Emit(ScopedApplicationModel.For(model, scope, documentOptions), documentOptions);
        var emissionDiagnostics = emission.Diagnostics;
        if (refusals.Length > 0)
        {
            emissionDiagnostics = [.. emissionDiagnostics.Concat(refusals).Distinct()];
        }

        if (emissionDiagnostics.Any(IsAnonymousRefusal))
        {
            return new(scope, string.Empty, emissionDiagnostics, null);
        }

        if (scope.Kind == EmbeddedDocumentKind.Assembly && emission.Application is not null)
        {
            emission = AssemblyDocumentArrangement.Apply(emission, scopes);
        }

        // Scoped documents contain subsets of the assembly document and symbolic imports that ESM v1 cannot bind,
        // so they are compiled independently but semantically verified through the final assembly document.
        var verification = verify
            ? scope.Kind == EmbeddedDocumentKind.Assembly
                ? verifier.Verify(emission.Source)
                : verifier.VerifySyntax(emission.Source)
            : null;

        return new(scope, emission.Source, emissionDiagnostics, verification);
    }

    /// <summary>
    /// Represents the document of one scope along with what producing it reported.
    /// </summary>
    /// <param name="Scope">The scope the document describes.</param>
    /// <param name="Source">The printed document.</param>
    /// <param name="EmissionDiagnostics">What emitting the document reported.</param>
    /// <param name="Verification">What reading the document back found, or null when it was not read back.</param>
    sealed record ProducedDocument(
        DocumentScope Scope,
        string Source,
        IReadOnlyList<ScreenplayDiagnostic> EmissionDiagnostics,
        ScreenplayVerification? Verification);
}
