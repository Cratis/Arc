// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.CodeAnalysis;

namespace Cratis.Arc.CodeAnalysis.for_SpecificationDebugGuardAnalyzer;

#pragma warning disable MA0136 // Compiler fixture behavior is independent of line endings.

public class when_analyzing_framework_derived_specifications : given.an_application_compilation
{
    const string Source = "namespace App { public class when_doing_it : Cratis.Specifications.Specification { } }";

    [Fact]
    async Task should_report_an_unguarded_specification_class_outside_specification_folders()
    {
        (await Analyze("/app/Orders/Placing.cs", Source)).Select(d => d.Id).ShouldEqual(["ARC0033"]);
    }

    [Fact]
    async Task should_report_an_indirectly_derived_specification_class()
    {
        const string source = "namespace App { public class given_base : Cratis.Specifications.Specification { } public class when_doing_it : given_base { } }";
        (await Analyze("/app/Orders/Placing.cs", source)).Length.ShouldEqual(1);
    }

    [Fact]
    async Task should_ignore_classes_that_do_not_derive_from_the_framework()
    {
        (await Analyze("/app/Orders/Placing.cs", "namespace App { public class Specification { } public class Other : Specification { } }")).ShouldBeEmpty();
    }
}
