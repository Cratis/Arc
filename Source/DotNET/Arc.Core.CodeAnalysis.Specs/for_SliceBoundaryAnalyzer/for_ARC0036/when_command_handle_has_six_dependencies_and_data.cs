// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.SliceBoundaryAnalyzer>;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

namespace Cratis.Arc.CodeAnalysis.for_SliceBoundaryAnalyzer.for_ARC0036;

public class when_command_handle_has_six_dependencies_and_data
{
    [Theory]
    [InlineData("[GeneratedValue] Token value")]
    [InlineData("System.Guid value")]
    [InlineData("int? value")]
    [InlineData("string value")]
    [InlineData("AuthorId value")]
    [InlineData("Author value")]
    [InlineData("System.Collections.Generic.IEnumerable<AuthorId> value")]
    [InlineData("System.Collections.Generic.IDictionary<string, Author> value")]
    [InlineData("string[] value")]
    public async Task should_not_report_diagnostic(string parameter) => await VerifyCS.VerifyAnalyzerAsync($$"""
using Cratis.Arc.Commands.ModelBound;
using Cratis.Concepts;

namespace TestNamespace
{
    public interface IA { } public interface IB { } public interface IC { } public interface ID { }
    public interface IE { } public interface IF { }
    public class Token { }
    public record AuthorId(System.Guid Value) : ConceptAs<System.Guid>(Value);
    public record Author(string Name);

    [Command]
    public record RegisterAuthor(string Name)
    {
        public void Handle(IA a, IB b, IC c, ID d, IE e, IF f, {{parameter}})
        {
        }
    }
}
""");
}
