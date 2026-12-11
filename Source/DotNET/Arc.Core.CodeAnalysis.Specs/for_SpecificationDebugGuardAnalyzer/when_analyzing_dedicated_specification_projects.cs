// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.CodeAnalysis.for_SpecificationDebugGuardAnalyzer;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class when_analyzing_dedicated_specification_projects : given.an_application_compilation
{
    const string Source = "namespace App { public class when_doing_it : Cratis.Specifications.Specification { } }";

    [Theory]
    [InlineData("MyApplication.Specs")]
    [InlineData("MyApplication.Tests")]
    async Task should_exempt_projects_named_as_specification_projects(string assemblyName)
    {
        (await Analyze("/app/Specs/Placing.cs", Source, assemblyName: assemblyName)).ShouldBeEmpty();
    }

    [Fact]
    async Task should_exempt_projects_referencing_a_test_framework()
    {
        (await Analyze("/app/Specs/Placing.cs", Source, extraReferences: ReferenceNamed("xunit.v3.core"))).ShouldBeEmpty();
    }

    [Fact]
    async Task should_exempt_projects_declared_dedicated_by_option()
    {
        var options = new Dictionary<string, string> { [SpecificationDebugGuardAnalyzer.DedicatedProjectOption] = "true" };
        (await Analyze("/app/Specs/Placing.cs", Source, options: options)).ShouldBeEmpty();
    }

    [Fact]
    async Task should_not_exempt_an_application_project()
    {
        (await Analyze("/app/Specs/Placing.cs", Source)).Length.ShouldEqual(1);
    }
}
