// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Cratis.Arc.Screenplay.Embedded.for_DocumentGeneration.when_generating_during_a_build;

/// <summary>
/// A project that warns still has to be built quickly when nothing changed, and it must not go quiet about its
/// warnings: the build that reuses the documents reports what the build that produced them reported.
/// </summary>
public class and_nothing_changed_but_the_last_build_reported_warnings : Specification, IDisposable
{
    string _directory;
    string _output;
    string _source;
    GenerateEmbeddedScreenplayDocuments _first;
    GenerateEmbeddedScreenplayDocuments _second;
    given.a_build _firstBuild;
    given.a_build _secondBuild;
    bool _result;

    void Establish()
    {
        _directory = Path.Join(Path.GetTempPath(), $"cratis-screenplay-warn-{Guid.NewGuid():N}");
        _output = Path.Join(_directory, "generated");
        Directory.CreateDirectory(_directory);
        _source = Path.Join(_directory, "PlaceOrder.cs");
        File.WriteAllText(_source, "using Cratis.Arc.Commands.ModelBound;\nnamespace Library.Orders.Placing;\npublic enum Status { Draft = 1, Issued = 4 }\n[Command] public record PlaceOrder(Status Status) { public void Handle() {} }\n");

        _firstBuild = new();
        _first = TaskFor(_firstBuild);
        _first.Execute();

        _secondBuild = new();
        _second = TaskFor(_secondBuild);
    }

    void Because() => _result = _second.Execute();

    void Destroy() => Dispose();

    GenerateEmbeddedScreenplayDocuments TaskFor(given.a_build build) => new()
    {
        BuildEngine = build,
        AssemblyName = "Library",
        MaximumExecutableModelVersion = "11.0",
        OutputPath = _output,
        Sources = [new TaskItem(_source)],
        References = [.. ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Select(path => (ITaskItem)new TaskItem(path))]
    };

    [Fact] void should_have_warned_the_first_time() => _firstBuild.Warnings.Exists(_ => _.Code == "SP0068").ShouldBeTrue();
    [Fact] void should_succeed() => _result.ShouldBeTrue();

    [Fact] void should_reuse_what_it_embedded_before() =>
        _secondBuild.Messages.Exists(_ => _.Message!.Contains("are reused", StringComparison.Ordinal)).ShouldBeTrue();

    [Fact] void should_hand_back_the_same_files() =>
        _second.Documents.Select(_ => _.ItemSpec).ShouldContainOnly(_first.Documents.Select(_ => _.ItemSpec));

    [Fact] void should_report_the_same_warnings_again() =>
        _secondBuild.Warnings.Select(_ => (_.Code, _.Message)).ShouldContainOnly(_firstBuild.Warnings.Select(_ => (_.Code, _.Message)));

    /// <inheritdoc/>
    public void Dispose()
    {
        GC.SuppressFinalize(this);

        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
