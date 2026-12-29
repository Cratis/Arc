// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using static Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads.from_a_command_that_only_refuses;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_protected_reads;

public class from_a_guarded_generated_response : a_protected_document
{
    const string AllocateReceiptCommand = """
        public record Receipt(Guid Value) : Cratis.Concepts.ConceptAs<Guid>(Value), Cratis.Concepts.IGeneratable<Receipt>
        {
            public static Receipt New() => new(Guid.NewGuid());
        }
        [Command, ReadProtection(ReadProtectionMode.On)]
        public record AllocateReceipt(string Id, string SourceId)
        {
            public OneOf.OneOf<Receipt, ValidationResult> Handle([LookUpBy(nameof(SourceId))] Current? current,
                [GeneratedValue("receipt", Freshness = GeneratedValueFreshness.Unguarded)] Receipt receipt)
            {
                if (current is null) return OneOf.OneOf<Receipt, ValidationResult>.FromT1(ValidationResult.Error("Current does not exist."));
                return OneOf.OneOf<Receipt, ValidationResult>.FromT0(receipt);
            }
        }
        """;

    void Because() => Generate(Library(AllocateReceiptCommand, Current));

    [Fact]
    void should_state_the_generated_response_without_a_handler()
    {
        Result.Source.ShouldContain("reads Current by sourceId");
        Result.Source.ShouldContain("receipt Receipt generated");
        Result.Source.ShouldContain("returns receipt");
        Result.Source.ShouldNotContain("handler");
        AssertBindsAtV25(Result);
        Capped.Source.ShouldContain("handler");
        Capped.Source.ShouldNotContain("returns receipt");
    }
}
