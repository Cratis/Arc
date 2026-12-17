// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.CodeAnalysis.for_SpecificationDebugGuardAnalyzer;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class when_checking_debug_guards : given.an_application_compilation
{
    const string Path = "/app/Specs/Placing.cs";
    const string Body = "namespace App { public class when_doing_it : Cratis.Specifications.Specification { } }";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_accept_a_file_completely_wrapped_in_a_debug_guard(bool debug)
    {
        const string source = "// Copyright header\n#if DEBUG\nusing System;\n" + Body + "\n#endif\n";
        (await Analyze(Path, source, debug)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_a_guard_that_leaves_usings_outside(bool debug)
    {
        const string source = "using System;\n#if DEBUG\n" + Body + "\n#endif\n";
        (await Analyze(Path, source, debug)).Length.ShouldEqual(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_a_guard_that_ends_before_the_last_type(bool debug)
    {
        const string source = "#if DEBUG\n" + Body + "\n#endif\nnamespace App { public class Other { } }\n";
        (await Analyze(Path, source, debug)).Length.ShouldEqual(1);
    }

    [Theory]
    [InlineData("#if DEBUG\n{0}\n#else\nnamespace App { public class Shipped { } }\n#endif\n")]
    [InlineData("#if !DEBUG\n{0}\n#endif\n")]
    [InlineData("#if TRACE\n{0}\n#endif\n")]
    [InlineData("{0}\n")]
    async Task should_report_guards_that_do_not_exclude_release(string template)
    {
        var source = template.Replace("{0}", Body);
        (await Analyze(Path, source)).Length.ShouldEqual(1);
    }

    [Theory]
    [InlineData("#if !DEBUG", false)]
    [InlineData("#if !DEBUG", true)]
    [InlineData("#if RELEASE", false)]
    [InlineData("#if RELEASE", true)]
    async Task should_report_conditional_code_after_the_guard_in_every_configuration(string condition, bool debug)
    {
        var source = "#if DEBUG\n" + Body + "\n#endif\n" + condition + "\nnamespace App { public class Shipped { } }\n#endif\n";
        (await Analyze(Path, source, debug)).Length.ShouldEqual(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_accept_comments_in_conditional_text_after_the_guard(bool debug)
    {
        const string source = "#if DEBUG\n" + Body + "\n#endif\n#if !DEBUG\n// Nothing ships here.\n#endif\n";
        (await Analyze(Path, source, debug)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_accept_a_comment_split_by_directives_in_conditional_text_after_the_guard(bool debug)
    {
        const string source = "#if DEBUG\n" + Body + "\n#endif\n#if !DEBUG\n/*\n#region Example\ncomment\n#endregion\n*/\n#endif\n";
        (await Analyze(Path, source, debug)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_report_a_file_whose_specification_is_only_declared_in_debug(bool debug)
    {
        const string source = "#if DEBUG\n" + Body + "\n#endif\n#if !DEBUG\nnamespace App { public class Shipped { } }\n#endif\n";
        (await Analyze("/app/Spec.cs", source, debug)).Length.ShouldEqual(1);
    }
}
