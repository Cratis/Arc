// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_checking_generated_proxies;

// Check mode reads no generation state, so no barrel is recorded and generation keeps the export:
// it may be handwritten and resolve to a module the generator does not track.
public class and_an_unrecorded_index_has_an_export_to_a_missing_file : given.a_generated_output
{
    string _index;
    void Establish()
    {
        _index = Directory.GetFiles(OutputPath, "index.ts", SearchOption.AllDirectories)[0];
        File.AppendAllText(_index, "export * from './MissingFile';\n");
    }

    async Task Because() => await RunCheck();

    [Fact] void should_not_report_the_index_as_changed() => Result.Output.ShouldNotContain($"changed: {Path.GetRelativePath(OutputPath, _index).Replace('\\', '/')}");
    [Fact] void should_find_no_drift() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_not_mutate_the_tree() => VerifyUnchanged();
}
