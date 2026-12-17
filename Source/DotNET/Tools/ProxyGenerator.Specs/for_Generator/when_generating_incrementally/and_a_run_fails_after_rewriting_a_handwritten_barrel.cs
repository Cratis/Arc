// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.ProxyFileSuffixFixture;
using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_run_fails_after_rewriting_a_handwritten_barrel : given.a_previous_generation
{
    const string HandwrittenExport = "export const keep = 1;";
    string _barrel;
    bool _failedAfterMerging;

    async Task Establish()
    {
        File.Delete(StateFile);
        UseSourceFileAsOutputFile = false;
        AlsoIncluded = [typeof(ProxySuffixOrder)];

        // The suffix fixture barrel is rewritten before the write to the blocked barrel path throws.
        _barrel = Path.Combine(OutputPath, "Cratis", "Arc", "ProxyGenerator", "Specs", "ProxyFileSuffixFixture", "index.ts");
        Directory.CreateDirectory(Path.GetDirectoryName(_barrel)!);
        await File.WriteAllTextAsync(_barrel, HandwrittenExport);
        var failingDirectory = Path.Combine(OutputPath, "Cratis", "Arc", "ProxyGenerator", "Specs", "SourceFileResolverFixture");
        File.Delete(Path.Combine(failingDirectory, "index.ts"));
        Directory.CreateDirectory(Path.Combine(failingDirectory, "index.ts"));
        var failure = await RunGenerator(true);
        _failedAfterMerging = failure.ExitCode != 0 && (await File.ReadAllTextAsync(_barrel)).Contains("export * from './ProxySuffixOrder';", StringComparison.Ordinal);
        AlsoIncluded = [];
    }

    async Task Because() => Result = await RunGenerator(true, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_have_failed_after_merging_a_proxy_export() => _failedAfterMerging.ShouldBeTrue();
    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_keep_the_handwritten_export() => (File.Exists(_barrel) ? File.ReadAllText(_barrel) : string.Empty).ShouldContain(HandwrittenExport);
}
