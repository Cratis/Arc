// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;

namespace Cratis.Arc.Screenplay.Embedded.for_EmbeddedBuild.for_ReusableGeneration;

public class when_reusing_with_a_malformed_remembered_warning : Specification
{
    string _directory;
    bool _reusable;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory().FullName;
        var document = Path.Join(_directory, "document.play");
        File.WriteAllText(document, "application");
        ReusableGeneration.Remember(_directory, "ABC", [new(document, "Logical.Name")]);
        File.AppendAllText(Path.Join(_directory, ReusableGeneration.FileName), "!warning|not a warning\n");
    }

    void Because() => _reusable = ReusableGeneration.TryReuse(_directory, "ABC", out _, out _);

    void Destroy() => Directory.Delete(_directory, true);

    [Fact] void should_generate_again_rather_than_lose_the_warning() => _reusable.ShouldBeFalse();
}
