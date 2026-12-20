// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_checking_generated_proxies;

public class and_a_barrel_without_generated_files_has_a_stale_export : given.a_generated_output
{
    void Establish()
    {
        var directory = Path.Combine(OutputPath, "legacy");
        Directory.CreateDirectory(directory);
        File.WriteAllLines(Path.Combine(directory, "index.ts"), ["// Keep this barrel.", "export * from './Removed';"]);
    }

    async Task Because() => await RunCheck("--owns-output-directory");

    [Fact] void should_report_that_the_barrel_needs_rewriting() => Result.Output.ShouldContain("changed: legacy/index.ts");
    [Fact] void should_not_mutate_the_tree() => VerifyUnchanged();
}
