// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;
using Cratis.Arc.Screenplay.Embedded.Build.Generators;
using Cratis.Arc.Screenplay.Embedded.Generation;
using Cratis.Screenplay.Semantics;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MarkedValuesChoice = Cratis.Arc.Screenplay.MarkedScenarioValues;

namespace Cratis.Arc.Screenplay.Embedded.Build;

/// <summary>
/// Generates the Screenplay documents a project embeds, as part of building it.
/// </summary>
/// <remarks>
/// A source generator cannot add a manifest resource, and a step that ran after the build would have to rewrite an
/// assembly that was already produced, signed and consumed. So the documents are generated from the same inputs
/// the C# compiler is about to be given, before resource names are prepared, and the compiler embeds them the way
/// it embeds every other resource of the project.
/// <para>
/// The task answers false the moment anything was reported as an error, and writes nothing in that case. An
/// assembly that shipped with a document the Screenplay compiler rejects would turn a build problem into a runtime
/// one, which is the outcome this exists to make impossible.
/// </para>
/// </remarks>
public class GenerateEmbeddedScreenplayDocuments : Microsoft.Build.Utilities.Task
{
    /// <summary>
    /// Gets or sets the files being compiled.
    /// </summary>
    [Required]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "MSBuild requires item-list task parameters to use ITaskItem arrays.")]
    public ITaskItem[] Sources { get; set; } = [];

    /// <summary>
    /// Gets or sets the assemblies being referenced, including their <c>Aliases</c> metadata.
    /// </summary>
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "MSBuild requires item-list task parameters to use ITaskItem arrays.")]
    public ITaskItem[] References { get; set; } = [];

    /// <summary>
    /// Gets or sets the analyzers and source generators passed to the compiler.
    /// </summary>
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "MSBuild requires item-list task parameters to use ITaskItem arrays.")]
    public ITaskItem[] Analyzers { get; set; } = [];

    /// <summary>
    /// Gets or sets additional files passed to source generators.
    /// </summary>
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "MSBuild requires item-list task parameters to use ITaskItem arrays.")]
    public ITaskItem[] AdditionalFiles { get; set; } = [];

    /// <summary>
    /// Gets or sets the compiler's analyzer configuration files.
    /// </summary>
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "MSBuild requires item-list task parameters to use ITaskItem arrays.")]
    public ITaskItem[] AnalyzerConfigFiles { get; set; } = [];

    /// <summary>
    /// Gets or sets the preprocessor symbols the source is compiled with.
    /// </summary>
    public string? DefineConstants { get; set; }

    /// <summary>
    /// Gets or sets the language version the source is compiled with.
    /// </summary>
    public string? LanguageVersion { get; set; }

    /// <summary>
    /// Gets or sets the effective MSBuild compiler features.
    /// </summary>
    public string? Features { get; set; }

    /// <summary>
    /// Gets or sets the namespaces allowed to declare interceptors, separated by semicolons.
    /// </summary>
    public string? InterceptorsNamespaces { get; set; }

    /// <summary>
    /// Gets or sets the legacy interceptor namespaces, added to <see cref="InterceptorsNamespaces"/>.
    /// </summary>
    public string? InterceptorsPreviewNamespaces { get; set; }

    /// <summary>
    /// Gets or sets the compiler output type, including executable projects with top-level statements.
    /// </summary>
    public string? OutputType { get; set; }

    /// <summary>
    /// Gets or sets the name of the assembly being built.
    /// </summary>
    [Required]
    public string AssemblyName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the namespace the document hierarchy is resolved relative to.
    /// </summary>
    /// <remarks>
    /// Defaults to <see cref="AssemblyName"/>, which is what the SDK defaults the project property to.
    /// </remarks>
    public string? RootNamespace { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether authoring-only constructs are emitted.
    /// </summary>
    public bool AuthoringOnlyConstructs { get; set; }

    /// <summary>
    /// Gets or sets the executable model version cap in canonical form, such as 6.0, or empty for no cap.
    /// </summary>
    public string? MaximumExecutableModelVersion { get; set; }

    /// <summary>
    /// Gets or sets whether to leave out or keep scenarios that state marked values.
    /// </summary>
    public string? MarkedScenarioValues { get; set; }

    /// <summary>
    /// Gets or sets the directory the generated files are written to.
    /// </summary>
    [Required]
    public string OutputPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the consuming SDK's compiler directory, used only when its compiler is newer.
    /// </summary>
    public string? SdkCompilerDirectory { get; set; }

    /// <summary>
    /// Gets the files to embed, each carrying the logical name it is embedded under.
    /// </summary>
    [Output]
    [SuppressMessage("Performance", "CA1819:Properties should not return arrays", Justification = "MSBuild requires item-list task outputs to use ITaskItem arrays.")]
    public ITaskItem[] Documents { get; private set; } = [];

    /// <inheritdoc/>
    public override bool Execute()
    {
        try
        {
            var isolatedResult = SdkCompilerTask.Execute(this, out var documents);
            if (isolatedResult.HasValue)
            {
                Documents = documents;

                return isolatedResult.Value;
            }

            return Generate();
        }
        catch (Exception exception)
        {
            Log.LogErrorFromException(exception, showStackTrace: true, showDetail: true, file: null);

            return false;
        }
    }

    /// <summary>
    /// Turns a written file into the item the build embeds.
    /// </summary>
    /// <param name="file">The file to embed.</param>
    /// <returns>The <see cref="ITaskItem"/>.</returns>
    static ITaskItem ToItem(EmbeddedResourceFile file)
    {
        var item = new TaskItem(file.Path);
        item.SetMetadata("LogicalName", file.LogicalName);
        item.SetMetadata("ManifestResourceName", file.LogicalName);
        item.SetMetadata("Type", "Non-Resx");

        return item;
    }

    /// <summary>
    /// Gets the warnings a later build that reuses this generation reports again.
    /// </summary>
    /// <param name="compilerDiagnostics">What running the source generators reported.</param>
    /// <param name="screenplayDiagnostics">What generating the documents reported.</param>
    /// <returns>The warnings, in the order they were reported.</returns>
    static List<ReplayableWarning> RememberableWarnings(IEnumerable<Microsoft.CodeAnalysis.Diagnostic> compilerDiagnostics, IEnumerable<ScreenplayDiagnostic> screenplayDiagnostics)
    {
        var warnings = new List<ReplayableWarning>();
        foreach (var diagnostic in compilerDiagnostics)
        {
            if (BuildDiagnosticReporter.TryRemember(diagnostic, out var warning))
            {
                warnings.Add(warning);
            }
        }

        foreach (var diagnostic in screenplayDiagnostics)
        {
            if (BuildDiagnosticReporter.TryRemember(diagnostic, out var warning))
            {
                warnings.Add(warning);
            }
        }

        return warnings;
    }

    /// <summary>
    /// Gets the fingerprint of everything the documents are generated from.
    /// </summary>
    /// <param name="references">The reference paths and their aliases.</param>
    /// <returns>The <see cref="GenerationFingerprint"/>.</returns>
    GenerationFingerprint Fingerprint(IEnumerable<(string Path, string Aliases)> references) =>
        new GenerationFingerprint()
            .WithGeneratorAt(typeof(GenerateEmbeddedScreenplayDocuments).Assembly.Location)
            .WithCompiler(typeof(Microsoft.CodeAnalysis.Compilation).Assembly.GetName())
            .WithSetting(nameof(AssemblyName), AssemblyName)
            .WithSetting(nameof(RootNamespace), RootNamespace)
            .WithSetting(nameof(DefineConstants), DefineConstants)
            .WithSetting(nameof(LanguageVersion), LanguageVersion)
            .WithSetting(nameof(Features), Features)
            .WithSetting(nameof(InterceptorsNamespaces), InterceptorsNamespaces)
            .WithSetting(nameof(InterceptorsPreviewNamespaces), InterceptorsPreviewNamespaces)
            .WithSetting(nameof(OutputType), OutputType)
            .WithSetting(nameof(AuthoringOnlyConstructs), AuthoringOnlyConstructs.ToString())
            .WithSetting(nameof(MaximumExecutableModelVersion), MaximumExecutableModelVersion)
            .WithSetting(nameof(MarkedScenarioValues), MarkedScenarioValues)
            .WithFiles(nameof(Sources), Sources.Select(_ => _.GetMetadata("FullPath")))
            .WithFiles(nameof(References), references.Select(_ => _.Path))
            .WithReferenceAliases(references)
            .WithFiles(nameof(Analyzers), Analyzers.Select(_ => _.GetMetadata("FullPath")))
            .WithSiblingAssembliesOf(nameof(Analyzers), Analyzers.Select(_ => _.GetMetadata("FullPath")))
            .WithFiles(nameof(AdditionalFiles), AdditionalFiles.Select(_ => _.GetMetadata("FullPath")))
            .WithFiles(nameof(AnalyzerConfigFiles), AnalyzerConfigFiles.Select(_ => _.GetMetadata("FullPath")));

    Microsoft.CodeAnalysis.Compilation CreateCompilation(IEnumerable<(string Path, string Aliases)> references) =>
        SourceCompilation.CreateWithReferenceAliases(AssemblyName, Sources.Select(_ => _.GetMetadata("FullPath")), references, new()
        {
            DefineConstants = DefineConstants,
            LanguageVersion = LanguageVersion,
            OutputType = OutputType,
            Features = Features,
            InterceptorsNamespaces = InterceptorsNamespaces,
            InterceptorsPreviewNamespaces = InterceptorsPreviewNamespaces
        });

    MarkedValuesChoice? ParseMarkedValues()
    {
        var choice = MarkedScenarioValues?.Trim();
        if (string.IsNullOrEmpty(choice))
        {
            return null;
        }

        if (string.Equals(choice, nameof(MarkedValuesChoice.LeaveOut), StringComparison.OrdinalIgnoreCase))
        {
            return MarkedValuesChoice.LeaveOut;
        }

        if (string.Equals(choice, nameof(MarkedValuesChoice.Keep), StringComparison.OrdinalIgnoreCase))
        {
            return MarkedValuesChoice.Keep;
        }

        Log.LogError("CratisEmbeddedScreenplayMarkedScenarioValues must be LeaveOut or Keep.");
        return null;
    }

    /// <summary>
    /// Generates the documents and writes them.
    /// </summary>
    /// <returns>True when every document was generated and written, false otherwise.</returns>
    bool Generate()
    {
        SemanticVersion? maximumVersion = null;
        if (!string.IsNullOrWhiteSpace(MaximumExecutableModelVersion))
        {
            if (!SemanticVersion.TryParse(MaximumExecutableModelVersion, out var parsed))
            {
                Log.LogError("CratisEmbeddedScreenplayMaximumExecutableModelVersion must be a supported executable model version in canonical major.minor form (for example '6.0'); received '{0}'.", MaximumExecutableModelVersion);

                return false;
            }

            maximumVersion = parsed;
        }

        var markedValues = ParseMarkedValues();
        if (Log.HasLoggedErrors)
        {
            return false;
        }

        var references = References.Select(_ => (Path: _.GetMetadata("FullPath"), Aliases: _.GetMetadata("Aliases"))).ToArray();
        var fingerprint = Fingerprint(references).ToString();
        if (ReusableGeneration.TryReuse(OutputPath, fingerprint, out var reused, out var remembered))
        {
            var replay = new BuildDiagnosticReporter(Log);
            foreach (var warning in remembered)
            {
                replay.Report(warning);
            }

            // A warning the build promotes to an error fails the build like the first report did, and the outputs
            // of a build that failed are not published. What was remembered stays: it is still what these inputs produce.
            if (Log.HasLoggedErrors)
            {
                return false;
            }

            Documents = [.. reused.Select(ToItem)];

            Log.LogMessage(
                MessageImportance.Normal,
                "Nothing {0} embeds Screenplay documents from changed, so the {1} it embedded before are reused.",
                AssemblyName,
                reused.Count);

            return true;
        }

        ReusableGeneration.Forget(OutputPath);

        var compilation = CreateCompilation(references);

        var generated = CompilationGenerators.Run(
            compilation,
            Analyzers.Select(_ => _.GetMetadata("FullPath")),
            AdditionalFiles.Select(_ => _.GetMetadata("FullPath")),
            AnalyzerConfigFiles.Select(_ => _.GetMetadata("FullPath")));
        var reporter = new BuildDiagnosticReporter(Log);
        foreach (var diagnostic in generated.Diagnostics)
        {
            reporter.Report(diagnostic);
        }

        if (Log.HasLoggedErrors)
        {
            return false;
        }

        var generation = new EmbeddedDocumentGenerator().Generate(generated.Compilation, new(AssemblyName, RootNamespace)
        {
            AuthoringOnlyConstructs = AuthoringOnlyConstructs,
            MaximumExecutableModelVersion = maximumVersion,
            MarkedScenarioValues = markedValues
        });
        foreach (var diagnostic in generation.Diagnostics)
        {
            reporter.Report(diagnostic);
        }

        if (!generation.IsSuccess || Log.HasLoggedErrors)
        {
            return false;
        }

        var files = GeneratedFiles.Write(OutputPath, generation);

        var warnings = RememberableWarnings(generated.Diagnostics, generation.Diagnostics);
        ReusableGeneration.Remember(OutputPath, fingerprint, files, warnings);

        Documents = [.. files.Select(ToItem)];

        Log.LogMessage(
            MessageImportance.Normal,
            "Embedded {0} Screenplay document(s) for {1}.",
            generation.Documents.Count,
            AssemblyName);

        return true;
    }
}
