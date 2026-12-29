// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Arc.Screenplay.Reporting;

namespace Cratis.Arc.Screenplay.for_ScreenplayReportGenerator;

public class when_classifying_generation_diagnostics : Specification
{
    [Fact]
    void should_classify_every_declared_diagnostic_code()
    {
        var codes = typeof(ScreenplayDiagnosticCodes).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToArray();
        codes.ShouldNotBeEmpty();
        Catch.Exception(() => Array.ForEach(codes, code => _ = DiagnosticOutcomes.For(code))).ShouldBeNull();
    }
}
