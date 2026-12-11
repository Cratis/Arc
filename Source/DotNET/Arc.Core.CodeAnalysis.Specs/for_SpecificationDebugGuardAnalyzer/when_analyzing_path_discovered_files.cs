// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.CodeAnalysis.for_SpecificationDebugGuardAnalyzer;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class when_analyzing_path_discovered_files : given.an_application_compilation
{
    const string Unguarded = "namespace App { public class Thing { } }";

    [Theory]
    [InlineData("/app/Orders/for_Order/when_placing.cs")]
    [InlineData("/app/Orders/Specs/Placing.cs")]
    [InlineData("C:\\app\\Specs\\Placing.cs")]
    async Task should_report_an_unguarded_file_in_a_specification_folder(string path)
    {
        var diagnostics = await Analyze(path, Unguarded);
        diagnostics.Select(d => d.Id).ShouldEqual(["ARC0033"]);
    }

    [Fact]
    async Task should_ignore_an_unguarded_file_outside_specification_folders()
    {
        (await Analyze("/app/Orders/Order.cs", Unguarded)).ShouldBeEmpty();
    }

    [Fact]
    async Task should_honor_configured_path_patterns()
    {
        var options = new Dictionary<string, string> { [SpecificationDebugGuardAnalyzer.PathPatternsOption] = "Behaviors" };
        (await Analyze("/app/Behaviors/A.cs", Unguarded, options: options)).Length.ShouldEqual(1);
        (await Analyze("/app/Specs/A.cs", Unguarded, options: options)).ShouldBeEmpty();
    }
}
