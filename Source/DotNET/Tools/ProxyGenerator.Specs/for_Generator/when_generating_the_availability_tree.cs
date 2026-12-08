// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Arc.ProxyGenerator.Specs.AvailabilityManifestFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator;

public class when_generating_the_availability_tree : Specification
{
    string _outputPath = null!;
    string _tree = null!;
    int _exitCode;

    void Establish()
    {
        _outputPath = Path.Combine(Path.GetTempPath(), $"arc-availability-tree-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_outputPath);
    }

    async Task Because()
    {
        var assembly = typeof(DockVessel).Assembly;
        var excluded = assembly.GetTypes()
            .Where(_ => _ != typeof(DockVessel) && _.FullName is not null)
            .Select(_ => _.FullName!)
            .Order(StringComparer.Ordinal);
        var treePath = Path.Combine(_outputPath, "tree", "availability.ts");
        var startInfo = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add(typeof(Generator).Assembly.Location);
        startInfo.ArgumentList.Add(assembly.Location);
        startInfo.ArgumentList.Add(Path.Combine(_outputPath, "proxies"));
        startInfo.ArgumentList.Add("0");
        startInfo.ArgumentList.Add("--skip-index-generation");
        startInfo.ArgumentList.Add($"--availability-tree={treePath}");
        foreach (var name in excluded)
        {
            startInfo.ArgumentList.Add($"--exclude-type={name}");
        }

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        await Task.WhenAll(output, error);
        _exitCode = process.ExitCode;
        if (_exitCode == 0)
        {
            _tree = await File.ReadAllTextAsync(treePath);
        }
    }

    void Destroy() => Directory.Delete(_outputPath, true);

    [Fact] void should_generate() => _exitCode.ShouldEqual(0);
    [Fact] void should_export_the_tree() => _tree.ShouldContain("export const availability = {");
    [Fact] void should_nest_the_module() => _tree.ShouldContain("    Cratis: {");
    [Fact] void should_split_a_feature_into_sub_features() => _tree.ShouldContain("        Arc: {\n            ProxyGenerator: {\n                Specs: {");
    [Fact] void should_nest_the_slice() => _tree.ShouldContain("AvailabilityManifestFixture: {");
    [Fact] void should_name_the_part_by_its_full_name() => _tree.ShouldContain($"DockVessel: '{typeof(DockVessel).FullName}'");
    [Fact] void should_be_a_constant_shape() => _tree.ShouldContain("} as const;");
}
