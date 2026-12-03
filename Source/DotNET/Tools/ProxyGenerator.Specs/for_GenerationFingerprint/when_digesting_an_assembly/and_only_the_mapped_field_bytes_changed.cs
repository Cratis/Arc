// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Cratis.Arc.ProxyGenerator.for_GenerationFingerprint.when_digesting_an_assembly;

public class and_only_the_mapped_field_bytes_changed : given_an_emitted_assembly
{
    string? _originalFieldDigest;
    string? _changedFieldDigest;
    string? _nativeSizedFieldDigest;

    static byte[] EmitMappedField(ulong value, PrimitiveTypeCode fieldType)
    {
        var metadata = new MetadataBuilder();
        metadata.AddModule(0, metadata.GetOrAddString("Sample.dll"), metadata.GetOrAddGuid(Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Sample"), new Version(1, 0, 0, 0), default, default, default, AssemblyHashAlgorithm.None);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));

        var signature = new BlobBuilder();
        new BlobEncoder(signature).FieldSignature().PrimitiveType(fieldType);
        var field = metadata.AddFieldDefinition(FieldAttributes.Static | FieldAttributes.HasFieldRVA, metadata.GetOrAddString("Data"), metadata.GetOrAddBlob(signature));
        metadata.AddFieldRelativeVirtualAddress(field, 0);

        var fieldData = new BlobBuilder();
        fieldData.WriteUInt64(value);
        var image = new ManagedPEBuilder(PEHeaderBuilder.CreateLibraryHeader(), new MetadataRootBuilder(metadata), new BlobBuilder(), mappedFieldData: fieldData);
        var output = new BlobBuilder();
        image.Serialize(output);
        return output.ToArray();
    }

    void Establish() => _originalFieldDigest = ManagedAssemblyDigest.TryCompute(Write(EmitMappedField(0x0100000000000000, PrimitiveTypeCode.UInt64)));

    void Because()
    {
        _changedFieldDigest = ManagedAssemblyDigest.TryCompute(Write(EmitMappedField(0x0200000000000000, PrimitiveTypeCode.UInt64)));
        _nativeSizedFieldDigest = ManagedAssemblyDigest.TryCompute(Write(EmitMappedField(0, PrimitiveTypeCode.IntPtr)));
    }

    [Fact] void should_compute_a_digest_for_a_fixed_width_field() => _originalFieldDigest.ShouldNotBeNull();
    [Fact] void should_compute_a_digest_after_a_mapped_data_edit() => _changedFieldDigest.ShouldNotBeNull();
    [Fact] void should_change_the_digest_after_a_mapped_data_edit() => _changedFieldDigest.ShouldNotEqual(_originalFieldDigest);
    [Fact] void should_not_compute_a_digest_for_a_platform_dependent_field_size() => _nativeSizedFieldDigest.ShouldBeNull();
}
