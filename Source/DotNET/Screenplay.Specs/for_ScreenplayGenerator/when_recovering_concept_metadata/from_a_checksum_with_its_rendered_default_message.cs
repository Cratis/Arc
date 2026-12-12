// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;
using Cratis.Arc.Screenplay.Model;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_concept_metadata;

public class from_a_checksum_with_its_rendered_default_message : a_validated_generation
{
    [Theory]
    [InlineData("Luhn", "luhn")]
    [InlineData("Mod11", "mod11")]
    [InlineData("Mod97", "mod97")]
    public void should_recover_the_rule_without_an_authored_message(string algorithm, string name)
    {
        var validation = $$"""
            RuleFor(_ => _.Value).Must(value => value is null || global::Cratis.Concepts.GenerateValue.HasValidChecksum(value, global::Cratis.Concepts.Checksum.{{algorithm}})).WithMessage("A value must end in the exact '{{name}}' check digits.");
            """;
        Generate((Analyzed.SlicePath, ValidatedSource("GenerateValue.Pattern(\"[0-9]{20}\")", validation)));

        var rule = Assert.Single(Result.Model.Concepts.Single(concept => concept.Name == "AuthorId").Validations);
        rule.Kind.ShouldEqual(ValidationRuleKind.Checksum);
        rule.Value.ShouldEqual(name);
        rule.Message.ShouldBeNull();
        Result.Source.ShouldContain($"checksum {name}");
        Result.Source.ShouldNotContain($"checksum {name} message");
        AssertDocument();
    }
}
