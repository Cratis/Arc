// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;

namespace Cratis.Arc.ProxyGenerator.for_GenerationFingerprint.when_digesting_an_assembly;

public class and_roslyn_emitted_mapped_field_data : given_an_emitted_assembly
{
    string? _originalDigest;
    string? _blankLineDigest;
    string? _changedInitializerDigest;

    static byte[] EmitInitializers(int lastValue, string blankLine = "")
    {
        var source = "public static class Sample\n{\n" +
            $"{blankLine}    public static int[] Numbers() => new[] {{ 11, 22, 33, 44, {lastValue} }};\n" +
            "    public static System.ReadOnlySpan<byte> Text() => \"x\"u8;\n}";
        var compilation = CSharpCompilation.Create(
            "Sample",
            [CSharpSyntaxTree.ParseText(source, path: "Sample.cs", encoding: Encoding.UTF8)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, deterministic: true));

        using var assembly = new MemoryStream();
        var result = compilation.Emit(assembly, options: new EmitOptions(debugInformationFormat: DebugInformationFormat.Embedded));
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        return assembly.ToArray();
    }

    void Establish() => _originalDigest = ManagedAssemblyDigest.TryCompute(Write(EmitInitializers(55)));

    void Because()
    {
        _blankLineDigest = ManagedAssemblyDigest.TryCompute(Write(EmitInitializers(55, "\n")));
        _changedInitializerDigest = ManagedAssemblyDigest.TryCompute(Write(EmitInitializers(56)));
    }

    [Fact] void should_compute_a_digest() => _originalDigest.ShouldNotBeNull();
    [Fact] void should_keep_the_digest_after_a_blank_line_edit() => _blankLineDigest.ShouldEqual(_originalDigest);
    [Fact] void should_compute_a_digest_after_an_initializer_edit() => _changedInitializerDigest.ShouldNotBeNull();
    [Fact] void should_change_the_digest_after_an_initializer_edit() => _changedInitializerDigest.ShouldNotEqual(_originalDigest);
}
