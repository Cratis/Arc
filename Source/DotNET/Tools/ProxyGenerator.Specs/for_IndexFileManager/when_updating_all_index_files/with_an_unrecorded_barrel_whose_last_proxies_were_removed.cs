// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_IndexFileManager.when_updating_all_index_files;

public class with_an_unrecorded_barrel_whose_last_proxies_were_removed : Specification
{
    const string Comment = "// Keep this barrel.";
    const string TypedExport = "export * from './Typed';";
    const string ParentExport = "export * from '../shared';";
    const string ExtensionExport = "export * from './Button.js';";

    string _outputPath;
    string _legacyDir;
    string _indexPath;

    void Establish()
    {
        _outputPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _legacyDir = Path.Combine(_outputPath, "legacy");
        Directory.CreateDirectory(_legacyDir);

        // The removed Typed proxy leaves a declaration file the export still resolves to.
        File.WriteAllText(Path.Combine(_legacyDir, "Typed.d.ts"), "export declare class Typed {}");

        _indexPath = Path.Combine(_legacyDir, "index.ts");
        File.WriteAllLines(_indexPath, [Comment, "export * from './Removed';", "export * from './Removed.proxy';", TypedExport, ParentExport, ExtensionExport]);
    }

    void Because() => IndexFileManager.UpdateAllIndexFiles(
        [_legacyDir],
        new Dictionary<string, GeneratedFileMetadata>(),
        [Path.Combine(_legacyDir, "Removed.ts"), Path.Combine(_legacyDir, "Removed.proxy.ts"), Path.Combine(_legacyDir, "Typed.ts")],
        _ => { },
        _outputPath);

    [Fact] void should_keep_the_barrel() => File.Exists(_indexPath).ShouldBeTrue();
    [Fact] void should_prune_only_exports_of_removed_proxies_that_no_longer_resolve() => File.ReadAllLines(_indexPath).ShouldEqual([Comment, TypedExport, ParentExport, ExtensionExport]);

    void Cleanup()
    {
        if (Directory.Exists(_outputPath))
        {
            Directory.Delete(_outputPath, true);
        }
    }
}
