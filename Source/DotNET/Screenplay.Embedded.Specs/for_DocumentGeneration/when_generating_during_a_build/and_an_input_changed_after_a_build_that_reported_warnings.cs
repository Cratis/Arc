// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Cratis.Arc.Screenplay.Embedded.for_DocumentGeneration.when_generating_during_a_build;

/// <summary>
/// Remembering warnings must not make a stale generation reusable: a changed input generates again, and what it
/// reports is what the new generation reports, not what was remembered.
/// </summary>
public class and_an_input_changed_after_a_build_that_reported_warnings : Specification, IDisposable
{
    string _directory;
    string _output;
    string _source;
    GenerateEmbeddedScreenplayDocuments _first;
    GenerateEmbeddedScreenplayDocuments _second;
    given.a_build _firstBuild;
    given.a_build _secondBuild;
    bool _result;
    bool _remembered;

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
        _remembered = File.Exists(Path.Join(_output, ReusableGeneration.FileName));

        File.WriteAllText(_source, "using Cratis.Arc.Commands.ModelBound;\nnamespace Library.Orders.Placing;\n[Command] public record PlaceOrder(string Reference) { public void Handle() {} }\n");
        File.SetLastWriteTimeUtc(_source, DateTime.UtcNow.AddMinutes(1));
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
    [Fact] void should_have_remembered_the_first_generation() => _remembered.ShouldBeTrue();
    [Fact] void should_succeed() => _result.ShouldBeTrue();

    [Fact] void should_not_reuse_what_it_embedded_before() =>
        _secondBuild.Messages.Exists(_ => _.Message!.Contains("are reused", StringComparison.Ordinal)).ShouldBeFalse();

    [Fact] void should_not_report_the_remembered_warning_for_a_problem_that_is_gone() =>
        _secondBuild.Warnings.Exists(_ => _.Code == "SP0068").ShouldBeFalse();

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
