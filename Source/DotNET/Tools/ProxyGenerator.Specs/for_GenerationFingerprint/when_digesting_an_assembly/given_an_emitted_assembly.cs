// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Cratis.Arc.ProxyGenerator.for_GenerationFingerprint.when_digesting_an_assembly;

public class given_an_emitted_assembly : Specification, IDisposable
{
    protected string Folder;
    protected string? Original;
    protected string? Result;

    protected static byte[] Emit(int constant = 20, string method = "Rule", string resource = "rules", Guid? moduleId = null, string symbols = "symbols", bool emptyBody = false)
    {
        var metadata = new MetadataBuilder();
        var code = new BlobBuilder();
        var bodies = new MethodBodyStreamEncoder(code);
        var il = new InstructionEncoder(new BlobBuilder());
        if (!emptyBody) il.LoadConstantI4(constant);
        il.OpCode(ILOpCode.Ret);
        var body = bodies.AddMethodBody(il, maxStack: 1, localVariablesSignature: default, attributes: MethodBodyAttributes.None);
        var signature = new BlobBuilder();
        new BlobEncoder(signature).MethodSignature().Parameters(0, returnType => returnType.Void(), _ => { });

        metadata.AddModule(0, metadata.GetOrAddString("Sample.dll"), metadata.GetOrAddGuid(moduleId ?? Guid.NewGuid()), default, default);
        metadata.AddAssembly(metadata.GetOrAddString("Sample"), new Version(1, 0, 0, 0), default, default, default, AssemblyHashAlgorithm.None);
        metadata.AddTypeDefinition(default, default, metadata.GetOrAddString("<Module>"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        metadata.AddTypeDefinition(TypeAttributes.Public | TypeAttributes.Abstract | TypeAttributes.Sealed, metadata.GetOrAddString("Sample"), metadata.GetOrAddString("Rules"), default, MetadataTokens.FieldDefinitionHandle(1), MetadataTokens.MethodDefinitionHandle(1));
        metadata.AddMethodDefinition(MethodAttributes.Public | MethodAttributes.Static, MethodImplAttributes.IL, metadata.GetOrAddString(method), metadata.GetOrAddBlob(signature), body, default);

        var resources = new BlobBuilder();
        var payload = System.Text.Encoding.UTF8.GetBytes(resource);
        resources.WriteInt32(payload.Length);
        resources.WriteBytes(payload);
        metadata.AddManifestResource(ManifestResourceAttributes.Public, metadata.GetOrAddString("Rules.txt"), default, 0);

        var debug = new DebugDirectoryBuilder();
        debug.AddCodeViewEntry($"{symbols}.pdb", new BlobContentId(Guid.NewGuid(), (uint)symbols.GetHashCode()), 0x0100);
        var image = new ManagedPEBuilder(
            PEHeaderBuilder.CreateLibraryHeader(),
            new MetadataRootBuilder(metadata),
            code,
            managedResources: resources,
            debugDirectoryBuilder: debug,
            deterministicIdProvider: _ => new BlobContentId(Guid.NewGuid(), (uint)Environment.TickCount));
        var output = new BlobBuilder();
        image.Serialize(output);
        return output.ToArray();
    }

    protected string Write(byte[] image)
    {
        var path = Path.Combine(Folder, $"{Guid.NewGuid():N}.dll");
        File.WriteAllBytes(path, image);
        return path;
    }

    void Establish()
    {
        Folder = Path.Combine(Path.GetTempPath(), $"arc-digest-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Folder);
        Original = ManagedAssemblyDigest.TryCompute(Write(Emit()));
    }

    public void Dispose() => Directory.Delete(Folder, true);
}
