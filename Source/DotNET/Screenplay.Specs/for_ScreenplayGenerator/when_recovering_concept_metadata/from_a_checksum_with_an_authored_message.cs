// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_recovering_concept_metadata;

public class from_a_checksum_with_an_authored_message : a_validated_generation
{
    [Theory]
    [InlineData("Invoice reference is invalid")]
    [InlineData("A value must end in the exact 'mod97' check digits.")]
    public void should_keep_a_message_that_is_not_the_default_for_the_rule(string message)
    {
        var validation = $$"""
            RuleFor(_ => _.Value).Must(value => value is null || global::Cratis.Concepts.GenerateValue.HasValidChecksum(value, global::Cratis.Concepts.Checksum.Luhn)).WithMessage("{{message}}");
            """;
        Generate((Analyzed.SlicePath, ValidatedSource("GenerateValue.Pattern(\"[0-9]{20}\")", validation)));

        var rule = Assert.Single(Result.Model.Concepts.Single(concept => concept.Name == "AuthorId").Validations);
        rule.Message.ShouldEqual(message);
        Result.Source.ShouldContain($"message \"{message}\"");
        AssertDocument();
    }
}
