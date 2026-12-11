// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.CodeAnalysis.for_MissingAuthorizationDecisionAnalyzer;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class when_checking_commands : given.an_application_source
{
    [Fact]
    async Task should_report_a_command_without_a_decision() =>
        (await Analyze("[Command] public record Undecided(string Id) { public void Handle() { } }"))
            .ShouldEqual([Command("Undecided")]);

    [Fact]
    async Task should_be_silent_when_the_analyzer_is_not_enabled() =>
        (await Analyze("[Command] public record Undecided(string Id) { public void Handle() { } }", enabled: false)).ShouldBeEmpty();

    [Theory]
    [InlineData("[Authorize]")]
    [InlineData("[Authorize(Roles = \"a\")]")]
    [InlineData("[Roles(\"a\")]")]
    [InlineData("[AllowAnonymous]")]
    async Task should_accept_a_class_level_decision(string attribute) =>
        (await Analyze($"[Command] {attribute} public record Decided(string Id) {{ public void Handle() {{ }} }}")).ShouldBeEmpty();

    [Fact]
    async Task should_accept_a_decision_inherited_from_a_base_type() =>
        (await Analyze("[Authorize] public abstract class Base { } [Command] public class Derived : Base { public void Handle() { } }")).ShouldBeEmpty();

    [Fact]
    async Task should_not_report_types_that_are_not_commands() =>
        (await Analyze("public record NoAttribute { public void Handle() { } } [Command] public record NoHandle(string Id);")).ShouldBeEmpty();

    [Fact]
    async Task should_not_count_scope_requirements_as_a_decision() =>
        (await Analyze("[Command] [RequiresScope(\"x\")] public record Scoped(string Id) { public void Handle() { } }"))
            .ShouldEqual([Command("Scoped")]);

    [Fact]
    async Task should_not_count_aspnet_attributes_without_the_aspnet_integration() =>
        (await Analyze("[Command] [Microsoft.AspNetCore.Authorization.Authorize] public record Ignored(string Id) { public void Handle() { } }", extraSource: AspNetAttributes))
            .ShouldEqual([Command("Ignored")]);

    const string AspNetAttributes = "namespace Microsoft.AspNetCore.Authorization { public class AuthorizeAttribute : System.Attribute { } public class AllowAnonymousAttribute : System.Attribute { } }";
}
