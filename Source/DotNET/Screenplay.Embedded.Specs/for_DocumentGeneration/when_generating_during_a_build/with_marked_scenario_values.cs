// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Cratis.Arc.Screenplay.Embedded.for_DocumentGeneration.when_generating_during_a_build;

public class with_marked_scenario_values
{
    static readonly string _source = string.Join('\n',
    [
        "using System;",
        "using System.Threading.Tasks;",
        "using Cratis.Arc.Commands.ModelBound;",
        "using Cratis.Chronicle.Compliance.GDPR;",
        "using Xunit;",
        "",
        "namespace Library.Authors.Registration",
        "{",
        "    [Command] public record RegisterAuthor([property: PII] string Name) { public void Handle() { } }",
        "}",
        "",
        "namespace Library.Authors.Registration.when_registering",
        "{",
        "    using Cratis.Arc.Testing.Commands;",
        "    using Cratis.Chronicle.Testing.EventSequences;",
        "    public class and_the_name_is_missing",
        "    {",
        "        readonly CommandScenario<RegisterAuthor> _scenario = new();",
        "        Result _result = null!;",
        "        async Task Because() => _result = await _scenario.Execute(new RegisterAuthor(\"invented-name\"));",
        "        [Fact] void should_reject() => _result.ShouldHaveValidationErrors();",
        "    }",
        "}",
        "",
        "namespace Cratis.Arc.Testing.Commands",
        "{",
        "    public class CommandScenario<T> { public Task<Result> Execute(T command) => Task.FromResult(new Result()); }",
        "    public class Result;",
        "}",
        "",
        "namespace Cratis.Chronicle.Testing.EventSequences",
        "{",
        "    public static class EventSequenceShouldExtensions",
        "    {",
        "        public static void ShouldHaveValidationErrors(this Cratis.Arc.Testing.Commands.Result result) { }",
        "    }",
        "}"
    ]);

    public class when_switching_from_keep_to_leave_out : Specification
    {
        BuildDirectory _directory;
        GenerateEmbeddedScreenplayDocuments _leaveOut;
        string[] _keptDocuments;
        string[] _filteredDocuments;

        void Establish()
        {
            _directory = new BuildDirectory();
            var keep = _directory.Task();
            keep.MarkedScenarioValues = " kEep ";
            Run(keep);
            _keptDocuments = Documents(keep).ToArray();

            _leaveOut = _directory.Task();
            _leaveOut.MarkedScenarioValues = "leaveOUT";
        }

        void Because()
        {
            Run(_leaveOut);
            _filteredDocuments = Documents(_leaveOut).ToArray();
        }

        void Destroy() => _directory?.Dispose();

        [Fact] void should_state_the_marked_value_under_keep() => _keptDocuments.ShouldContain(source => source.Contains("invented-name", StringComparison.Ordinal));
        [Fact] void should_remove_the_marked_value_under_leave_out() => _filteredDocuments.ShouldNotContain(source => source.Contains("invented-name", StringComparison.Ordinal));
        [Fact] void should_remove_the_whole_scenario_under_leave_out() => _filteredDocuments.ShouldNotContain(source =>
            source.Contains("specification WhenRegisteringAndTheNameIsMissing", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("drop")]
    public void should_reject_invalid_setting_without_writing_documents(string choice)
    {
        using var directory = new BuildDirectory();
        var task = directory.Task();
        task.MarkedScenarioValues = choice;

        task.Execute().ShouldBeFalse();
        ((given.a_build)task.BuildEngine).Errors.ShouldContain(error => error.Message!.Contains("CratisEmbeddedScreenplayMarkedScenarioValues", StringComparison.Ordinal));
        task.Documents.ShouldBeEmpty();
    }

    static void Run(GenerateEmbeddedScreenplayDocuments task) => Assert.True(task.Execute(),
        string.Join(Environment.NewLine, ((given.a_build)task.BuildEngine).Errors.Select(error => error.Message)));

    static IEnumerable<string> Documents(GenerateEmbeddedScreenplayDocuments task) => task.Documents
        .Where(document => document.ItemSpec.EndsWith(".play", StringComparison.Ordinal)).Select(document => File.ReadAllText(document.ItemSpec));

    sealed class BuildDirectory : IDisposable
    {
        readonly string _path = Path.Combine(Path.GetTempPath(), $"cratis-marked-values-{Guid.NewGuid():N}");

        internal GenerateEmbeddedScreenplayDocuments Task()
        {
            Directory.CreateDirectory(_path);
            var source = Path.Combine(_path, "Library.cs");
            if (!File.Exists(source))
            {
                File.WriteAllText(source, _source);
            }

            return new()
            {
                BuildEngine = new given.a_build(),
                AssemblyName = "Library",
                OutputPath = Path.Combine(_path, "generated"),
                Sources = [new TaskItem(source)],
                References = [.. ((string?)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") ?? string.Empty)
                    .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries).Select(path => (ITaskItem)new TaskItem(path))]
            };
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
            Directory.Delete(_path, true);
        }
    }
}
