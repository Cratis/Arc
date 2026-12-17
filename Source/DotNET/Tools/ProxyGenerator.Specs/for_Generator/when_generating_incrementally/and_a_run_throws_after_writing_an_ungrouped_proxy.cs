// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_run_throws_after_writing_an_ungrouped_proxy : given.a_previous_generation
{
    (int ExitCode, string Output, string Error) _failure;
    string _writtenByFailedRun;

    async Task Establish()
    {
        File.Delete(StateFile);
        UseSourceFileAsOutputFile = false;
        AlsoIncluded = [typeof(reason)];

        // The manifest path is a directory, so the run throws once its proxy is written.
        var manifestDirectory = Path.Combine(Folder, "manifest");
        Directory.CreateDirectory(manifestDirectory);
        _failure = await RunGenerator(true, $"--availability-manifest={manifestDirectory}");
        _writtenByFailedRun = Directory.GetFiles(OutputPath, "reason.ts", SearchOption.AllDirectories).SingleOrDefault() ?? string.Empty;
        AlsoIncluded = [];
    }

    async Task Because() => Result = await RunGenerator(true, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_have_failed_after_writing_a_proxy() => (_failure.ExitCode != 0, _writtenByFailedRun.Length > 0).ShouldEqual((true, true));
    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_proxy_written_by_the_failed_run() => File.Exists(_writtenByFailedRun).ShouldBeFalse();
}
