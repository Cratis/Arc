// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating;

public class with_namespace_scoped_secret : given.a_compliance_document
{
    void Because() => GenerateSecret("Namespace");

    [Fact] void should_keep_the_secret_marker() => Result.Source.ShouldContain("concept ApiKey : String secret");
    [Fact] void should_state_the_scope() => Result.Source.ShouldContain("secret scope namespace");
    [Fact] void should_not_report_scope_loss() => Result.Diagnostics.Where(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.EncryptionScopeNotRepresentable).ShouldBeEmpty();
    [Fact] void should_bind_the_secret_scope() => Bound.Value!.Model.Application.Concepts.Single(concept => concept.Name == "ApiKey").Compliance?.Secret?.Scope.ShouldEqual("namespace");
    [Fact] void should_bind_without_warnings() => Bound.Diagnostics.Where(diagnostic => diagnostic.Severity == Cratis.Screenplay.Diagnostics.DiagnosticSeverity.Warning).ShouldBeEmpty();
    [Fact] void should_compile_and_round_trip() => AssertComplianceDocument();
}
