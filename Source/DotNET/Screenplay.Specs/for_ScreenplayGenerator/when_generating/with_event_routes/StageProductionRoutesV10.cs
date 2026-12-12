// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

static class StageProductionRoutesV10
{
    /// <summary>
    /// Gets the ProductionRoutesV10 routing compilation units and their project imports.
    /// </summary>
    internal static (string Path, string Text)[] Sources =>
    [
        ("Routes/ProjectUsings.cs", ProjectUsings),
        ("Routes/EventSources/AccountEventSource.cs", AccountEventSource),
        ("Routes/GeneratedEventSources/StreamIds.cs", StreamIds),
        ("Routes/M/F/S/S.cs", Slice),
        ("Routes/EventSources/AccountEventSource.StreamIdParts.cs", StreamIdParts),
        ("Routes/EventSources/AccountEventSource.IdentityTypes.cs", IdentityTypes)
    ];

    const string ProjectUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.Linq;
        global using Cratis.Arc.Authorization;
        global using Cratis.Arc.Commands;
        global using Cratis.Arc.Commands.ModelBound;
        global using Cratis.Arc.Validation;
        global using Cratis.Chronicle.Events;
        global using Cratis.Chronicle.EventSequences;
        global using Cratis.Concepts;
        global using FluentValidation;
        """;

    const string AccountEventSource = """
        using Cratis.Chronicle.EventSources;

        namespace Routes.EventSources;

        /// <summary>
        /// Defines the account event source.
        /// </summary>
        [EventSource("Account")]
        [EventStream(AccountEventSource.Archive)]
        [EventStream(AccountEventSource.Base)]
        [EventStream(AccountEventSource.Notes)]
        [EventStream(AccountEventSource.Periods)]
        public class AccountEventSource : IEventSource
        {
            /// <summary>
            /// Identifies the archive stream.
            /// </summary>
            public const string Archive = "Archive";

            /// <summary>
            /// Identifies the base stream.
            /// </summary>
            public const string Base = "Base";

            /// <summary>
            /// Identifies the notes stream.
            /// </summary>
            public const string Notes = "Notes";

            /// <summary>
            /// Identifies the periods stream.
            /// </summary>
            public const string Periods = "Periods";
        }
        """;

    const string StreamIds = """
        using System.Globalization;
        using System.Text;

        namespace Routes.GeneratedEventSources;

        /// <summary>
        /// Formats portable stream identities without rewriting text.
        /// </summary>
        internal static class StreamIds
        {
            /// <summary>
            /// Accepts nonempty, well-formed Unicode NFC text unchanged.
            /// </summary>
            /// <param name="value">The text identity.</param>
            /// <param name="formatted">The unchanged valid identity.</param>
            /// <returns>Whether the identity is valid.</returns>
            internal static bool TryText(string value, out string formatted)
            {
                formatted = string.Empty;
                if (value.Length == 0) return false;
                for (var index = 0; index < value.Length; index++)
                {
                    if (!char.IsSurrogate(value[index])) continue;
                    if (char.IsHighSurrogate(value[index]) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]))
                    {
                        index++;
                    }
                    else
                    {
                        return false;
                    }
                }
                if (!value.IsNormalized(NormalizationForm.FormC)) return false;
                formatted = value;
                return true;
            }

            /// <summary>
            /// Formats a UUID in lowercase D form.
            /// </summary>
            /// <param name="value">The UUID.</param>
            /// <returns>The canonical identity.</returns>
            internal static string Uuid(Guid value) => value.ToString("D", CultureInfo.InvariantCulture);

            /// <summary>
            /// Accepts a whole number within the portable lossless bound in invariant decimal.
            /// </summary>
            /// <param name="value">The whole number.</param>
            /// <param name="formatted">The canonical identity.</param>
            /// <returns>Whether the identity is within the portable bound.</returns>
            internal static bool TryInteger(long value, out string formatted)
            {
                formatted = string.Empty;
                if (value < -9007199254740991L || value > 9007199254740991L) return false;
                formatted = value.ToString(CultureInfo.InvariantCulture);
                return true;
            }

            /// <summary>
            /// Escapes canonical parts in declaration order.
            /// </summary>
            /// <param name="parts">The canonical scalar identities.</param>
            /// <returns>The composite identity.</returns>
            internal static string Composite(params string[] parts) => string.Join('|', Enumerable.Select(parts, part => part.Replace("%", "%25", StringComparison.Ordinal).Replace("|", "%7C", StringComparison.Ordinal)));
        }
        """;

    const string Slice = """
        using OneOf;
        using Routes.EventSources;
        using Routes.GeneratedEventSources;
        using StageImport0 = global::Cratis.Arc.Chronicle.Commands;

        namespace Routes.M.F.S;

        /// <summary>
        /// Represents the Book command.
        /// </summary>
        /// <param name="Period">The period.</param>
        /// <param name="Project">The project.</param>
        /// <param name="Id">The id.</param>
        [Command]
        [StageImport0::EventSourceAttribute<AccountEventSource>(AccountEventSource.Base)]
        [AllowAnonymous]
        public record Book(string Period, Guid Project, string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Book command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public OneOf<IEnumerable<EventForEventSourceId>, ValidationResult> Handle()
            {
                if (!StreamIds.TryText(Period, out var production0StreamIdPart0))
                {
                    return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("Stream id property 'Period' must be nonempty, well-formed Unicode NFC text.", ["Period"]));
                }
                if (!StreamIds.TryText(Period, out var production1StreamIdPart1))
                {
                    return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("Stream id property 'Period' must be nonempty, well-formed Unicode NFC text.", ["Period"]));
                }
                if (!StreamIds.TryText(Period, out var streamIdPart0))
                {
                    return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("Stream id property 'Period' must be nonempty, well-formed Unicode NFC text.", ["Period"]));
                }
                return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT0(new EventForEventSourceId[] { new EventForEventSourceId(Id, new Booked()) { EventSource = typeof(AccountEventSource), EventStream = AccountEventSource.Notes, EventStreamId = production0StreamIdPart0 }, new EventForEventSourceId(Id, new PeriodBooked()) { EventSource = typeof(AccountEventSource), EventStream = AccountEventSource.Periods, EventStreamId = StreamIds.Composite(StreamIds.Uuid(Project), production1StreamIdPart1) }, new EventForEventSourceId(Id, new BookRecorded()) { EventStreamId = streamIdPart0 } });
            }
        }

        /// <summary>
        /// Represents the Skip command.
        /// </summary>
        /// <param name="Enabled">The enabled.</param>
        /// <param name="Bad">The bad.</param>
        /// <param name="Id">The id.</param>
        [Command]
        [StageImport0::EventSourceAttribute<AccountEventSource>(AccountEventSource.Archive)]
        [AllowAnonymous]
        public record Skip(bool Enabled, string Bad, string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Skip command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public OneOf<IEnumerable<EventForEventSourceId>, ValidationResult> Handle()
            {
                if (!StreamIds.TryText(Bad, out var production1StreamIdPart0))
                {
                    return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT1(ValidationResult.Error("Stream id property 'Bad' must be nonempty, well-formed Unicode NFC text.", ["Bad"]));
                }
                var stageProduces0 = true;
                var stageProduces1 = (object.Equals(Enabled, true));
                var stageEvents = new List<EventForEventSourceId>();
                if (stageProduces0)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new Started()));
                }
                if (stageProduces1)
                {
                    stageEvents.Add(new EventForEventSourceId(Id, new Noted()) { EventSource = typeof(AccountEventSource), EventStream = AccountEventSource.Notes, EventStreamId = production1StreamIdPart0 });
                }
                return OneOf<IEnumerable<EventForEventSourceId>, ValidationResult>.FromT0(stageEvents);
            }
        }

        /// <summary>
        /// Represents the WithoutDefault command.
        /// </summary>
        /// <param name="Id">The id.</param>
        [Command]
        [AllowAnonymous]
        public record WithoutDefault(string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the WithoutDefault command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public EventForEventSourceId Handle() => new EventForEventSourceId(Id, new Noted()) { EventSource = typeof(AccountEventSource), EventStream = AccountEventSource.Archive };
        }

        /// <summary>
        /// Records that period booked.
        /// </summary>
        [EventType]
        public record PeriodBooked();

        /// <summary>
        /// Records that booked.
        /// </summary>
        [EventType]
        public record Booked();

        /// <summary>
        /// Records that noted.
        /// </summary>
        [EventType]
        public record Noted();

        /// <summary>
        /// Records that book recorded.
        /// </summary>
        [EventType]
        public record BookRecorded();

        /// <summary>
        /// Records that started.
        /// </summary>
        [EventType]
        public record Started();
        """;

    const string StreamIdParts = """
        // Copyright (c) Cratis. All rights reserved.
        // Licensed under the MIT license. See LICENSE file in the project root for full license information.

        // Declared composite stream-id part names, in StreamIds.Composite argument order, for Arc's Screenplay generator.
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdParts", "Account|Periods|project|month")]
        """;

    const string IdentityTypes = """
        // Copyright (c) Cratis. All rights reserved.
        // Licensed under the MIT license. See LICENSE file in the project root for full license information.

        // Declared event source identifier and stream-id types, as rendered C# types, for Arc's Screenplay generator.
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.EventSourceIdentifierType", "Account|string")]
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "Account|Base|string")]
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdType", "Account|Notes|string")]
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdPartTypes", "Account|Periods|global::System.Guid|string")]
        """;
}
