// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

/// <summary>Command validators from the four Stage corpus entries that lose whole-command requirements.</summary>
internal static class StageRequirementSources
{
    const string Imports = """
        global using System;
        global using System.Collections.Generic;
        global using Cratis.Arc.Authorization;
        global using Cratis.Arc.Commands;
        global using Cratis.Arc.Commands.ModelBound;
        global using Cratis.Arc.Validation;
        global using Cratis.Chronicle.Events;
        global using Cratis.Chronicle.EventSequences;
        global using Cratis.Concepts;
        global using FluentValidation;
        """;

    const string Window = """
        using DateComparisonsCorpus_V26.Common;

        namespace DateComparisonsCorpus_V26.Scheduling.Windows.Keep;

        /// <summary>
        /// Represents the KeepWindow command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="From">The from.</param>
        /// <param name="To">The to.</param>
        [Command]
        [BlockOnValidationSeverity(ValidationResultSeverity.Error)]
        [AllowAnonymous]
        public record KeepWindow(string Id, [property: ExplicitOffset] Instant From, [property: ExplicitOffset] Instant To) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the KeepWindow command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public WindowKept Handle() => new(To);
        }

        /// <summary>
        /// Records that window kept.
        /// </summary>
        /// <param name="To">The to.</param>
        [EventType]
        public record WindowKept(Instant To);

        /// <summary>
        /// Validates keep window.
        /// </summary>
        public class KeepWindowValidator : CommandValidator<KeepWindow>
        {
            /// <summary>
            /// Initializes validation rules for KeepWindow.
            /// </summary>
            public KeepWindowValidator()
            {
                RuleFor(_ => _).Must(command => (command.To.Value.CompareTo(command.From.Value) >= 0)).WithMessage("Window must not be inverted.");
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

    const string Approve = """
        using UuidComparisonsCorpus_V28.Common;

        namespace UuidComparisonsCorpus_V28.Access.Approvals.Approve;

        /// <summary>
        /// Represents the ApproveRequest command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="RequestedBy">The requested by.</param>
        /// <param name="ApprovedBy">The approved by.</param>
        [Command]
        [BlockOnValidationSeverity(ValidationResultSeverity.Error)]
        [AllowAnonymous]
        public record ApproveRequest(string Id, MemberId RequestedBy, MemberId ApprovedBy) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the ApproveRequest command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public RequestApproved Handle() => new(ApprovedBy);
        }

        /// <summary>
        /// Records that request approved.
        /// </summary>
        /// <param name="ApprovedBy">The approved by.</param>
        [EventType]
        public record RequestApproved(MemberId ApprovedBy);

        /// <summary>
        /// Validates approve request.
        /// </summary>
        public class ApproveRequestValidator : CommandValidator<ApproveRequest>
        {
            /// <summary>
            /// Initializes validation rules for ApproveRequest.
            /// </summary>
            public ApproveRequestValidator()
            {
                RuleFor(_ => _).Must(command => (!object.Equals(command.ApprovedBy.Value, command.RequestedBy.Value))).WithMessage("Approver must differ from requester.");
            }
        }
        """;

    const string Match = """
        using UuidComparisonsCorpus_V28.Common;

        namespace UuidComparisonsCorpus_V28.Access.Approvals.Match;

        /// <summary>
        /// Represents the MatchMember command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Member">The member.</param>
        /// <param name="Raw">The raw.</param>
        [Command]
        [BlockOnValidationSeverity(ValidationResultSeverity.Error)]
        [AllowAnonymous]
        public record MatchMember(string Id, MemberId Member, Guid Raw) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the MatchMember command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public MemberMatched Handle() => new();
        }

        /// <summary>
        /// Records that member matched.
        /// </summary>
        [EventType]
        public record MemberMatched();

        /// <summary>
        /// Validates match member.
        /// </summary>
        public class MatchMemberValidator : CommandValidator<MatchMember>
        {
            /// <summary>
            /// Initializes validation rules for MatchMember.
            /// </summary>
            public MatchMemberValidator()
            {
                RuleFor(_ => _).Must(command => (object.Equals(command.Raw, command.Member.Value))).WithMessage("The values must match.");
            }
        }
        """;

    const string MemberId = """
        namespace UuidComparisonsCorpus_V28.Common;

        /// <summary>
        /// Represents member id.
        /// </summary>
        /// <param name="Value">The underlying value.</param>
        public record MemberId(Guid Value) : ConceptAs<Guid>(Value)
        {
            /// <summary>
            /// Represents an unset member id.
            /// </summary>
            public static readonly MemberId NotSet = new(Guid.Empty);

            /// <summary>
            /// Converts the concept to its underlying value.
            /// </summary>
            /// <param name="value">The concept to convert.</param>
            /// <returns>The underlying value.</returns>
            public static implicit operator Guid(MemberId value) => value.Value;
            /// <summary>
            /// Converts a value to MemberId.
            /// </summary>
            /// <param name="value">The underlying value.</param>
            /// <returns>The concept wrapping the value.</returns>
            public static implicit operator MemberId(Guid value) => new(value);
        }
        """;

    const string Golden = """
        namespace EsmGoldenVectors_V26.Scheduling.Windows.KeepWindow;

        /// <summary>
        /// Represents the KeepWindow command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="To">The to.</param>
        /// <param name="Date">The date.</param>
        /// <param name="From">The from.</param>
        [Command]
        [BlockOnValidationSeverity(ValidationResultSeverity.Error)]
        [AllowAnonymous]
        public record KeepWindow(string Id, [property: ExplicitOffset] DateTimeOffset To, DateOnly Date, [property: ExplicitOffset] DateTimeOffset From) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the KeepWindow command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public IEnumerable<EventForEventSourceId> Handle()
            {
                var stageProduces0 = true;
                var stageProduces1 = (Date.CompareTo(new DateOnly(2026, 1, 1)) >= 0);
                var stageEvents = new List<EventForEventSourceId>();
                if (stageProduces0)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new WindowKept(To)));
                }
                if (stageProduces1)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new WindowDated()));
                }
                return stageEvents;
            }
        }

        /// <summary>
        /// Records that window kept.
        /// </summary>
        /// <param name="To">The to.</param>
        [EventType]
        public record WindowKept(DateTimeOffset To);

        /// <summary>
        /// Records that window dated.
        /// </summary>
        [EventType]
        public record WindowDated();

        /// <summary>
        /// Validates keep window.
        /// </summary>
        public class KeepWindowValidator : CommandValidator<KeepWindow>
        {
            /// <summary>
            /// Initializes validation rules for KeepWindow.
            /// </summary>
            public KeepWindowValidator()
            {
                RuleFor(_ => _.To).Must(value => value.CompareTo(new DateTimeOffset(639028224000000000L, TimeSpan.Zero)) >= 0).WithMessage("A value must be at least '2026-01-01T00:00:00.0000000Z'.");
                RuleFor(_ => _).Must(command => (command.To.CompareTo(command.From) >= 0)).WithMessage("Command requirement was not met.");
            }
        }
        """;

    /// <summary>Gets the Stage command, imports and any concept declaration it needs.</summary>
    /// <param name="source">The corpus case to compile.</param>
    /// <param name="edit">An optional transformation of the command source for refusal specifications.</param>
    /// <returns>The compilation sources.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The case is not in the corpus.</exception>
    public static (string Path, string Text)[] For(string source, Func<string, string>? edit = null)
    {
        var (path, text, concept) = source switch
        {
            "Window" => ("Library/Scheduling/Windows/Keep/Keep.cs", Window, ("Library/Common/Instant.cs", Instant)),
            "Approve" => ("Library/Access/Approvals/Approve/Approve.cs", Approve, ("Library/Common/MemberId.cs", MemberId)),
            "Match" => ("Library/Access/Approvals/Match/Match.cs", Match, ("Library/Common/MemberId.cs", MemberId)),
            "Golden" => ("Library/Scheduling/Windows/KeepWindow/KeepWindow.cs", Golden, default),
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
        (string Path, string Text)[] sources = [("Library/GlobalUsings.cs", Imports), (path, edit is null ? text : edit(text))];
        return concept == default ? sources : [.. sources, concept];
    }
}
