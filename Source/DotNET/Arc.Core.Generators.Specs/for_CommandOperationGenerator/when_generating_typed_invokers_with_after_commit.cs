// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Arc.Commands;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cratis.Arc.Generators.Specs.for_CommandOperationGenerator;

public class when_generating_typed_invokers_with_after_commit : Specification
{
    string _source;
    Diagnostic[] _diagnostics;
    int _afterCommitted;
    bool _usesGeneratedCall;

    async Task Because()
    {
        var compilation = CSharpCompilation.Create(
            "OperationAfterCommitGeneratorSpec",
            [CSharpSyntaxTree.ParseText("""
                using Cratis.Arc.Commands;
                using System.Threading;
                using System.Threading.Tasks;
                public interface IMailer { }
                public sealed record Mail(string Key) : ICommandOperation
                {
                    public static int AfterCommitted;
                    public void Execute() { }
                    public Task AfterCommit(IMailer mailer, CancellationToken token) { AfterCommitted++; return Task.CompletedTask; }
                }
                public sealed record Plain : ICommandOperation
                {
                    public void Execute() { }
                }
                """)],
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                .Append(typeof(ICommandOperation).Assembly.Location)
                .Distinct(StringComparer.Ordinal).Select(path => MetadataReference.CreateFromFile(path)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(new CommandOperationGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var generatorDiagnostics);
        _source = driver.GetRunResult().Results.Single().GeneratedSources.Single().SourceText.ToString();
        _diagnostics = [.. generatorDiagnostics, .. output.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)];
        await using var binary = new MemoryStream();
        output.Emit(binary).Success.ShouldBeTrue();
        var assembly = Assembly.Load(binary.ToArray());
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        var operationType = assembly.GetType("Mail")!;
        var operation = (ICommandOperation)Activator.CreateInstance(operationType, "key")!;

        var get = typeof(CommandOperationInvokers).GetMethod("Get", BindingFlags.Static | BindingFlags.NonPublic)!;
        var invoker = (CommandOperationInvoker)get.Invoke(null, [operationType])!;
        var afterCommit = (CommandOperationMethod)typeof(CommandOperationInvoker).GetProperty("AfterCommit", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(invoker)!;
        _usesGeneratedCall = afterCommit.Method.DeclaringType!.Assembly == assembly;
        await afterCommit(operation, [null, CancellationToken.None]);
        _afterCommitted = (int)operationType.GetField("AfterCommitted")!.GetValue(null)!;
    }

    [Fact] void should_emit_compilable_invokers() => _diagnostics.ShouldBeEmpty();
    [Fact] void should_use_direct_typed_after_commit() => _source.ShouldContain("((global::Mail)operation).AfterCommit");
    [Fact] void should_not_emit_after_commit_for_operations_without_it() => _source.ShouldNotContain("((global::Plain)operation).AfterCommit");
    [Fact] void should_dispatch_to_the_generated_assembly_not_reflection_fallback() => _usesGeneratedCall.ShouldBeTrue();
    [Fact] void should_run_the_compiled_after_commit() => _afterCommitted.ShouldEqual(1);
}
