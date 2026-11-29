// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Runtime.CompilerServices;
using Cratis.Arc.Commands;
using Cratis.Execution;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Cratis.Arc.Generators.Specs.for_CommandOperationGenerator;

public class when_generating_factories_for_monads_without_one_of
{
    [Theory]
    [InlineData("Result<Reply>", "Reply", "Unit")]
    [InlineData("Result<Reply, Failure>", "Reply", "Failure")]
    [InlineData("Option<Reply>", "Reply", "Unit")]
    [InlineData("Catch", "Unit", "Exception")]
    [InlineData("Catch<Reply>", "Reply", "Exception")]
    [InlineData("Catch<Reply, Failure>", "Reply", "Failure", "Exception")]
    public void should_register_factories_for_the_cases_instead_of_the_wrapper(string returnType, params string[] cases)
    {
        var cancellation = TestContext.Current.CancellationToken;
        var source = $$"""
            using Cratis.Arc.Commands.ModelBound;
            namespace Cratis.Monads
            {
                public struct Unit { }
                public class Result<TError> { }
                public class Result<TValue, TError> { }
                public class Option<TValue> { }
                public class Catch { }
                public class Catch<TValue> { }
                public class Catch<TValue, TError> { }
            }
            namespace Example
            {
                using Cratis.Monads;
                public record Reply;
                public record Failure;
                [Command] public record Execute { public {{returnType}} Handle() => new(); }
            }
            """;
        var syntax = CSharpSyntaxTree.ParseText(source, cancellationToken: cancellation);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Append(typeof(CommandResult).Assembly.Location)
            .Append(typeof(CorrelationId).Assembly.Location)
            .Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "MonadCommands",
            [syntax],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        CSharpGeneratorDriver.Create(new CommandOperationGenerator()).RunGeneratorsAndUpdateCompilation(compilation, out var output, out _, cancellation);
        using var binary = new MemoryStream();
        var emitted = output.Emit(binary, cancellationToken: cancellation);
        emitted.Diagnostics.Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var assembly = Assembly.Load(binary.ToArray());
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);

        // Exception is shared between cases, so another concurrently loaded fixture may register its own factory.
        foreach (var name in cases)
        {
            var type = name switch
            {
                "Unit" => assembly.GetType("Cratis.Monads.Unit")!,
                "Exception" => typeof(Exception),
                _ => assembly.GetType($"Example.{name}")!
            };
            var response = Activator.CreateInstance(type)!;
            var correlationId = CorrelationId.New();
            CommandResultFactories.TryCreate(correlationId, response, out var result).ShouldBeTrue();
            result!.GetType().ShouldEqual(typeof(CommandResult<>).MakeGenericType(type));
            result.ResponsePayload.ShouldEqual(response);
        }

        var wrapper = assembly.GetType("Example.Execute")!.GetMethod("Handle")!.ReturnType;
        CommandResultFactories.For(wrapper).ShouldBeNull();
    }
}
