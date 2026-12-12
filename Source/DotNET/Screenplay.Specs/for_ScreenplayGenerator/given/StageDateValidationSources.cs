// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

/// <summary>
/// Supplies Stage's V26 date validation vectors.
/// </summary>
internal static class StageDateValidationSources
{
    const string Imports = """
        global using System;
        global using Cratis.Arc.Authorization;
        global using Cratis.Arc.Commands;
        global using Cratis.Arc.Commands.ModelBound;
        global using Cratis.Arc.Validation;
        global using Cratis.Chronicle.Events;
        global using Cratis.Chronicle.Keys;
        global using Cratis.Concepts;
        global using FluentValidation;
        """;

    const string CompareInstant = """
        using DateComparisonsCorpus_V26.Common;

        namespace DateComparisonsCorpus_V26.Scheduling.Windows.Compare;

        /// <summary>
        /// Represents the CompareInstant command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="At">The at.</param>
        [Command]
        [BlockOnValidationSeverity(ValidationResultSeverity.Error)]
        [AllowAnonymous]
        public record CompareInstant(string Id, [property: ExplicitOffset] Instant At) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the CompareInstant command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public InstantMatched Handle() => new(At);
        }

        /// <summary>
        /// Records that instant matched.
        /// </summary>
        /// <param name="At">The at.</param>
        [EventType]
        public record InstantMatched(Instant At);

        /// <summary>
        /// Validates compare instant.
        /// </summary>
        public class CompareInstantValidator : CommandValidator<CompareInstant>
        {
            /// <summary>
            /// Initializes validation rules for CompareInstant.
            /// </summary>
            public CompareInstantValidator()
            {
                RuleFor(_ => _.At).Must(value => value.CompareTo(new DateTimeOffset(639028224000000000L, TimeSpan.Zero)) == 0).WithMessage("The instant must match.");
            }
        }
        """;

    const string Instant = """
        namespace DateComparisonsCorpus_V26.Common;

        /// <summary>
        /// Represents instant.
        /// </summary>
        /// <param name="Value">The underlying value.</param>
        public record Instant(DateTimeOffset Value) : ConceptAs<DateTimeOffset>(Value)
        {
            /// <summary>
            /// Represents an unset instant.
            /// </summary>
            public static readonly Instant NotSet = new(DateTimeOffset.MinValue);

            /// <summary>
            /// Converts the concept to its underlying value.
            /// </summary>
            /// <param name="value">The concept to convert.</param>
            /// <returns>The underlying value.</returns>
            public static implicit operator DateTimeOffset(Instant value) => value.Value;
            /// <summary>
            /// Converts a value to Instant.
            /// </summary>
            /// <param name="value">The underlying value.</param>
            /// <returns>The concept wrapping the value.</returns>
            public static implicit operator Instant(DateTimeOffset value) => new(value);
        }
        """;

    /// <summary>
    /// Gets the command, validator and dependencies rendered by Stage.
    /// </summary>
    /// <param name="command">The command name.</param>
    /// <param name="rewrite">An optional change to the command or validator.</param>
    /// <returns>The compilation units.</returns>
    internal static (string Path, string Text)[] For(string command, Func<string, string>? rewrite = null) =>
        string.Equals(command, "CompareInstant", StringComparison.Ordinal)
            ? [("Library/Imports.cs", Imports), (Analyzed.SlicePath, rewrite?.Invoke(CompareInstant) ?? CompareInstant), ("Library/Common/Instant.cs", Instant)]
            : StageConditionalProductionSources.For(command, rewrite);
}
