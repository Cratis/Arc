// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Arc.ProxyGenerator;
using static Cratis.Arc.ProxyGenerator.PathHelpers;

var mode = new CommandLineMode(args);
if (!mode.TryValidate(out var usageError))
{
    await Console.Error.WriteLineAsync($"error: {usageError}");
    return ProxyGeneratorExitCodes.Error;
}
mode.WriteLine("Cratis Proxy Generator\n");

if (args.Length < 2)
{
    Console.WriteLine("Usage: ");
    Console.WriteLine("  Cratis.ProxyGenerator <assembly> <output-path> [segments-to-skip] [--library-mode] [--skip-output-deletion] [--owns-output-directory] [--skip-command-name-in-route] [--skip-query-name-in-route] [--api-prefix=<prefix>] [--skip-index-generation] [--use-source-file-as-output-file] [--emit-interfaces] [--framework=none|react] [--client-validation=mirrored|server] [--use-proxy-file-suffix] [--project-directory=<path>] [--file-header-base64=<encoded-template>] [--state-file=<path>] [--check] [--validation-report=text|json] [--validation-report-file=<path>] [--assembly-to-package=<Assembly>=<Package>]... [--exclude-type=<FullyQualifiedTypeName>]... [--exclude-namespace=<Pattern>]... [--namespace-root=<Namespace>=<Folder>]... [--type-to-ts=<FullyQualifiedTypeName>=<TsType>[=<Package>]]...");
    return 1;
}
ProxyFramework framework;
bool emitMirroredValidation;
try
{
    framework = FrameworkOption.Parse(args);
    emitMirroredValidation = ClientValidationOption.EmitsMirroredRules(args);
}
catch (ArgumentException exception)
{
    await Console.Error.WriteLineAsync($"error: {exception.Message}");
    return 1;
}
var assemblyFile = Normalize(Path.GetFullPath(args[0]));
var outputPath = Normalize(Path.GetFullPath(args[1]));
var segmentsToSkip = args.Length > 2 && !args[2].StartsWith("--") && int.TryParse(args[2], out var segments) ? segments : 0;
var libraryMode = args.Any(_ => _ == "--library-mode");
var skipOutputDeletion = args.Any(_ => _ == "--skip-output-deletion");
var ownsOutputDirectory = args.Any(_ => _ == "--owns-output-directory");
var skipCommandNameInRoute = args.Any(_ => _ == "--skip-command-name-in-route");
var skipQueryNameInRoute = args.Any(_ => _ == "--skip-query-name-in-route");
var apiPrefixArg = args.FirstOrDefault(_ => _.StartsWith("--api-prefix="));
var apiPrefix = apiPrefixArg is null ? "api" : apiPrefixArg.Split('=')[^1];
var endpointGroupArg = args.FirstOrDefault(_ => _.StartsWith("--endpoint-group=", StringComparison.Ordinal))?["--endpoint-group=".Length..];
var endpointGroup = string.IsNullOrWhiteSpace(endpointGroupArg) ? null : endpointGroupArg;
var skipIndexGeneration = args.Any(_ => _ == "--skip-index-generation");
var useSourceFileAsOutputFile = args.Any(_ => _ == "--use-source-file-as-output-file");
var emitInterfaces = args.Any(_ => _ == "--emit-interfaces");
var useProxyFileSuffix = args.Any(_ => _ == "--use-proxy-file-suffix");
var availabilityManifestPath = args.FirstOrDefault(_ => _.StartsWith("--availability-manifest=", StringComparison.Ordinal))?["--availability-manifest=".Length..];
var availabilityTreePath = args.FirstOrDefault(_ => _.StartsWith("--availability-tree=", StringComparison.Ordinal))?["--availability-tree=".Length..];
var projectDirectory = args.FirstOrDefault(arg => arg.StartsWith("--project-directory=", StringComparison.Ordinal))?["--project-directory=".Length..];
var encodedHeader = args.FirstOrDefault(arg => arg.StartsWith("--file-header-base64=", StringComparison.Ordinal))?["--file-header-base64=".Length..];
var configuredHeader = encodedHeader is null ? null : Encoding.UTF8.GetString(Convert.FromBase64String(encodedHeader));
var fileHeaderTemplate = FileHeader.Resolve(projectDirectory, configuredHeader);

var assemblyPackageMappings = new Dictionary<string, string>();
foreach (var mapping in args.Where(_ => _.StartsWith("--assembly-to-package=")).Select(_ => _["--assembly-to-package=".Length..]))
{
    var separatorIndex = mapping.IndexOf('=');
    if (separatorIndex > 0)
    {
        assemblyPackageMappings[mapping[..separatorIndex]] = mapping[(separatorIndex + 1)..];
    }
}

var excludedTypeNames = args
    .Where(_ => _.StartsWith("--exclude-type="))
    .Select(_ => _["--exclude-type=".Length..])
    .ToList();

var excludedNamespacePatterns = args
    .Where(_ => _.StartsWith("--exclude-namespace="))
    .Select(_ => _["--exclude-namespace=".Length..])
    .ToList();

// A repeatable mapping of a .NET type to the TypeScript type it should cross the wire as, fed from a
// TypeToTsType MSBuild item. Consulted ahead of the generator's built-in map, so it can correct an
// existing mapping as well as declare one the generator has never seen.
var typeMappings = new List<(string TypeName, string TsType, string Package)>();
foreach (var entry in args.Where(_ => _.StartsWith("--type-to-ts=")).Select(_ => _["--type-to-ts=".Length..]))
{
    // Bounded to three parts so an '=' inside the TypeScript type stays part of the type rather than being
    // read as the package separator, the way --assembly-to-package and --namespace-root already slice to the
    // end. An unbounded Split dropped everything past the third field without saying so.
    var parts = entry.Split('=', 3);
    if (parts.Length >= 2 && !string.IsNullOrWhiteSpace(parts[0]) && !string.IsNullOrWhiteSpace(parts[1]))
    {
        typeMappings.Add((parts[0], parts[1], parts.Length > 2 ? parts[2] : string.Empty));
        continue;
    }

    // Named rather than dropped. A mapping that does not apply produces the generator's built-in type instead,
    // which is a plausible-looking result for a declaration that never took effect - the failure is only
    // visible in generated output nobody reads until it is wrong.
    //
    // On stdout, not stderr: the build invokes this through Exec, which treats what arrives on stderr as build
    // errors, so an ignorable entry would fail the build outright. Exec sets ConsoleToMsBuild, so stdout is
    // carried into the build log either way. Routed through the mode so a JSON report on stdout stays parseable.
    mode.WriteLine(
        $"warning: ignoring unusable --type-to-ts entry '{entry}'. Expected <FullyQualifiedTypeName>=<TsType>[=<Package>] with both a type name and a TypeScript type.");
}

var namespaceRoots = new List<(string Namespace, string Folder)>();
foreach (var entry in args.Where(_ => _.StartsWith("--namespace-root=")).Select(_ => _["--namespace-root=".Length..]))
{
    var separatorIndex = entry.IndexOf('=');
    if (separatorIndex > 0)
    {
        namespaceRoots.Add((entry[..separatorIndex], entry[(separatorIndex + 1)..]));
    }
}

mode.WriteLine("\nParameters:");
mode.WriteLine($"Assembly: '{assemblyFile}'");
mode.WriteLine($"Output path: '{outputPath}'");
mode.WriteLine($"Segments to skip: {segmentsToSkip}");
mode.WriteLine($"Library mode: {libraryMode}");
mode.WriteLine($"Skip output deletion: {skipOutputDeletion}");
mode.WriteLine($"Owns output directory: {ownsOutputDirectory}");
mode.WriteLine($"Skip command name in route: {skipCommandNameInRoute}");
mode.WriteLine($"Skip query name in route: {skipQueryNameInRoute}");
mode.WriteLine($"API prefix: {apiPrefix}");
mode.WriteLine($"Endpoint group: {endpointGroup ?? "(default)"}");
mode.WriteLine($"Skip index generation: {skipIndexGeneration}");
mode.WriteLine($"Use source file as output file: {useSourceFileAsOutputFile}");
mode.WriteLine($"Use proxy file suffix: {useProxyFileSuffix}");
if (assemblyPackageMappings.Count > 0)
{
    mode.WriteLine("Assembly-to-package mappings:");
    foreach (var (assembly, package) in assemblyPackageMappings)
    {
        mode.WriteLine($"  {assembly} -> {package}");
    }
}
if (excludedTypeNames.Count > 0)
{
    mode.WriteLine("Excluded types:");
    foreach (var typeName in excludedTypeNames)
    {
        mode.WriteLine($"  {typeName}");
    }
}
if (excludedNamespacePatterns.Count > 0)
{
    mode.WriteLine("Excluded namespace patterns:");
    foreach (var pattern in excludedNamespacePatterns)
    {
        mode.WriteLine($"  {pattern}");
    }
}
if (namespaceRoots.Count > 0)
{
    mode.WriteLine("Namespace roots:");
    foreach (var (ns, folder) in namespaceRoots)
    {
        mode.WriteLine($"  {ns} -> {folder}");
    }
}
mode.WriteLine();

var stateFile = args.FirstOrDefault(arg => arg.StartsWith("--state-file=", StringComparison.Ordinal))?["--state-file=".Length..];
if ((mode.Check || mode.ReportsValidation) && stateFile is not null)
{
    await Console.Error.WriteLineAsync(mode.Check ? "--state-file is ignored in --check mode" : "--state-file is ignored when reporting validation projection");
    stateFile = null;
}
var checkingOutput = mode.Check ? new CheckingGeneratedOutput(outputPath, availabilityTreePath) : null;
var projectionReport = mode.ReportsValidation ? new ValidationProjectionReport() : null;

// All generation switches, including --client-validation, participate in the fingerprint.
var fingerprint = stateFile is null ? null : GenerationFingerprint.Compute(
    assemblyFile,
    args.Where(arg => !arg.StartsWith("--state-file=", StringComparison.Ordinal)),
    fileHeaderTemplate);
var (previousFiles, recordedBarrels) = GenerationStateReader.ReadOwnership(stateFile);
if (stateFile is not null)
{
    if (fingerprint is not null && GenerationState.IsUpToDate(stateFile, fingerprint))
    {
        Console.WriteLine($"  Proxies are up to date; skipping discovery (state: {stateFile})");
        return 0;
    }
    GenerationState.Invalidate(stateFile, previousFiles.Concat(recordedBarrels), recordedBarrels);
}

var hadErrors = false;
var producedFiles = stateFile is null ? null : new List<string>();
var writtenFiles = stateFile is null ? null : new List<string>();
var previousBarrelCount = recordedBarrels.Count;

// A failed run keeps owning what it actually wrote, never the files it merely planned.
void PersistFailure()
{
    if (stateFile is null || writtenFiles is null) return;

    var createdBarrels = recordedBarrels.Count != previousBarrelCount;
    if (writtenFiles.Count > 0 || createdBarrels)
    {
        GenerationState.Invalidate(stateFile, previousFiles.Concat(writtenFiles).Concat(recordedBarrels), recordedBarrels);
    }
}

bool result;
try
{
    using var recording = ValidationProjectionRecorder.BeginReport(projectionReport);
    result = await Generator.GenerateWithFileHeader(
        fileHeaderTemplate,
        assemblyFile,
        outputPath,
        segmentsToSkip,
        mode.WriteLine,
        error =>
        {
            hadErrors = true;
            mode.WriteError(mode.Check || mode.ReportsValidation ? $"error: {error}" : error);
        },
        libraryMode,
        skipOutputDeletion,
        skipCommandNameInRoute,
        skipQueryNameInRoute,
        apiPrefix,
        skipIndexGeneration,
        useSourceFileAsOutputFile,
        assemblyPackageMappings,
        excludedTypeNames,
        excludedNamespacePatterns,
        namespaceRoots,
        typeMappings,
        emitInterfaces,
        useProxyFileSuffix,
        producedFiles,
        endpointGroup,
        framework,
        checkingOutput,
        previousFiles,
        availabilityManifestPath,
        emitMirroredValidation,
        availabilityTreePath,
        ownsOutputDirectory,
        writtenFiles,
        stateFile is null ? null : recordedBarrels);
    if (mode.Check || mode.ReportsValidation)
    {
        return result && !hadErrors ? await mode.Complete(checkingOutput, projectionReport) : ProxyGeneratorExitCodes.Error;
    }
}
catch (Exception exception) when (mode.Check || mode.ReportsValidation || exception is ValidationRulesCouldNotBeExtracted or ValidatorTypesCouldNotBeLoaded or MultipleValidatorsForType)
{
    await Console.Error.WriteLineAsync($"error: {exception.Message}");
    PersistFailure();
    return 1;
}
catch
{
    PersistFailure();
    throw;
}
if (result && !hadErrors && fingerprint is not null && stateFile is not null)
{
    GenerationState.Save(stateFile, fingerprint, producedFiles!, availabilityTreePath, recordedBarrels);
}
else
{
    PersistFailure();
}
return result ? 0 : 1;
