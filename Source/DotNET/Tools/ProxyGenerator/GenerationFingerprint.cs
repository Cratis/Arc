// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyModel;

namespace Cratis.Arc.ProxyGenerator;

/// <summary>
/// Computes the content fingerprint of proxy generation inputs.
/// </summary>
internal static class GenerationFingerprint
{
    /// <summary>
    /// Computes a fingerprint without loading the input assemblies.
    /// </summary>
    /// <param name="assemblyFile">The target assembly file.</param>
    /// <param name="arguments">The ordered generation arguments, excluding the state file.</param>
    /// <param name="fileHeaderTemplate">The resolved generated file header.</param>
    /// <param name="toolIdentity">An optional override for the generator identity.</param>
    /// <returns>The fingerprint, or null when the inputs cannot be read.</returns>
    internal static string? Compute(string assemblyFile, IEnumerable<string> arguments, string fileHeaderTemplate, string? toolIdentity = null)
    {
        var depsFile = Path.ChangeExtension(assemblyFile, ".deps.json");
        var argumentList = arguments.ToArray();
        if (!File.Exists(assemblyFile) || !File.Exists(depsFile)) return null;

        try
        {
            using var depsStream = File.OpenRead(depsFile);
            using var reader = new DependencyContextJsonReader();
            var context = reader.Read(depsStream);
            if (context is null) return null;

            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Append(hash, "cratis-proxies-state-v3");
            Append(hash, toolIdentity ?? GetToolIdentity());
            Append(hash, RuntimeEnvironment.GetRuntimeDirectory());
            Append(hash, Environment.CurrentDirectory);
            foreach (var argument in argumentList) Append(hash, argument);
            Append(hash, fileHeaderTemplate);
            AppendFile(hash, depsFile);
            var useSourceFiles = argumentList.Contains("--use-source-file-as-output-file", StringComparer.Ordinal);
            AppendManagedAssemblies(hash, context, Path.GetFullPath(assemblyFile), useSourceFiles);
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or FormatException)
        {
            // An unavailable or unreadable input must never produce a cache hit.
            return null;
        }
    }

    static void AppendManagedAssemblies(IncrementalHash hash, DependencyContext context, string assemblyFile, bool useSourceFiles)
    {
        var paths = TypeExtensions.GetRequiredAssemblyPaths(context, Path.GetDirectoryName(assemblyFile)!, assemblyFile);
        foreach (var path in paths.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal))
        {
            AppendAssembly(hash, path);
            if (useSourceFiles) AppendSourceFileMap(hash, path);
            AppendFile(hash, Path.ChangeExtension(path, ".xml"));
        }
    }

    /// <summary>
    /// Appends what an assembly can do, not how it was built, so a build that emits the same code keeps its identity.
    /// An assembly the digest cannot account for is hashed whole, so it can only ever miss, never falsely hit.
    /// </summary>
    /// <param name="hash">The hash to append to.</param>
    /// <param name="path">The assembly file.</param>
    static void AppendAssembly(IncrementalHash hash, string path)
    {
        var digest = ManagedAssemblyDigest.TryCompute(path);
        if (digest is null)
        {
            AppendFile(hash, path);
            return;
        }

        Append(hash, path);
        Append(hash, digest);
    }

    /// <summary>
    /// Appends the type to source file map, the only way symbols influence generation, so line-level churn is not an input.
    /// </summary>
    /// <param name="hash">The hash to append to.</param>
    /// <param name="path">The assembly file.</param>
    static void AppendSourceFileMap(IncrementalHash hash, string path)
    {
        Append(hash, path);
        foreach (var (type, file) in SourceFileResolver.BuildTypeToSourceFileMap(path).OrderBy(_ => _.Key, StringComparer.Ordinal))
        {
            Append(hash, type);
            Append(hash, file);
        }
    }

    static void AppendFile(IncrementalHash hash, string path)
    {
        Append(hash, path);
        if (!File.Exists(path))
        {
            Append(hash, "missing");
            return;
        }

        using var stream = File.OpenRead(path);
        Append(hash, Convert.ToHexString(SHA256.HashData(stream)));
    }

    static void Append(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        hash.AppendData(BitConverter.GetBytes(bytes.Length));
        hash.AppendData(bytes);
    }

    static string GetToolIdentity()
    {
        var assembly = typeof(Generator).Assembly;
        return $"{assembly.ManifestModule.ModuleVersionId}:{assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion}";
    }
}
