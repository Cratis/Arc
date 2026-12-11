// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;

namespace Cratis.Arc.Screenplay.Embedded.for_EmbeddedBuild.for_ReusableGeneration;

public class when_reusing_a_generation_that_reported_warnings : Specification
{
    string _directory;
    bool _reusable;
    IReadOnlyList<ReplayableWarning> _warnings;
    ReplayableWarning _awkward;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory().FullName;
        var document = Path.Join(_directory, "document.play");
        File.WriteAllText(document, "application");
        _awkward = new("CS0001", "/src/a\tb\\c.cs", 12, 3, "first line\r\nsecond\tline with a \\ and a | bar");
        ReusableGeneration.Remember(_directory, "ABC", [new(document, "Logical.Name")], [_awkward, new("SP0068", string.Empty, 0, 0, "lost numbers")]);
    }

    void Because() => _reusable = ReusableGeneration.TryReuse(_directory, "ABC", out _, out _warnings);

    void Destroy() => Directory.Delete(_directory, true);

    [Fact] void should_be_reusable() => _reusable.ShouldBeTrue();
    [Fact] void should_return_every_warning_in_order() => _warnings.Select(_ => _.Code).ShouldEqual(["CS0001", "SP0068"]);
    [Fact] void should_return_a_warning_exactly_as_it_was_reported() => _warnings[0].ShouldEqual(_awkward);
    [Fact] void should_return_a_warning_without_a_location() => _warnings[1].File.ShouldEqual(string.Empty);
}
