// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_stating_marked_values;

public class in_a_generation_pin : a_generated_document
{
    const string Command = """
        using System;
        using Cratis.Arc.Commands.ModelBound;
        using Cratis.Chronicle.Compliance.GDPR;
        using Cratis.Concepts;
        using FluentValidation;
        namespace Library.Authors.Registration;
        [PII] public record ReceiptId(Guid Value) : ConceptAs<Guid>(Value), IGeneratable<ReceiptId>
        {
            public ReceiptId(string value) : this(Guid.Parse(value)) { }
            public static ReceiptId New() => new(GenerateValue.Uuid());
        }
        [Command] public record AllocateReceipt(string Name)
        {
            public string Handle([GeneratedValue] ReceiptId receipt) => Name;
        }
        """;
    const string Testing = """
        using System.Threading.Tasks;
        using Cratis.Arc.Commands;
        namespace Cratis.Arc.Testing.Commands;
        public class CommandScenario<TCommand>
        {
            public Task<CommandResult> Execute(TCommand command) => Task.FromResult(new CommandResult());
        }
        """;
    const string Scenario = """
        using System;
        using System.Threading.Tasks;
        using Cratis.Arc.Commands;
        using Cratis.Arc.Testing.Commands;
        using Xunit;
        namespace Library.Authors.Registration.when_allocating;
        public class and_a_receipt_is_pinned
        {
            readonly CommandScenario<AllocateReceipt> _scenario = new();
            CommandResult _result = null!;
            void Establish() => _scenario.PinGeneratedValue("receipt", new ReceiptId("f5a0c7ef-2e5f-4c4d-8d25-62b477b75f4e"));
            async Task Because() => _result = await _scenario.Execute(new AllocateReceipt("ordinary"));
            [Fact] void should_return_the_name() => Assert.Equal("ordinary", ((CommandResult<string>)_result).Response);
        }
        """;

    [Theory]
    [InlineData(MarkedScenarioValues.Keep)]
    [InlineData(MarkedScenarioValues.LeaveOut)]
    public void should_apply_the_setting_to_the_whole_scenario(MarkedScenarioValues setting)
    {
        Generate(
            new ScreenplayOptions { MarkedScenarioValues = setting },
            (Analyzed.SlicePath, Command),
            ("Library/Testing/Scenario.cs", Testing),
            ("Library/Testing/Pins.cs", GeneratedValueSources.Pins),
            ("Library/Authors/Registration/when_allocating/and_a_receipt_is_pinned.cs", Scenario));

        var kept = setting == MarkedScenarioValues.Keep;
        Result.Source.Contains("specification WhenAllocatingAndAReceiptIsPinned", StringComparison.Ordinal).ShouldEqual(kept);
        Result.Source.Contains(MarkedScenarioSources.Uuid, StringComparison.OrdinalIgnoreCase).ShouldEqual(kept);
        if (!kept)
        {
            Result.Diagnostics.ShouldContain(diagnostic => diagnostic.Code == ScreenplayDiagnosticCodes.UnreadableSpecification &&
                diagnostic.Message.Contains("'receipt'", StringComparison.Ordinal));
        }

        Result.Diagnostics.ShouldNotContain(diagnostic => diagnostic.Message.Contains(MarkedScenarioSources.Uuid, StringComparison.OrdinalIgnoreCase));
    }
}
