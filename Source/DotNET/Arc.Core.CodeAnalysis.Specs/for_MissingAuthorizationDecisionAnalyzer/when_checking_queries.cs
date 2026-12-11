// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.CodeAnalysis.for_MissingAuthorizationDecisionAnalyzer;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class when_checking_queries : given.an_application_source
{
    [Fact]
    async Task should_report_an_exposed_query_without_a_decision() =>
        (await Analyze("[ReadModel] public record Account(string Name) { public static IEnumerable<Account> All() => []; }"))
            .ShouldEqual([Query("All")]);

    [Fact]
    async Task should_be_silent_when_the_analyzer_is_not_enabled() =>
        (await Analyze("[ReadModel] public record Account(string Name) { public static IEnumerable<Account> All() => []; }", enabled: false)).ShouldBeEmpty();

    [Theory]
    [InlineData("[Authorize]")]
    [InlineData("[AllowAnonymous]")]
    async Task should_accept_a_class_level_decision(string attribute) =>
        (await Analyze($"[ReadModel] {attribute} public record Account(string Name) {{ public static IEnumerable<Account> All() => []; }}")).ShouldBeEmpty();

    [Theory]
    [InlineData("[Authorize]")]
    [InlineData("[AllowAnonymous]")]
    [InlineData("[Roles(\"a\")]")]
    async Task should_accept_a_method_level_decision(string attribute) =>
        (await Analyze($"[ReadModel] public record Account(string Name) {{ {attribute} public static IEnumerable<Account> All() => []; }}")).ShouldBeEmpty();

    [Fact]
    async Task should_report_only_the_methods_without_a_decision_when_the_class_has_none() =>
        (await Analyze("[ReadModel] public record Account(string Name) { [AllowAnonymous] public static IEnumerable<Account> Open() => []; public static Account Closed() => null!; }"))
            .ShouldEqual([Query("Closed")]);

    [Fact]
    async Task should_accept_a_decision_on_a_base_type_of_the_read_model() =>
        (await Analyze("[Authorize] public class Base { } [ReadModel] public class Account : Base { public static IEnumerable<Account> All() => []; }")).ShouldBeEmpty();

    [Fact]
    async Task should_treat_inherited_read_model_metadata_as_exposing_queries() =>
        (await Analyze("[ReadModel] public class Base { } public class Account : Base { public static IEnumerable<Account> All() => []; }"))
            .ShouldEqual([Query("All")]);

    [Fact]
    async Task should_not_report_methods_that_arc_does_not_expose() =>
        (await Analyze("""
            [ReadModel] public record Account(string Name)
            {
                public IEnumerable<Account> Instance() => [];
                static IEnumerable<Account> Private() => [];
                public static string WrongShape() => string.Empty;
                public static IEnumerable<T> Generic<T>() => [];
                public static Account WithSelf(Account other) => other;
            }
            public record NotAReadModel { public static IEnumerable<NotAReadModel> All() => []; }
            """)).ShouldBeEmpty();

    [Fact]
    async Task should_report_only_marked_methods_when_query_selection_is_opted_in() =>
        (await Analyze("""
            [ReadModel(RequireQueryAttribute = true)] public record Account(string Name)
            {
                [Query] public static IEnumerable<Account> Marked() => [];
                public static IEnumerable<Account> Unmarked() => [];
            }
            """)).ShouldEqual([Query("Marked")]);

    [Fact]
    async Task should_apply_inherited_query_selection_opt_in() =>
        (await Analyze("""
            [ReadModel(RequireQueryAttribute = true)] public class Base { }
            public class Account : Base
            {
                [Query] public static IEnumerable<Account> Marked() => [];
                public static IEnumerable<Account> Unmarked() => [];
            }
            """)).ShouldEqual([Query("Marked")]);
}
