// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.ProxyFileSuffixFixture;
using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_run_fails_after_writing_a_new_barrel : given.a_previous_generation
{
    (int ExitCode, string Output, string Error) _failure;
    string _barrelWrittenByFailedRun;
    bool _barrelWasWritten;

    async Task Establish()
    {
        File.Delete(StateFile);
        UseSourceFileAsOutputFile = false;
        AlsoIncluded = [typeof(ProxySuffixOrder)];

        // The suffix fixture gets a new barrel before the write to the blocked barrel path throws.
        _barrelWrittenByFailedRun = Path.Combine(OutputPath, "Cratis", "Arc", "ProxyGenerator", "Specs", "ProxyFileSuffixFixture", "index.ts");
        Directory.CreateDirectory(Path.GetDirectoryName(_barrelWrittenByFailedRun)!);
        File.Delete(_barrelWrittenByFailedRun);
        var failingDirectory = Path.Combine(OutputPath, "Cratis", "Arc", "ProxyGenerator", "Specs", "SourceFileResolverFixture");
        File.Delete(Path.Combine(failingDirectory, "index.ts"));
        Directory.CreateDirectory(Path.Combine(failingDirectory, "index.ts"));
        _failure = await RunGenerator(true);
        _barrelWasWritten = File.Exists(_barrelWrittenByFailedRun);
        AlsoIncluded = [];
    }

    async Task Because() => Result = await RunGenerator(true, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_have_failed_after_writing_the_barrel() => (_failure.ExitCode != 0, _barrelWasWritten).ShouldEqual((true, true));
    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_barrel_written_by_the_failed_run() => File.Exists(_barrelWrittenByFailedRun).ShouldBeFalse();
}
