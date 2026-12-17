// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_an_owned_output_directory_contains_a_symbolic_link : given.a_previous_generation
{
    string _siblingProxy;
    string _siblingBarrel;
    string _siblingBarrelContent;
    bool _linked;

    void Establish()
    {
        var sibling = Path.Combine(Folder, "sibling-project");
        Directory.CreateDirectory(sibling);
        _siblingProxy = Path.Combine(sibling, "Foreign.ts");
        _siblingBarrel = Path.Combine(sibling, "index.ts");
        _siblingBarrelContent = "export * from './Foreign';\n";
        File.Copy(GeneratedFile, _siblingProxy);
        File.WriteAllText(_siblingBarrel, _siblingBarrelContent);
        try
        {
            Directory.CreateSymbolicLink(Path.Combine(OutputPath, "linked"), sibling);
            _linked = true;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
        {
            // This OS cannot create links for us, so there is nothing to escape through.
        }
    }

    async Task Because() => Result = await RunGenerator(false, "--owns-output-directory", $"--exclude-type={typeof(DeterministicProxyFirst).FullName}", $"--exclude-type={typeof(DeterministicProxySecond).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_create_the_link_where_the_os_allows() => (_linked || OperatingSystem.IsWindows()).ShouldBeTrue();
    [Fact] void should_leave_the_proxy_behind_the_link_untouched() => File.Exists(_siblingProxy).ShouldBeTrue();
    [Fact] void should_leave_the_barrel_behind_the_link_untouched() => File.ReadAllText(_siblingBarrel).ShouldEqual(_siblingBarrelContent);
}
