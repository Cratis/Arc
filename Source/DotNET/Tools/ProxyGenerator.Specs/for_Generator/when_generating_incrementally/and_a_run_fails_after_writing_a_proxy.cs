// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_a_run_fails_after_writing_a_proxy : given.a_previous_generation
{
    (int ExitCode, string Output, string Error) _failure;
    (int ExitCode, string Output, string Error) _repeatedFailure;
    string[] _failedArguments;
    string _writtenByFailedRun;

    async Task Establish()
    {
        File.Delete(StateFile);
        UseSourceFileAsOutputFile = false;
        AlsoIncluded = [typeof(reason)];

        // The availability tree cannot hold the command, so the run fails once its proxy is written.
        _failedArguments = [$"--availability-tree={Path.Combine(Folder, "availability.ts")}"];
        _failure = await RunGenerator(true, _failedArguments);
        _writtenByFailedRun = Directory.GetFiles(OutputPath, "reason.ts", SearchOption.AllDirectories).SingleOrDefault() ?? string.Empty;
        _repeatedFailure = await RunGenerator(true, _failedArguments);
        AlsoIncluded = [];
    }

    async Task Because() => Result = await RunGenerator(true, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_have_failed_after_writing_a_proxy() => (_failure.ExitCode, _writtenByFailedRun.Length > 0).ShouldEqual((1, true));
    [Fact] void should_not_treat_the_failed_run_as_up_to_date() => _repeatedFailure.Output.ShouldNotContain("Proxies are up to date");
    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_delete_the_proxy_written_by_the_failed_run() => File.Exists(_writtenByFailedRun).ShouldBeFalse();
}
