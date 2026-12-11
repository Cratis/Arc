// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;

namespace Cratis.Arc.Screenplay.Embedded.for_EmbeddedBuild.for_GenerationFingerprint;

public class when_a_sibling_of_an_analyzer_is_removed : Specification
{
    string _directory;
    string _before;
    string _after;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory().FullName;
        var analyzer = Path.Join(_directory, "Generator.dll");
        File.WriteAllText(analyzer, "generator");
        File.WriteAllText(Path.Join(_directory, "Helper.dll"), "helper");
        _before = new GenerationFingerprint().WithSiblingAssembliesOf("Analyzers", [analyzer]).ToString();
    }

    void Because()
    {
        File.Delete(Path.Join(_directory, "Helper.dll"));
        _after = new GenerationFingerprint().WithSiblingAssembliesOf("Analyzers", [Path.Join(_directory, "Generator.dll")]).ToString();
    }

    void Destroy() => Directory.Delete(_directory, true);

    [Fact] void should_change_the_fingerprint() => _after.ShouldNotEqual(_before);
}
