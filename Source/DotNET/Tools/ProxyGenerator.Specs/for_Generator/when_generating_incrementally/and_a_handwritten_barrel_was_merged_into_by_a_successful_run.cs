// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.ProxyFileSuffixFixture;
using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_handwritten_barrel_was_merged_into_by_a_successful_run : given.a_previous_generation
{
    const string HandwrittenComment = "// Handwritten barrel documentation.";
    string _barrel;
    bool _mergedSuccessfully;

    async Task Establish()
    {
        File.Delete(StateFile);
        UseSourceFileAsOutputFile = false;
        AlsoIncluded = [typeof(ProxySuffixOrder)];

        // A successful run merges the proxy export into the barrel without creating the barrel.
        _barrel = Path.Combine(OutputPath, "Cratis", "Arc", "ProxyGenerator", "Specs", "ProxyFileSuffixFixture", "index.ts");
        Directory.CreateDirectory(Path.GetDirectoryName(_barrel)!);
        await File.WriteAllTextAsync(_barrel, $"{HandwrittenComment}\n");
        var merge = await RunGenerator(true);
        _mergedSuccessfully = merge.ExitCode == 0 && (await File.ReadAllTextAsync(_barrel)).Contains("export * from './ProxySuffixOrder';", StringComparison.Ordinal);
        AlsoIncluded = [];
    }

    async Task Because() => Result = await RunGenerator(true, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_have_merged_into_the_barrel() => _mergedSuccessfully.ShouldBeTrue();
    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_removed_proxy() => File.Exists(Path.Combine(Path.GetDirectoryName(_barrel)!, "ProxySuffixOrder.ts")).ShouldBeFalse();
    [Fact] void should_keep_the_handwritten_comment() => (File.Exists(_barrel) ? File.ReadAllText(_barrel) : string.Empty).ShouldContain(HandwrittenComment);
}
