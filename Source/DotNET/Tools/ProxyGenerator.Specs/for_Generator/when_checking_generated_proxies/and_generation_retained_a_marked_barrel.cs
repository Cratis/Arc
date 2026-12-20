// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_checking_generated_proxies;

public class and_generation_retained_a_marked_barrel : given.a_generated_output
{
    async Task Establish()
    {
        var directory = Path.Combine(OutputPath, "legacy");
        Directory.CreateDirectory(directory);
        var generatedLines = await File.ReadAllLinesAsync(GeneratedFile);
        var marker = generatedLines.First(line => GeneratedFileMetadata.TryParse(line, out _));
        var barrel = Path.Combine(directory, "index.ts");
        await File.WriteAllLinesAsync(barrel, [marker]);

        var generation = await RunGenerator(false, "--owns-output-directory");
        if (generation.ExitCode != 0 || !File.Exists(barrel))
        {
            throw new InvalidOperationException($"Expected generation to retain the legacy barrel: {generation.Output}{generation.Error}");
        }
    }

    async Task Because() => await RunCheck("--owns-output-directory");

    [Fact] void should_find_no_drift() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_not_mutate_the_tree() => VerifyUnchanged();
}
