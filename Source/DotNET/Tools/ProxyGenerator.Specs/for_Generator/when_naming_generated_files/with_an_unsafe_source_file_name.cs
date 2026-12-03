// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Cratis.Arc.ProxyGenerator.Specs.ProxyFileSuffixFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_naming_generated_files;

public class with_an_unsafe_source_file_name : Specification
{
    [Theory]
    [InlineData("Source'Name")]
    [InlineData("Source\\Name")]
    [InlineData("Source\nName")]
    [InlineData("Source\u0001Name")]
    [InlineData("Source\u2028Name")]
    async Task should_use_the_type_name_only_for_the_unsafe_source_file(string unsafeName)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var fixture = typeof(ProxySuffixLine).Assembly;
            var assemblyPath = Path.Combine(directory.FullName, Path.GetFileName(fixture.Location));
            File.Copy(fixture.Location, assemblyPath);
            File.Copy(Path.ChangeExtension(fixture.Location, ".deps.json"), Path.ChangeExtension(assemblyPath, ".deps.json"));
            WriteSourceFilePdb(assemblyPath, unsafeName);
            var outputPath = Path.Combine(directory.FullName, "generated");
            var excludedTypes = fixture.GetTypes()
                .Where(type => type != typeof(ProxySuffixLine) && type != typeof(ProxySuffixOrder))
                .Select(type => $"--exclude-type={type.FullName}");

            var result = await ToolProcess.Run(assemblyPath, outputPath, ["0", "--library-mode", "--use-source-file-as-output-file", .. excludedTypes]);

            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException($"Generator exited with {result.ExitCode}: {result.Error}{result.Output}");
            }

            Directory.GetFiles(outputPath, "*.ts", SearchOption.AllDirectories)
                .Select(Path.GetFileName)
                .ShouldContainOnly("Checkout.ts", "ProxySuffixLine.ts", "index.ts");
            var checkout = Directory.GetFiles(outputPath, "Checkout.ts", SearchOption.AllDirectories).Single();
            (await File.ReadAllTextAsync(checkout, TestContext.Current.CancellationToken)).ShouldContain("from './ProxySuffixLine'");
        }
        finally
        {
            directory.Delete(true);
        }
    }

    static void WriteSourceFilePdb(string assemblyPath, string unsafeName)
    {
        using var reader = new PEReader(File.OpenRead(assemblyPath));
        var assembly = reader.GetMetadataReader();
        var pdb = new MetadataBuilder();
        var documents = new Dictionary<string, DocumentHandle>(StringComparer.Ordinal)
        {
            [nameof(ProxySuffixLine)] = AddDocument(pdb, unsafeName),
            [nameof(ProxySuffixOrder)] = AddDocument(pdb, "Checkout")
        };
        foreach (var handle in assembly.TypeDefinitions)
        {
            var type = assembly.GetTypeDefinition(handle);
            var document = documents.GetValueOrDefault(assembly.GetString(type.Name));
            foreach (var _ in type.GetMethods())
            {
                pdb.AddMethodDebugInformation(document, default);
            }
        }

        var rowCounts = new int[MetadataTokens.TableCount];
        foreach (var table in Enum.GetValues<TableIndex>())
        {
            rowCounts[(int)table] = assembly.GetTableRowCount(table);
        }

        var content = new BlobBuilder();
        new PortablePdbBuilder(pdb, ImmutableArray.Create(rowCounts), default).Serialize(content);
        using var stream = File.Create(Path.ChangeExtension(assemblyPath, ".pdb"));
        content.WriteContentTo(stream);
    }

    static DocumentHandle AddDocument(MetadataBuilder pdb, string name) =>
        pdb.AddDocument(pdb.GetOrAddDocumentName($"/fixtures/source/{name}.cs"), default, default, default);
}
