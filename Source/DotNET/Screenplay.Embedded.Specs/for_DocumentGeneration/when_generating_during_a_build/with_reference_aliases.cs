// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.Embedded.Build;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cratis.Arc.Screenplay.Embedded.for_DocumentGeneration.when_generating_during_a_build;

public class with_reference_aliases : Specification
{
    DirectoryInfo _directory;
    given.a_build _build;
    GenerateEmbeddedScreenplayDocuments _task;
    bool _succeeded;

    void Establish()
    {
        _directory = Directory.CreateTempSubdirectory();
        var primary = EmitReference("Primary", "FromPrimary");
        var connector = EmitReference("Connector", "FromConnector");
        connector.SetMetadata("Aliases", "connector; alternate, legacy");
        var source = Path.Combine(_directory.FullName, "Calls.cs");
        const string code = "extern alias connector; extern alias alternate; extern alias legacy; using Repro.Shared; " +
            "public static class Calls { public static int Read() => Payload.FromPrimary() + connector::Repro.Shared.Payload.FromConnector() " +
            "+ alternate::Repro.Shared.Payload.FromConnector() + legacy::Repro.Shared.Payload.FromConnector(); }";
        File.WriteAllText(source, code);
        var platform = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        _build = new();
        _task = new()
        {
            BuildEngine = _build,
            AssemblyName = "Library",
            Sources = [new TaskItem(source)],
            References = [.. platform.Select(_ => (ITaskItem)new TaskItem(_)), primary, connector],
            OutputPath = Path.Combine(_directory.FullName, "generated")
        };
    }

    void Because() => _succeeded = _task.Execute();

    void Destroy() => _directory?.Delete(recursive: true);

    [Fact] void should_resolve_the_duplicate_type_through_the_global_and_extern_aliases() => _succeeded.ShouldBeTrue();
    [Fact] void should_not_report_compilation_recovery() => _build.Warnings.Select(_ => _.Code).ShouldNotContain(ScreenplayDiagnosticCodes.SourceDidNotCompile);

    TaskItem EmitReference(string assemblyName, string method)
    {
        var path = Path.Combine(_directory.FullName, $"{assemblyName}.dll");
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText($"namespace Repro.Shared; public static class Payload {{ public static int {method}() => 1; }}")],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        compilation.Emit(path).Success.ShouldBeTrue();

        return new(path);
    }
}
