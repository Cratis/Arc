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
/// body including its header, local signature and exception regions, mapped field data, managed resources and
/// the CLR header flags. It leaves out the build stamp, the debug directory (including an embedded PDB), the
/// strong-name signature and the PE layout. A source edit that changes no emitted code, such as a blank line
/// or a comment, therefore keeps the digest. Anything the reader cannot account for (such as unsized mapped
/// field data, native code or linked files) yields no digest so callers fall back to hashing the whole file.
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
            if (!TryAppendMappedFieldData(hash, pe, reader)) return null;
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

    static bool TryAppendMappedFieldData(IncrementalHash hash, PEReader pe, MetadataReader reader)
    {
        var remaining = reader.GetTableRowCount(TableIndex.FieldRva);
        if (remaining == 0) return true;

        foreach (var handle in reader.FieldDefinitions)
        {
            var field = reader.GetFieldDefinition(handle);
            var rva = field.GetRelativeVirtualAddress();
            if (rva == 0) continue;

            var size = GetMappedFieldSize(reader, field);
            var data = pe.GetSectionData(rva);
            if (size <= 0 || size > data.Length) return false;

            Append(hash, BitConverter.GetBytes(MetadataTokens.GetRowNumber(handle)));
            Append(hash, data.GetContent(0, size).AsSpan());
            remaining--;
        }

        // Lookup by field can miss malformed rows, such as duplicate rows or invalid field handles.
        return remaining == 0;
    }

    static int GetMappedFieldSize(MetadataReader reader, FieldDefinition field)
    {
        var signature = reader.GetBlobReader(field.Signature);
        if (signature.ReadSignatureHeader().RawValue != (byte)SignatureKind.Field) return 0;

        // Read the raw type byte to distinguish a value type from a class; ReadSignatureTypeCode folds them together.
        var type = signature.ReadByte();
        var size = type == (byte)SignatureTypeKind.ValueType
            ? GetLocalTypeSize(reader, signature.ReadTypeHandle())
            : GetPrimitiveSize((SignatureTypeCode)type);
        return signature.RemainingBytes == 0 ? size : 0;
    }

    static int GetLocalTypeSize(MetadataReader reader, EntityHandle type)
    {
        // ClassLayout.Size is only a minimum when the type declares fields, so only trust it for field-less blob types
        // such as the compiler's __StaticArrayInitTypeSize=N; anything else falls back to the whole-file hash.
        if (type.Kind != HandleKind.TypeDefinition || type.IsNil || MetadataTokens.GetRowNumber(type) > reader.TypeDefinitions.Count) return 0;
        var definition = reader.GetTypeDefinition((TypeDefinitionHandle)type);
        return definition.GetFields().Count == 0 ? definition.GetLayout().Size : 0;
    }

    static int GetPrimitiveSize(SignatureTypeCode type) => type switch
    {
        SignatureTypeCode.Boolean or SignatureTypeCode.Byte or SignatureTypeCode.SByte => 1,
        SignatureTypeCode.Char or SignatureTypeCode.Int16 or SignatureTypeCode.UInt16 => 2,
        SignatureTypeCode.Int32 or SignatureTypeCode.UInt32 or SignatureTypeCode.Single => 4,
        SignatureTypeCode.Int64 or SignatureTypeCode.UInt64 or SignatureTypeCode.Double => 8,
        _ => 0
    };

    static void AppendResources(IncrementalHash hash, PEReader pe, CorHeader cor)
    {
        var directory = cor.ResourcesDirectory;
        var resources = directory.Size == 0 ? [] : pe.GetSectionData(directory.RelativeVirtualAddress).GetContent(0, directory.Size).ToArray();
        Append(hash, resources);
    }

    static void Append(IncrementalHash hash, ReadOnlySpan<byte> value)
    {
        hash.AppendData(BitConverter.GetBytes(value.Length));
        hash.AppendData(value);
    }
}
