// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.when_generating.with_event_routes;

static class StageEventRoutesV8
{
    /// <summary>
    /// Gets the verbatim EventRoutesCorpus.V8 compilation units and their project imports.
    /// </summary>
    internal static (string Path, string Text)[] ScalarSources =>
    [
        ("Routes/ProjectUsings.cs", ProjectUsings),
        ("Routes/Common/Key.cs", Key),
        ("Routes/EventSources/AccountEventSource.cs", AccountEventSource),
        ("Routes/GeneratedEventSources/StreamIds.cs", StreamIds),
        ("Routes/M/F/S/S.cs", Slice)
    ];

    /// <summary>
    /// Gets the verbatim CompositeCommandsV8 compilation units and their project imports.
    /// </summary>
    internal static (string Path, string Text)[] CompositeSources =>
    [
        ("Routes/ProjectUsings.cs", ProjectUsings),
        ("Routes/EventSources/AccountEventSource.cs", CompositeAccountEventSource),
        ("Routes/EventSources/AccountEventSource.IdentityTypes.cs", CompositeIdentityTypes),
        ("Routes/EventSources/AccountEventSource.StreamIdParts.cs", CompositePartNames),
        ("Routes/GeneratedEventSources/StreamIds.cs", StreamIds),
        ("Routes/M/F/S/S.cs", CompositeSlice)
    ];

    /// <summary>
    /// The project imports are separate from the unchanged rendered files in the Stage dump.
    /// </summary>
    const string ProjectUsings = """
        global using System;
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

    const string Key = """
        namespace Routes.Common;

        /// <summary>
        /// Represents key.
        /// </summary>
        /// <param name="Value">The underlying value.</param>
        public record Key(long Value) : ConceptAs<long>(Value)
        {
            /// <summary>
            /// Represents an unset key.
            /// </summary>
            public static readonly Key NotSet = new(0L);

            /// <summary>
            /// Converts the concept to its underlying value.
            /// </summary>
            /// <param name="value">The concept to convert.</param>
            /// <returns>The underlying value.</returns>
            public static implicit operator long(Key value) => value.Value;
            /// <summary>
            /// Converts a value to Key.
            /// </summary>
            /// <param name="value">The underlying value.</param>
            /// <returns>The concept wrapping the value.</returns>
            public static implicit operator Key(long value) => new(value);
        }
        """;

    const string AccountEventSource = """
        using Cratis.Chronicle.EventSources;

        namespace Routes.EventSources;

        /// <summary>
        /// Defines the account event source.
        /// </summary>
        [EventSource("StoredAccount")]
        [EventStream(AccountEventSource.Archive)]
        [EventStream(AccountEventSource.Notes)]
        [EventStream(AccountEventSource.Ledger)]
        [EventStream(AccountEventSource.UUIDs)]
        public class AccountEventSource : IEventSource
        {
            /// <summary>
            /// Identifies the archive stream.
            /// </summary>
            public const string Archive = "Archive";

            /// <summary>
            /// Identifies the notes stream.
            /// </summary>
            public const string Notes = "Notes";

            /// <summary>
            /// Identifies the ledger stream.
            /// </summary>
            public const string Ledger = "StoredLedger";

            /// <summary>
            /// Identifies the uui ds stream.
            /// </summary>
            public const string UUIDs = "UUIDs";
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
        using Cratis.Arc.Chronicle.Commands;
        using OneOf;
        using Routes.Common;
        using Routes.EventSources;
        using Routes.GeneratedEventSources;

        namespace Routes.M.F.S;

        /// <summary>
        /// Represents the Input command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Key">The key.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Ledger)]
        [AllowAnonymous]
        public record Input(string Id, Key Key) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Input command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public OneOf<EventForEventSourceId, ValidationResult> Handle()
            {
                if (!StreamIds.TryInteger(Key.Value, out var streamIdPart0))
                {
                    return OneOf<EventForEventSourceId, ValidationResult>.FromT1(ValidationResult.Error("Stream id property 'Key' must be between -9007199254740991 and 9007199254740991.", ["Key"]));
                }
                return OneOf<EventForEventSourceId, ValidationResult>.FromT0(new EventForEventSourceId(Id, new Recorded(Id)) { EventStreamId = streamIdPart0 });
            }
        }

        /// <summary>
        /// Represents the Positive command.
        /// </summary>
        /// <param name="Id">The id.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Ledger)]
        [AllowAnonymous]
        public record Positive(string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Positive command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public EventForEventSourceId Handle() => new EventForEventSourceId(Id, new Recorded(Id)) { EventStreamId = "9007199254740991" };
        }

        /// <summary>
        /// Represents the PositiveAdjacent command.
        /// </summary>
        /// <param name="Id">The id.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Ledger)]
        [AllowAnonymous]
        public record PositiveAdjacent(string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the PositiveAdjacent command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public EventForEventSourceId Handle() => new EventForEventSourceId(Id, new Recorded(Id)) { EventStreamId = "9007199254740990" };
        }

        /// <summary>
        /// Represents the Negative command.
        /// </summary>
        /// <param name="Id">The id.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Ledger)]
        [AllowAnonymous]
        public record Negative(string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Negative command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public EventForEventSourceId Handle() => new EventForEventSourceId(Id, new Recorded(Id)) { EventStreamId = "-9007199254740991" };
        }

        /// <summary>
        /// Represents the NegativeAdjacent command.
        /// </summary>
        /// <param name="Id">The id.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Ledger)]
        [AllowAnonymous]
        public record NegativeAdjacent(string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the NegativeAdjacent command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public EventForEventSourceId Handle() => new EventForEventSourceId(Id, new Recorded(Id)) { EventStreamId = "-9007199254740990" };
        }

        /// <summary>
        /// Represents the Text command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Text_">The text.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Notes)]
        [AllowAnonymous]
        public record Text(string Id, string Text_) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Text command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public OneOf<EventForEventSourceId, ValidationResult> Handle()
            {
                if (!StreamIds.TryText(Text_, out var streamIdPart0))
                {
                    return OneOf<EventForEventSourceId, ValidationResult>.FromT1(ValidationResult.Error("Stream id property 'Text_' must be nonempty, well-formed Unicode NFC text.", ["Text_"]));
                }
                return OneOf<EventForEventSourceId, ValidationResult>.FromT0(new EventForEventSourceId(Id, new Recorded(Id)) { EventStreamId = streamIdPart0 });
            }
        }

        /// <summary>
        /// Represents the UUID command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Key">The key.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.UUIDs)]
        [AllowAnonymous]
        public record UUID(string Id, Guid Key) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the UUID command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public EventForEventSourceId Handle() => new EventForEventSourceId(Id, new Recorded(Id)) { EventStreamId = StreamIds.Uuid(Key) };
        }

        /// <summary>
        /// Represents the Unkeyed command.
        /// </summary>
        /// <param name="Id">The id.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Archive)]
        [AllowAnonymous]
        public record Unkeyed(string Id) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Unkeyed command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public Recorded Handle() => new(Id);
        }

        /// <summary>
        /// Represents the Guarded command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Text">The text.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Notes)]
        [BlockOnValidationSeverity(ValidationResultSeverity.Error)]
        [Authorize(Policy = "AccountantOnly")]
        public record Guarded(string Id, string Text) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Guarded command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public OneOf<EventForEventSourceId, ValidationResult> Handle()
            {
                if (!StreamIds.TryText(Text, out var streamIdPart0))
                {
                    return OneOf<EventForEventSourceId, ValidationResult>.FromT1(ValidationResult.Error("Stream id property 'Text' must be nonempty, well-formed Unicode NFC text.", ["Text"]));
                }
                return OneOf<EventForEventSourceId, ValidationResult>.FromT0(new EventForEventSourceId(Id, new Recorded("other")) { EventStreamId = streamIdPart0 });
            }
        }

        /// <summary>
        /// Records that recorded.
        /// </summary>
        /// <param name="Value">The value.</param>
        [EventType]
        public record Recorded(string Value);

        /// <summary>
        /// Validates guarded.
        /// </summary>
        public class GuardedValidator : CommandValidator<Guarded>
        {
            /// <summary>
            /// Initializes validation rules for Guarded.
            /// </summary>
            public GuardedValidator()
            {
                RuleFor(_ => _.Text).NotEmpty().WithMessage("Text is required.");
            }
        }
        """;

    const string CompositeAccountEventSource = """
        using Cratis.Chronicle.EventSources;

        namespace Routes.EventSources;

        /// <summary>
        /// Defines the account event source.
        /// </summary>
        [EventSource("Account")]
        [EventStream(AccountEventSource.Ledger)]
        public class AccountEventSource : IEventSource
        {
            /// <summary>
            /// Identifies the ledger stream.
            /// </summary>
            public const string Ledger = "Ledger";
        }
        """;

    const string CompositeIdentityTypes = """
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.EventSourceIdentifierType", "Account|string")]
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdPartTypes", "Account|Ledger|global::System.Guid|string")]
        """;

    const string CompositePartNames = """
        [assembly: global::System.Reflection.AssemblyMetadataAttribute("Cratis.Screenplay.StreamIdParts", "Account|Ledger|project|period")]
        """;

    const string CompositeSlice = """
        using Cratis.Arc.Chronicle.Commands;
        using OneOf;
        using Routes.EventSources;
        using Routes.GeneratedEventSources;

        namespace Routes.M.F.S;

        /// <summary>
        /// Represents the Book command.
        /// </summary>
        /// <param name="Id">The id.</param>
        /// <param name="Project">The project.</param>
        /// <param name="Period">The period.</param>
        [Command]
        [EventSource<AccountEventSource>(AccountEventSource.Ledger)]
        [AllowAnonymous]
        public record Book(string Id, Guid Project, string Period) : ICanProvideEventSourceId
        {
            /// <inheritdoc/>
            public EventSourceId GetEventSourceId() => Id;

            /// <summary>
            /// Handles the Book command.
            /// </summary>
            /// <returns>The modeled command outcome.</returns>
            public OneOf<EventForEventSourceId, ValidationResult> Handle()
            {
                if (!StreamIds.TryText(Period, out var streamIdPart1))
                {
                    return OneOf<EventForEventSourceId, ValidationResult>.FromT1(ValidationResult.Error(Period.Length == 0 ? "A stream id text literal cannot be empty." : "Stream id property 'Period' must be nonempty, well-formed Unicode NFC text.", ["Period"]));
                }
                return OneOf<EventForEventSourceId, ValidationResult>.FromT0(new EventForEventSourceId(Id, new Booked("other")) { EventStreamId = StreamIds.Composite(StreamIds.Uuid(Project), streamIdPart1) });
            }
        }

        /// <summary>
        /// Records that booked.
        /// </summary>
        /// <param name="Value">The value.</param>
        [EventType]
        public record Booked(string Value);
        """;
}
