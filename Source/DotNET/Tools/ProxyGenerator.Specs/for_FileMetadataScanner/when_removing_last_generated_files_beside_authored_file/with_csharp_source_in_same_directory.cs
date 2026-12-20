// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_FileMetadataScanner.when_removing_last_generated_files_beside_authored_file;

public class with_csharp_source_in_same_directory : Specification
{
    string _root = null!;
    string _feature = null!;
    string _source = null!;
    string _proxy = null!;
    string _barrel = null!;
    int _removed;

    void Establish()
    {
        _root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        _feature = Path.Combine(_root, "Feature");
        Directory.CreateDirectory(_feature);
        _source = Path.Combine(_feature, "Controller.cs");
        _proxy = Path.Combine(_feature, "Proxy.ts");
        _barrel = Path.Combine(_feature, "index.ts");
        File.WriteAllText(_source, "class Controller {}");
        File.WriteAllText(_proxy, string.Empty);
        File.WriteAllText(_barrel, string.Empty);
    }

    void Because() => _removed = FileMetadataScanner.RemoveOrphanedFiles(
        [_proxy],
        new GeneratedOutputScope(_root, _ => { }, new FileSystemGeneratedOutput(), RecordedBarrels: new HashSet<string>(StringComparer.Ordinal) { Path.GetFullPath(_barrel) }));

    [Fact] void should_remove_the_proxy() => _removed.ShouldEqual(1);
    [Fact] void should_remove_the_barrel() => File.Exists(_barrel).ShouldBeFalse();
    [Fact] void should_keep_the_authored_file() => File.Exists(_source).ShouldBeTrue();

    void Destroy() => Directory.Delete(_root, true);
}
