// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Xml.Linq;
using Cratis.Arc.ProxyGenerator.Scenarios.Infrastructure;

namespace Cratis.Arc.ProxyGenerator.for_BuildTargets.given;

/// <summary>
/// A web application whose parent directory is also reachable through a symbolic link, the way /tmp leads to
/// /private/tmp on macOS. The SDK's IncrementalClean records file writes by path spelling, so without the build targets'
/// help a build through the link deletes an earlier build's .deps.json and .runtimeconfig.json as stale.
/// The real path is fully resolved, because on macOS the temp directory itself sits behind a symbolic link.
/// </summary>
public abstract class a_web_application_reachable_through_a_symbolic_link : Specification
{
    protected (int ExitCode, string Output) _throughRealPath;
    protected (int ExitCode, string Output) _throughLink;

    readonly string _root = Path.Combine(RealPath(Path.GetTempPath()), $"cratis-symlink-{Guid.NewGuid():N}");

    /// <summary>Gets the real directory that holds the application and any output beside it.</summary>
    protected string RealParent => Path.Combine(_root, "real");

    /// <summary>Gets the output path of the application, relative to its project directory.</summary>
    protected abstract string OutputPath { get; }

    /// <summary>Gets the directory the application's build output is written to, by its real path.</summary>
    protected abstract string RealOutputDirectory { get; }

    async Task Establish()
    {
        var application = Path.Combine(RealParent, "App");
        Directory.CreateDirectory(application);
        Directory.CreateSymbolicLink(Path.Combine(_root, "link"), RealParent);

        var targets = Path.Combine(JavaScriptResources.RepoRoot, "Source/DotNET/Tools/ProxyGenerator.Build/build/Cratis.Arc.ProxyGenerator.Build.targets");
        var project = new XDocument(new XElement(
            "Project",
            new XAttribute("Sdk", "Microsoft.NET.Sdk.Web"),
            new XElement(
                "PropertyGroup",
                new XElement("TargetFramework", "net$(BundledNETCoreAppTargetFrameworkVersion)"),
                new XElement("AppendTargetFrameworkToOutputPath", "false"),
                new XElement("OutputPath", OutputPath),
                new XElement("CratisProxiesOutputPath", "$(MSBuildProjectDirectory)/proxies")),
            new XElement("Import", new XAttribute("Project", targets))));
        await File.WriteAllTextAsync(Path.Combine(application, "Fixture.csproj"), project.ToString());
        await File.WriteAllTextAsync(
            Path.Combine(application, "Program.cs"),
            "var app = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(args).Build();\nawait app.RunAsync();\n");
    }

    protected async Task BuildThroughTheRealPathAndThenTheLink()
    {
        _throughRealPath = await Build(Path.Combine(RealParent, "App"));
        _throughLink = await Build(Path.Combine(_root, "link", "App"));
    }

    void Destroy() => Directory.Delete(_root, true);

    protected string OutputFile(string name) => Path.Combine(RealOutputDirectory, name);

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
}
