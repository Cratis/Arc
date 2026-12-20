// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_IndexFileManager.when_updating_index_file;

public class with_no_files_and_an_unrecorded_index_with_a_generated_marker : Specification
{
    string _tempDir;
    string _indexPath;

    void Establish()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDir);

        _indexPath = Path.Combine(_tempDir, "index.ts");

        // Write an index.ts that has the generated marker
        var metadata = new GeneratedFileMetadata("SourceA", DateTime.UtcNow, GeneratedFileMetadata.ComputeHash("export * from './FileA';"), true);
        File.WriteAllText(_indexPath, $"{metadata.ToCommentLine()}\nexport * from './FileA';\n");
    }

    void Because() => IndexFileManager.UpdateIndexFile(
        _tempDir,
        new Dictionary<string, GeneratedFileMetadata>(),
        [],
        _ => { },
        _tempDir);

    [Fact] void should_keep_the_unrecorded_index() => File.Exists(_indexPath).ShouldBeTrue();

    void Cleanup()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, true);
        }
    }
}
