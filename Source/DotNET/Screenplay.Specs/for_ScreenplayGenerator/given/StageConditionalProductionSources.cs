// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

/// <summary>Stage's conditional production handlers, with their compilation dependencies.</summary>
internal static class StageConditionalProductionSources
{
    const string Imports = """
        global using System;
        global using System.Collections.Generic;
        global using System.Threading.Tasks;
        global using Cratis.Arc.Authorization;
        global using Cratis.Arc.Commands;
        global using Cratis.Arc.Commands.ModelBound;
        global using Cratis.Arc.Queries.ModelBound;
        global using Cratis.Arc.Validation;
        global using Cratis.Chronicle.Events;
        global using Cratis.Chronicle.EventSequences;
        global using Cratis.Chronicle.Keys;
        global using Cratis.Chronicle.ReadModels;
        global using Cratis.Chronicle.Projections;
        global using Cratis.Concepts;
        global using FluentValidation;
        """;

    const string Date = """
        namespace DateComparisonsCorpus_V26.Scheduling.Windows.Calendar;

        /// <summary>
        /// Represents the KeepDate command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Day">The day.</param>
        [Command]
        [AllowAnonymous]
        public record KeepDate(string Id, DateOnly Day) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the KeepDate command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public IEnumerable<EventForEventSourceId> Handle()
            {
                var stageProduces0 = (Day.CompareTo(new DateOnly(2026, 1, 1)) > 0);
                var stageEvents = new List<EventForEventSourceId>();
                if (stageProduces0)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new DateKept()));
                }
                return stageEvents;
            }
        }

        /// <summary>
        /// Records that date kept.
        /// </summary>
        [EventType]
        public record DateKept();
        """;

    const string Window = """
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

    const string Flag = """
        using UuidComparisonsCorpus_V28.Common;

        namespace UuidComparisonsCorpus_V28.Access.Approvals.Flag;

        /// <summary>
        /// Represents the FlagMember command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Member">The member.</param>
        [Command]
        [AllowAnonymous]
        public record FlagMember(string Id, MemberId Member) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the FlagMember command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public IEnumerable<EventForEventSourceId> Handle()
            {
                var stageProduces0 = (object.Equals(Member.Value, Guid.Parse("a1111111-1111-4111-8111-111111111111")));
                var stageEvents = new List<EventForEventSourceId>();
                if (stageProduces0)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new MemberFlagged()));
                }
                return stageEvents;
            }
        }

        /// <summary>
        /// Records that member flagged.
        /// </summary>
        [EventType]
        public record MemberFlagged();
        """;

    const string FlagMemberId = """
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

    const string UuidUpdate = """
        using EsmGoldenVectors_V28.Common;
        using EsmGoldenVectors_V28.M.F.Lookup;
        using OneOf;

        namespace EsmGoldenVectors_V28.M.F.Write;

        /// <summary>
        /// Represents the Update command.
        /// </summary>
        /// <param name="RequestedBy">The requested by.</param>
        /// <param name="Plant">The plant.</param>
        /// <param name="Raw">The raw.</param>
        /// <param name="Other">The other.</param>
        /// <param name="Id">The id.</param>
        /// <param name="Note">The note.</param>
        /// <param name="OptionalMember">The optional member.</param>
        /// <param name="ApprovedBy">The approved by.</param>
        /// <param name="Members">The members.</param>
        [Command]
        [BlockOnValidationSeverity(ValidationResultSeverity.Error)]
        [AllowAnonymous]
        public record Update(MemberId RequestedBy, PlantId Plant, Guid Raw, Guid Other, string Id, string Note, MemberId? OptionalMember, MemberId ApprovedBy, IReadOnlyList<MemberId> Members) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Update command.
            /// </summary>
            /// <param name="view">The View decision read.</param>
            /// <returns>The modeled command outcome.</returns>
            public OneOf<IEnumerable<EventForEventSourceId>, ValidationResult> Handle([LookUpBy(nameof(Update.Id))] View? view)
            {
                if (view is null) return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("View does not exist."));
                if (!(((object.Equals(RequestedBy.Value, Guid.Parse("3f2504e0-4f89-41d3-9a0c-0305e82c3301"))) && (!object.Equals(view.MemberId.Value, RequestedBy.Value))) && (object.Equals(Raw, Other)))) return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("Command requirement was not met."));
                var stageProduces0 = true;
                var stageProduces1 = (!object.Equals(ApprovedBy.Value, RequestedBy.Value));
                var stageEvents = new List<EventForEventSourceId>();
                if (stageProduces0)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new Recorded(RequestedBy)));
                }
                if (stageProduces1)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new Noted()));
                }
                return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT0(stageEvents);
            }
        }

        /// <summary>
        /// Records that removed.
        /// </summary>
        [EventType]
        public record Removed();

        /// <summary>
        /// Records that noted.
        /// </summary>
        [EventType]
        public record Noted();

        /// <summary>
        /// Records that recorded.
        /// </summary>
        /// <param name="MemberId">The member id.</param>
        [EventType]
        public record Recorded(MemberId MemberId);
        """;

    const string UpdateMemberId = """
        namespace EsmGoldenVectors_V28.Common;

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

    const string UpdatePlantId = """
        namespace EsmGoldenVectors_V28.Common;

        /// <summary>
        /// Represents plant id.
        /// </summary>
        /// <param name="Value">The underlying value.</param>
        public record PlantId(Guid Value) : ConceptAs<Guid>(Value)
        {
            /// <summary>
            /// Represents an unset plant id.
            /// </summary>
            public static readonly PlantId NotSet = new(Guid.Empty);

            /// <summary>
            /// Converts the concept to its underlying value.
            /// </summary>
            /// <param name="value">The concept to convert.</param>
            /// <returns>The underlying value.</returns>
            public static implicit operator Guid(PlantId value) => value.Value;
            /// <summary>
            /// Converts a value to PlantId.
            /// </summary>
            /// <param name="value">The underlying value.</param>
            /// <returns>The concept wrapping the value.</returns>
            public static implicit operator PlantId(Guid value) => new(value);
        }
        """;

    const string UpdateView = """
        using EsmGoldenVectors_V28.Common;
        using EsmGoldenVectors_V28.M.F.Write;

        namespace EsmGoldenVectors_V28.M.F.Lookup;

        /// <summary>
        /// Represents view.
        /// </summary>
        /// <param name="Owner">The owner.</param>
        /// <param name="MemberId">The member id.</param>
        /// <param name="Id">The id.</param>
        [ReadModel]
        public record View(MemberId? Owner, MemberId MemberId, [Key] string Id)
        {

            /// <summary>
            /// Queries view through Get.
            /// </summary>
            /// <param name="readModels">The read-model store.</param>
            /// <param name="id">The id to query.</param>
            /// <returns>The matching read-model result.</returns>
            [AllowAnonymous]
            public static async Task<View?> Get(IReadModels readModels, EventSourceId id) => await readModels.GetInstanceById<View>(id);
        }

        #pragma warning disable CHR0029, CHR0042
        /// <summary>
        /// Projects events onto View.
        /// </summary>
        public class Build : IProjectionFor<View>
        {
            /// <summary>
            /// Defines the event transitions for this projection.
            /// </summary>
            /// <param name="builder">The projection builder.</param>
            public void Define(IProjectionBuilderFor<View> builder)
            {
                builder.NoAutoMap();
                builder.From<Recorded>(from =>
                {
                    // Explicit mappings preserve the bound projection; no event-to-model AutoMap is inferred.
                    from.Set(model => model.Id).ToEventSourceId();
                    from.Set(model => model.MemberId).To(evt => evt.MemberId);
                }
                );
                builder.RemovedWith<Removed>(removed =>
                {
                }
                );
            }
        }
        #pragma warning restore CHR0029, CHR0042
        """;

    /// <summary>Gets the Stage handlers and their supporting sources for a corpus vector.</summary>
    /// <param name="command">The name of the Stage command.</param>
    /// <param name="rewrite">An optional change to the handler under test for a refusal or alternate predicate.</param>
    /// <returns>The source compilation units.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The command does not have a fixture.</exception>
    internal static (string Path, string Text)[] For(string command, Func<string, string>? rewrite = null)
    {
        var (source, dependencies) = command switch
        {
            "KeepDate" => (Date, Array.Empty<(string, string)>()),
            "KeepWindow" => (Window, []),
            "FlagMember" => (Flag, new[] { ("Library/Common/MemberId.cs", FlagMemberId) }),
            "Update" => (UuidUpdate, new[]
            {
                ("Library/Common/MemberId.cs", UpdateMemberId),
                ("Library/Common/PlantId.cs", UpdatePlantId),
                ("Library/Feature/Lookup/View.cs", UpdateView),
            }),
            _ => throw new ArgumentOutOfRangeException(nameof(command)),
        };
        return [("Library/Imports.cs", Imports), (Analyzed.SlicePath, rewrite?.Invoke(source) ?? source), .. dependencies];
    }
}
