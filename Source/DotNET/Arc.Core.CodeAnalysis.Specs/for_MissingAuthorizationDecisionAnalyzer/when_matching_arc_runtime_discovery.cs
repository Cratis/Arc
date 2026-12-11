// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.CodeAnalysis.for_MissingAuthorizationDecisionAnalyzer;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class when_matching_arc_runtime_discovery : given.an_application_source
{
    const string NonInheritedAuthorize = "[System.AttributeUsage(System.AttributeTargets.Class, Inherited = false)] public sealed class OnlyHereAttribute : AuthorizeAttribute { }";

    [Fact]
    async Task should_not_honor_a_base_decision_whose_attribute_is_not_inherited_by_commands() =>
        (await Analyze("[OnlyHere] public class Base { } [Command] public class Derived : Base { public void Handle() { } }", extraSource: NonInheritedAuthorize))
            .ShouldEqual([Command("Derived")]);

    [Fact]
    async Task should_honor_a_non_inherited_decision_on_the_type_itself() =>
        (await Analyze("[Command] [OnlyHere] public class Own { public void Handle() { } }", extraSource: NonInheritedAuthorize)).ShouldBeEmpty();

    [Fact]
    async Task should_not_honor_a_base_decision_whose_attribute_is_not_inherited_by_read_models() =>
        (await Analyze("[OnlyHere] public class Base { } [ReadModel] public class Account : Base { public static IEnumerable<Account> All() => []; }", extraSource: NonInheritedAuthorize))
            .ShouldEqual([Query("All")]);

    [Fact]
    async Task should_not_report_ref_returning_queries() =>
        (await Analyze("[ReadModel] public class Account { static Account _a = new(); public static ref Account Get() => ref _a; }")).ShouldBeEmpty();

    [Fact]
    async Task should_not_report_queries_on_open_generic_read_models() =>
        (await Analyze("[ReadModel] public class Page<T> { public static IEnumerable<Page<T>> All() => []; } public class Outer<T> { [ReadModel] public class Inner { public static IEnumerable<Inner> All() => []; } }")).ShouldBeEmpty();

    [Fact]
    async Task should_report_covariant_collections_that_reflection_accepts() =>
        (await Analyze("[ReadModel] public class Account { public static IEnumerable<Special> All() => []; } public class Special : Account { }"))
            .ShouldEqual([Query("All")]);

    [Fact]
    async Task should_report_inherited_only_read_models_even_when_another_read_model_has_exact_queries() =>
        (await Analyze("""
            [ReadModel] public class Base { public static IEnumerable<Base> All() => []; }
            public class Derived : Base { public static IEnumerable<Derived> Mine() => []; }
            """)).ShouldEqual([Query("All"), Query("Mine")]);

    [Fact]
    async Task should_report_inherited_only_read_models_when_nothing_covers_the_assembly() =>
        (await Analyze("[ReadModel] public class Base { } public class Derived : Base { public static IEnumerable<Derived> Mine() => []; }"))
            .ShouldEqual([Query("Mine")]);

    [Fact]
    async Task should_report_runtime_only_shapes_even_when_an_exact_query_exists() =>
        (await Analyze("[ReadModel] public class Account { public static IEnumerable<Account> All() => []; public static IEnumerable<Special> Covariant() => []; } public class Special : Account { }"))
            .ShouldEqual([Query("All"), Query("Covariant")]);

    [Fact]
    async Task should_report_every_undecided_overload() =>
        (await Analyze("[ReadModel] public class Account { public static IEnumerable<Account> All() => []; public static IEnumerable<Account> All(string name) => []; }"))
            .ShouldEqual([Query("All"), Query("All")]);

    [Fact]
    async Task should_report_an_undecided_overload_next_to_a_decided_one() =>
        (await Analyze("[ReadModel] public class Account { [Authorize] public static IEnumerable<Account> All() => []; public static IEnumerable<Account> All(string name) => []; }"))
            .ShouldEqual([Query("All")]);

    [Fact]
    async Task should_not_count_an_unimplemented_partial_handle_as_a_handler() =>
        (await Analyze("[Command] public partial class Partial { partial void Handle(); }")).ShouldBeEmpty();

    [Fact]
    async Task should_count_an_implemented_partial_handle() =>
        (await Analyze("[Command] public partial class Partial { partial void Handle(); partial void Handle() { } }")).ShouldEqual([Command("Partial")]);

    [Fact]
    async Task should_report_a_command_split_over_user_and_generated_files_once_at_the_user_source() =>
        (await Analyze("[Command] public partial class Split { }", generatedSource: "public partial class Split { public void Handle() { } }"))
            .ShouldEqual([Command("Split")]);

    [Fact]
    async Task should_report_an_undecided_user_overload_next_to_a_generated_one() =>
        (await Analyze(
            "[ReadModel] public partial class Account { public static IEnumerable<Account> All() => []; }",
            generatedSource: "public partial class Account { public static IEnumerable<Account> All(string name) => []; }"))
            .ShouldEqual([Query("All")]);

    [Fact]
    async Task should_treat_a_tree_marked_generated_in_editorconfig_as_generated() =>
        (await Analyze(
            "[Command] public partial class Split { }",
            generatedSource: "public partial class Split { public void Handle() { } }",
            generatedFileName: "Handwritten.cs",
            markGeneratedInEditorConfig: true))
            .ShouldEqual([Command("Split")]);

    [Fact]
    async Task should_not_report_a_member_declared_only_in_a_tree_marked_generated_in_editorconfig() =>
        (await Analyze(
            "[ReadModel] public partial class Account { }",
            generatedSource: "public partial class Account { public static IEnumerable<Account> All() => []; }",
            generatedFileName: "Handwritten.cs",
            markGeneratedInEditorConfig: true)).ShouldBeEmpty();
}
