// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_handwritten_barrel_was_merged_into_by_a_successful_run : given.a_previous_generation
{
    const string HandwrittenExport = "export const keep = 1;";
    string _barrel;
    bool _mergedSuccessfully;

    async Task Establish()
    {
        _barrel = Path.Combine(Path.GetDirectoryName(GeneratedFile)!, "index.ts");
        await File.WriteAllTextAsync(_barrel, $"{HandwrittenExport}\n");
        File.Delete(StateFile);

        // A successful run merges its exports into the hand-written barrel and records it as produced.
        var merge = await RunGenerator();
        _mergedSuccessfully = merge.ExitCode == 0 && (await File.ReadAllTextAsync(_barrel)).Contains("DeterministicProxyFirst", StringComparison.Ordinal);
    }

    async Task Because() => Result = await RunGenerator(true, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_have_merged_into_the_barrel() => _mergedSuccessfully.ShouldBeTrue();
    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_removed_proxy() => File.Exists(GeneratedFile).ShouldBeFalse();
    [Fact] void should_keep_the_handwritten_export() => (File.Exists(_barrel) ? File.ReadAllText(_barrel) : string.Empty).ShouldContain(HandwrittenExport);
}
