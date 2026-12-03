// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;

namespace Cratis.Arc.ProxyGenerator;

/// <summary>
/// Computes an identity of what a managed assembly can do, ignoring how it was built.
/// </summary>
/// <remarks>
/// The digest covers the metadata (tables and heaps, with only the module version id masked), every method
/// body including its header, local signature and exception regions, the managed resources and the CLR header
/// flags. It leaves out the build stamp, the debug directory (including an embedded PDB), the strong-name
/// signature and the PE layout. A source edit that changes no emitted code, such as a blank line or a comment,
/// therefore keeps the digest, while any change to a type, member or method body changes it. Anything the
/// reader cannot account for (mapped field data, native code, linked files) yields no digest so callers fall
/// back to hashing the whole file.
/// </remarks>
internal static class ManagedAssemblyDigest
{
    const int GuidSize = 16;

    /// <summary>
    /// Computes the digest of a managed assembly.
    /// </summary>
    /// <param name="path">The assembly file.</param>
    /// <returns>The digest, or null when the file is not a managed assembly this reader fully understands.</returns>
    internal static string? TryCompute(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata || pe.PEHeaders.CorHeader is not { } cor) return null;

            var reader = pe.GetMetadataReader();
            if (!IsFullyUnderstood(reader, cor)) return null;

            var module = reader.GetModuleDefinition();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            Append(hash, BitConverter.GetBytes((int)pe.PEHeaders.CoffHeader.Machine));
            Append(hash, BitConverter.GetBytes((int)cor.Flags));
            Append(hash, BitConverter.GetBytes(cor.EntryPointTokenOrRelativeVirtualAddress));
            AppendMetadata(hash, pe, reader, module);
            AppendMethodBodies(hash, pe, reader);
            AppendResources(hash, pe, cor);
            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or BadImageFormatException or InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }

    static bool IsFullyUnderstood(MetadataReader reader, CorHeader cor) =>
        HasOnlyManagedContent(reader, cor) && HasUnsharedModuleId(reader.GetModuleDefinition());

    static bool HasOnlyManagedContent(MetadataReader reader, CorHeader cor) =>
        cor.Flags.HasFlag(CorFlags.ILOnly) &&
        reader.GetTableRowCount(TableIndex.FieldRva) == 0 &&
        reader.AssemblyFiles.Count == 0 &&
        new[] { cor.ManagedNativeHeaderDirectory, cor.VtableFixupsDirectory, cor.ExportAddressTableJumpsDirectory }.All(_ => _.Size == 0);

    static bool HasUnsharedModuleId(ModuleDefinition module) =>
        !module.Mvid.IsNil && module.Mvid != module.GenerationId && module.Mvid != module.BaseGenerationId;

    static void AppendMetadata(IncrementalHash hash, PEReader pe, MetadataReader reader, ModuleDefinition module)
    {
        var metadata = pe.GetMetadata().GetContent().ToArray();
        var mvidOffset = reader.GetHeapMetadataOffset(HeapIndex.Guid) + (GuidSize * (MetadataTokens.GetHeapOffset(module.Mvid) - 1));
        Array.Clear(metadata, mvidOffset, GuidSize);
        Append(hash, metadata);
    }

    static void AppendMethodBodies(IncrementalHash hash, PEReader pe, MetadataReader reader)
    {
        foreach (var handle in reader.MethodDefinitions)
        {
            var rva = reader.GetMethodDefinition(handle).RelativeVirtualAddress;
            if (rva == 0) continue;

            var size = pe.GetMethodBody(rva).Size;
            var body = pe.GetSectionData(rva).GetContent(0, size);
            Append(hash, BitConverter.GetBytes(MetadataTokens.GetRowNumber(handle)));
            Append(hash, body.ToArray());
        }
    }

    static void AppendResources(IncrementalHash hash, PEReader pe, CorHeader cor)
    {
        var directory = cor.ResourcesDirectory;
        var resources = directory.Size == 0 ? [] : pe.GetSectionData(directory.RelativeVirtualAddress).GetContent(0, directory.Size).ToArray();
        Append(hash, resources);
    }

    static void Append(IncrementalHash hash, byte[] value)
    {
        hash.AppendData(BitConverter.GetBytes(value.Length));
        hash.AppendData(value);
    }
}
