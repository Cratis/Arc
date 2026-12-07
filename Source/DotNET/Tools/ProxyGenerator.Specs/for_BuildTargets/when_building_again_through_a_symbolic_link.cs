// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Xml.Linq;
using Cratis.Arc.ProxyGenerator.Scenarios.Infrastructure;

namespace Cratis.Arc.ProxyGenerator.for_BuildTargets;

/// <summary>
/// The SDK's IncrementalClean records file writes by path spelling. Building the same directory through a symbolic link
/// after building it through its real path makes IncrementalClean delete the build's own .deps.json as stale.
/// The build must keep those files, both for the generator and for running the application. The first build uses the fully resolved
/// path, because on macOS the temp directory itself sits behind a symbolic link.
/// </summary>
public class when_building_again_through_a_symbolic_link : Specification
{
    readonly string _root = Path.Combine(RealPath(Path.GetTempPath()), $"cratis-symlink-{Guid.NewGuid():N}");
    string _real = string.Empty;
    string _link = string.Empty;
    (int ExitCode, string Output) _throughRealPath;
    (int ExitCode, string Output) _throughLink;

    async Task Establish()
    {
        _real = Path.Combine(_root, "real");
        _link = Path.Combine(_root, "link");
        Directory.CreateDirectory(_real);
        Directory.CreateSymbolicLink(_link, _real);

        var targets = Path.Combine(JavaScriptResources.RepoRoot, "Source/DotNET/Tools/ProxyGenerator.Build/build/Cratis.Arc.ProxyGenerator.Build.targets");
        var project = new XDocument(new XElement(
            "Project",
            new XAttribute("Sdk", "Microsoft.NET.Sdk.Web"),
            new XElement(
                "PropertyGroup",
                new XElement("TargetFramework", "net$(BundledNETCoreAppTargetFrameworkVersion)"),
                new XElement("CratisProxiesOutputPath", "$(MSBuildProjectDirectory)/proxies")),
            new XElement("Import", new XAttribute("Project", targets))));
        await File.WriteAllTextAsync(Path.Combine(_real, "Fixture.csproj"), project.ToString());
        await File.WriteAllTextAsync(
            Path.Combine(_real, "Program.cs"),
            "var app = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(args).Build();\nawait app.RunAsync();\n");
    }

    async Task Because()
    {
        _throughRealPath = await Build(_real);
        _throughLink = await Build(_link);
    }

    void Destroy() => Directory.Delete(_root, true);

    static string RealPath(string path)
    {
        var full = Path.GetFullPath(path);
        var current = Path.GetPathRoot(full)!;
        foreach (var segment in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if (new DirectoryInfo(current).ResolveLinkTarget(returnFinalTarget: true) is { } target)
            {
                current = RealPath(target.FullName);
            }
        }

        return current;
    }

    static async Task<(int ExitCode, string Output)> Build(string directory)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = directory
        };
        start.Environment["PWD"] = directory;

        // Run the generator built alongside these specs rather than a packed or Debug-only copy.
        var generator = typeof(Generator).Assembly.Location;
        foreach (var argument in new[]
        {
            "build",
            Path.Combine(directory, "Fixture.csproj"),
            "-nologo",
            "-nodeReuse:false",
            "-p:Configuration=Debug",
            $"-p:CratisProxyGeneratorAssemblyDirectory={Path.GetDirectoryName(generator)}",
            $"-p:CratisProxyGeneratorAssembly={Path.GetFileName(generator)}"
        })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try
        {
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return (process.ExitCode, await output + await errors);
    }

    [Fact] void should_build_through_the_real_path() => _throughRealPath.ExitCode.ShouldEqual(0);
    [Fact] void should_build_through_the_symbolic_link() => _throughLink.ExitCode.ShouldEqual(0);
    [Fact] void should_generate_proxies_on_the_build_through_the_symbolic_link() => _throughLink.Output.ShouldContain("ProxiesOutputPath :");
    [Fact] void should_keep_the_dependency_manifest() => File.Exists(OutputFile("Fixture.deps.json")).ShouldBeTrue();
    [Fact] void should_keep_the_runtime_configuration() => File.Exists(OutputFile("Fixture.runtimeconfig.json")).ShouldBeTrue();

    string OutputFile(string name) => Directory.GetFiles(Path.Combine(_real, "bin", "Debug"), name, SearchOption.AllDirectories).FirstOrDefault() ?? Path.Combine(_real, "bin", "Debug", name);
}
