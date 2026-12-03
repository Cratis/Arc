// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_IndexFileManager.when_updating_index_file;

public class with_an_unsafe_export_name : Specification
{
    [Theory]
    [InlineData("Source'Name")]
    [InlineData("Source\\Name")]
    [InlineData("Source\nName")]
    [InlineData("Source\u0001Name")]
    [InlineData("Source\u2028Name")]
    void should_write_only_the_safe_export(string unsafeName)
    {
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var metadata = new GeneratedFileMetadata("Source", DateTime.UtcNow, GeneratedFileMetadata.ComputeHash(""), true);
            var files = new Dictionary<string, GeneratedFileMetadata>
            {
                [Path.Combine(directory.FullName, "Ordinary.ts")] = metadata
            };
            var indexPath = Path.Combine(directory.FullName, "index.ts");
            if (unsafeName.Contains('\\'))
            {
                // A backslash cannot be represented in a generated file's basename on Windows.
                File.WriteAllText(indexPath, $"export * from '{unsafeName}';");
            }
            else
            {
                files[Path.Combine(directory.FullName, $"{unsafeName}.ts")] = metadata;
            }

            IndexFileManager.UpdateIndexFile(directory.FullName, files, [], _ => { }, directory.FullName).ShouldBeTrue();

            File.ReadAllLines(indexPath).ShouldContainOnly("export * from './Ordinary';");
        }
        finally
        {
            directory.Delete(true);
        }
    }
}
