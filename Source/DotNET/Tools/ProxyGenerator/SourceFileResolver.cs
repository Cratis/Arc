// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Cratis.Arc.ProxyGenerator;

/// <summary>
/// Resolves the source C# file name for types using PDB debug information.
/// </summary>
public static class SourceFileResolver
{
    static readonly char[] _invalidFileNameCharacters = Path.GetInvalidFileNameChars();

    /// <summary>
    /// Builds a map from type full name to the source C# file name (without extension).
    /// </summary>
    /// <param name="assemblyPath">Path to the assembly file.</param>
    /// <returns>A read-only dictionary mapping type full names to source file names.</returns>
    /// <remarks>
    /// Only types with at least one method that carries PDB sequence-point information are mapped. A type
    /// without methods of its own - an enum, most notably - has no debug information to derive a source
    /// file from and is deliberately left out of the result rather than guessed from sibling types in the
    /// same namespace. Which siblings happen to retain resolvable debug information can differ between a
    /// Debug and a Release compilation of the same source, so a namespace-based guess would make the
    /// output shape depend on build configuration. Callers treat an unmapped type as belonging in its own
    /// output file, which is both deterministic and mirrors the source layout.
    /// </remarks>
    public static IReadOnlyDictionary<string, string> BuildTypeToSourceFileMap(string assemblyPath) =>
        BuildTypeToSourceFileMap(assemblyPath, null);

    /// <summary>Builds the source file map and reports names that cannot be used for grouping.</summary>
    /// <param name="assemblyPath">Path to the assembly file.</param>
    /// <param name="message">Optional logger for warnings.</param>
    /// <returns>The safe source file names by type full name.</returns>
    internal static IReadOnlyDictionary<string, string> BuildTypeToSourceFileMap(string assemblyPath, Action<string>? message)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);

        if (!File.Exists(assemblyPath))
        {
            return result;
        }

        try
        {
            using var assemblyStream = File.OpenRead(assemblyPath);
            using var peReader = new PEReader(assemblyStream);

            using var debugProvider = OpenDebugInformation(peReader, assemblyPath);
            if (debugProvider is null)
            {
                return result;
            }

            ReadTypeSourceFiles(peReader.GetMetadataReader(), debugProvider.GetMetadataReader(), result, message);
        }
        catch
        {
            // PDB reading failed - return empty result
        }

        return result;
    }

    static MetadataReaderProvider? OpenDebugInformation(PEReader peReader, string assemblyPath)
    {
        var embeddedPdbEntry = peReader.ReadDebugDirectory().FirstOrDefault(d => d.Type == DebugDirectoryEntryType.EmbeddedPortablePdb);
        if (embeddedPdbEntry.Type == DebugDirectoryEntryType.EmbeddedPortablePdb)
        {
            return peReader.ReadEmbeddedPortablePdbDebugDirectoryData(embeddedPdbEntry);
        }

        var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
        return File.Exists(pdbPath)
            ? MetadataReaderProvider.FromPortablePdbImage(ImmutableArray.Create(File.ReadAllBytes(pdbPath)))
            : null;
    }

    static void ReadTypeSourceFiles(MetadataReader assemblyReader, MetadataReader debugReader, Dictionary<string, string> result, Action<string>? message)
    {
        foreach (var handle in assemblyReader.TypeDefinitions)
        {
            var type = assemblyReader.GetTypeDefinition(handle);
            var fileName = FindSourceFileName(debugReader, type);
            if (fileName is null)
            {
                continue;
            }

            var fileStem = GetSafeFileStem(fileName);
            if (fileStem is null)
            {
                message?.Invoke("  Warning: Skipping an unsafe source file name and using the default proxy file name.");
                continue;
            }

            var typeNamespace = assemblyReader.GetString(type.Namespace);
            var typeName = assemblyReader.GetString(type.Name);
            var fullName = string.IsNullOrEmpty(typeNamespace) ? typeName : $"{typeNamespace}.{typeName}";
            result[fullName] = fileStem;
        }
    }

    static string? FindSourceFileName(MetadataReader debugReader, TypeDefinition typeDef)
    {
        foreach (var methodHandle in typeDef.GetMethods())
        {
            try
            {
                var debugInfoHandle = methodHandle.ToDebugInformationHandle();
                var methodDebugInfo = debugReader.GetMethodDebugInformation(debugInfoHandle);
                if (!methodDebugInfo.Document.IsNil)
                {
                    var document = debugReader.GetDocument(methodDebugInfo.Document);
                    return GetDocumentFileName(debugReader, document.Name);
                }
            }
            catch
            {
                // Some methods may not have debug info.
            }
        }

        return null;
    }

    static string GetDocumentFileName(MetadataReader debugReader, DocumentNameBlobHandle name)
    {
        // A Portable PDB document name contains a separator byte followed by blob handles for the path parts.
        var parts = debugReader.GetBlobReader(name);
        parts.ReadByte();
        BlobHandle fileName = default;
        while (parts.RemainingBytes > 0)
        {
            fileName = parts.ReadBlobHandle();
        }

        var fileNameBlob = debugReader.GetBlobReader(fileName);
        return fileNameBlob.ReadUTF8(fileNameBlob.Length);
    }

    static string? GetSafeFileStem(string fileName)
    {
        if (!TypeScriptModuleSpecifier.CanWriteSingleQuoted(fileName))
        {
            return null;
        }

        if (fileName.Contains('"') || fileName.IndexOfAny(_invalidFileNameCharacters) >= 0)
        {
            return null;
        }

        var stem = Path.GetFileNameWithoutExtension(fileName);
        return stem.Length == 0 || string.Equals(stem, ".", StringComparison.Ordinal) || string.Equals(stem, "..", StringComparison.Ordinal)
            ? null
            : stem;
    }
}
