// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator.for_ValidationProjection;

public class when_selecting_client_validation : Specification
{
    readonly string _folder = Path.Combine(Path.GetTempPath(), $"cratis-client-validation-{Guid.NewGuid():N}");
    string _assembly;

    void Establish()
    {
        var frameworkDirectory = new DirectoryInfo(AppContext.BaseDirectory);
        _assembly = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory,
            "../../../TestArtifacts/ValidationProjectionFixture/bin",
            frameworkDirectory.Parent!.Name,
            frameworkDirectory.Name,
            "Cratis.Arc.ProxyGenerator.Specs.ValidationProjectionFixture.dll"));
    }

    void Destroy()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("mirrored", true)]
    [InlineData("server", false)]
    async Task should_emit_only_the_selected_validation(string? mode, bool mirrorsRules)
    {
        var output = Path.Combine(_folder, mode ?? "default");
        string[] options = mode is null ? [] : [$"--client-validation={mode}"];
        (await ToolProcess.Run(_assembly, output, options)).ExitCode.ShouldEqual(0);

        var command = GeneratedProxy(output, "ProjectionCommand");
        command.Contains("import { Command, CommandValidator }", StringComparison.Ordinal).ShouldEqual(mirrorsRules);
        command.Contains("new ProjectionCommandValidator()", StringComparison.Ordinal).ShouldEqual(mirrorsRules);
        command.ShouldContain("new PropertyDescriptor('text', String, false)");

        AssertQuery(output, "Search", "QueryFor", mirrorsRules);
        AssertQuery(output, "Observe", "ObservableQueryFor", mirrorsRules);
    }

    [Fact]
    async Task should_reject_an_unsupported_mode_without_generating_proxies()
    {
        var output = Path.Combine(_folder, "unsupported");
        var result = await ToolProcess.Run(_assembly, output, "--client-validation=unsupported");
        result.ExitCode.ShouldEqual(1);
        Directory.Exists(output).ShouldBeFalse();
    }

    [Fact]
    async Task should_keep_explicit_mirroring_byte_identical_to_the_default()
    {
        var output = Path.Combine(_folder, "mirrored");
        (await ToolProcess.Run(_assembly, output)).ExitCode.ShouldEqual(0);
        var result = await ToolProcess.Run(_assembly, output, "--client-validation=mirrored", "--check");
        result.ExitCode.ShouldEqual(0);
    }

    [Fact]
    async Task should_replace_mirrored_validators_when_only_the_mode_changes()
    {
        var output = Path.Combine(_folder, "incremental");
        var stateFile = Path.Combine(_folder, "state.json");
        var state = $"--state-file={stateFile}";
        (await ToolProcess.Run(_assembly, output, state)).ExitCode.ShouldEqual(0);
        File.Exists(stateFile).ShouldBeTrue();
        GeneratedProxy(output, "ProjectionCommand").ShouldContain("new ProjectionCommandValidator()");
        (await ToolProcess.Run(_assembly, output, state, "--client-validation=server")).ExitCode.ShouldEqual(0);
        GeneratedProxy(output, "ProjectionCommand").ShouldNotContain("CommandValidator");
    }

    [Fact]
    async Task should_report_projectable_rules_even_when_not_emitting_them()
    {
        var output = Path.Combine(_folder, "report");
        var mirrored = await ToolProcess.Run(_assembly, output, "--validation-report=json");
        var server = await ToolProcess.Run(_assembly, output, "--validation-report=json", "--client-validation=server");
        mirrored.ExitCode.ShouldEqual(0);
        server.ExitCode.ShouldEqual(0);
        server.Output.ShouldEqual(mirrored.Output);
    }

    static void AssertQuery(string path, string name, string queryBase, bool mirrorsRules)
    {
        var content = GeneratedProxy(path, name);
        content.ShouldContain($"export class {name} extends {queryBase}<");
        content.Contains(", QueryValidator", StringComparison.Ordinal).ShouldEqual(mirrorsRules);
        content.Contains($"new {name}Validator()", StringComparison.Ordinal).ShouldEqual(mirrorsRules);
        content.ShouldContain("            'text',");
        content.ShouldContain("new ParameterDescriptor('text', String, false)");
    }

    static string GeneratedProxy(string path, string name) =>
        File.ReadAllText(Directory.GetFiles(path, $"{name}.ts", SearchOption.AllDirectories).Single());
}
