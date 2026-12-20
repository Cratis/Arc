// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_IndexFileManager.when_updating_all_index_files;

public class with_an_unrecorded_barrel_that_still_has_proxies : Specification
{
    string _outputPath;
    string _indexPath;
    string _proxyPath;
    string _content;

    void Establish()
    {
        _outputPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_outputPath);

        _proxyPath = Path.Combine(_outputPath, "RegisterFacility.ts");
        File.WriteAllText(_proxyPath, "export class RegisterFacility {}");
        File.WriteAllText(Path.Combine(_outputPath, "manual.js"), "export const manual = true;");
        _indexPath = Path.Combine(_outputPath, "index.ts");
        File.WriteAllLines(_indexPath, ["export * from './manual';", "export * from './Removed';"]);
    }

    void Because()
    {
        IndexFileManager.UpdateAllIndexFiles(
            [_outputPath],
            new Dictionary<string, GeneratedFileMetadata>
            {
                [_proxyPath] = new("RegisterFacility", DateTime.UtcNow, GeneratedFileMetadata.ComputeHash(string.Empty), true),
            },
            [Path.Combine(_outputPath, "Removed.ts")],
            _ => { },
            _outputPath);
        _content = File.ReadAllText(_indexPath);
    }

    [Fact] void should_keep_the_handwritten_export() => _content.ShouldContain("export * from './manual';");
    [Fact] void should_add_the_proxy_export() => _content.ShouldContain("export * from './RegisterFacility';");
    [Fact] void should_prune_the_removed_proxy_export() => _content.ShouldNotContain("export * from './Removed';");

    void Cleanup()
    {
        if (Directory.Exists(_outputPath))
        {
            Directory.Delete(_outputPath, true);
        }
    }
}
