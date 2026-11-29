// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using VerifyCS = Cratis.Arc.CodeAnalysis.Specs.Testing.AnalyzerVerifier<Cratis.Arc.CodeAnalysis.CommandProvideAnalyzer>;

namespace Cratis.Arc.CodeAnalysis.for_CommandProvideAnalyzer.for_ARC0005;

public class when_a_tuple_element_is_unused
{
    [Theory]
    [InlineData("(UsedData Used, UnusedData Unused)")]
    [InlineData("Cratis.Monads.Result<UsedData, UnusedData>")]
    [InlineData("Cratis.Monads.Catch<UsedData, UnusedData>")]
    public async Task should_report_the_unused_provided_value(string returnType) => await VerifyCS.VerifyAnalyzerAsync($@"
using Cratis.Arc.Commands.ModelBound;

namespace Cratis.Monads
{{
    public record Result<TValue, TError>;
    public record Catch<TValue, TError>;
}}

namespace TestNamespace
{{
    public class UsedData {{ }}
    public class UnusedData {{ }}

    [Command]
    public record CreateOrder
    {{
        public {returnType} {{|#0:Provide|}}() => default!;
        public void Handle(UsedData used) {{ }}
    }}
}}
",
        VerifyCS.Diagnostic("ARC0005")
            .WithSeverity(Microsoft.CodeAnalysis.DiagnosticSeverity.Warning)
            .WithLocation(0)
            .WithArguments("UnusedData", "CreateOrder"));
}
