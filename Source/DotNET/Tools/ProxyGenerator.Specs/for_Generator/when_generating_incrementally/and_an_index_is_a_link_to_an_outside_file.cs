// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.ProxyGenerator.Specs.SourceFileResolverFixture;

namespace Cratis.Arc.ProxyGenerator.for_Generator.when_generating_incrementally;

public class and_an_index_is_a_link_to_an_outside_file : given.a_previous_generation
{
    string _outside;
    string _outsideContent;
    bool _linked;

    void Establish()
    {
        _outside = Path.Combine(Folder, "outside.ts");
        _outsideContent = File.ReadAllText(Path.Combine(Path.GetDirectoryName(GeneratedFile)!, "index.ts")) + "export * from './Gone';\n";
        File.WriteAllText(_outside, _outsideContent);
        foreach (var barrel in new[] { Path.Combine(OutputPath, "index.ts"), Path.Combine(Path.GetDirectoryName(GeneratedFile)!, "index.ts") })
        {
            File.Delete(barrel);
            try
            {
                File.CreateSymbolicLink(barrel, _outside);
                _linked = true;
            }
            catch (Exception exception) when (exception is UnauthorizedAccessException or IOException or PlatformNotSupportedException)
            {
                // This OS cannot create links for us, so there is nothing to escape through.
            }
        }
    }

    async Task Because() => Result = await RunGenerator(false, $"--exclude-type={typeof(DeterministicProxyFirst).FullName}");

    [Fact] void should_succeed() => Result.ExitCode.ShouldEqual(0);
    [Fact] void should_create_the_link_where_the_os_allows() => (_linked || OperatingSystem.IsWindows()).ShouldBeTrue();
    [Fact] void should_leave_the_file_behind_the_link_untouched() => File.ReadAllText(_outside).ShouldEqual(_outsideContent);
}
