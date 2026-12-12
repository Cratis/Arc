// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.for_ScreenplayGenerator.given;

/// <summary>
/// The <see cref="typed_capture_source"/> capture reactor as Stage's code builder renders it: every <c>global::</c> name
/// shortened into a using, attribute names without their suffix, a keyword for <see langword="object"/> and one alias import.
/// </summary>
/// <remarks>
/// The shapes follow the <c>ShipmentTracking</c> reactor of the Stage PublicEvents V9 dump. The text is derived from
/// the qualified reactor so both stay one template, and embedded so no specification depends on a path outside this repository.
/// </remarks>
public static class stage_shortened_capture_source
{
    const string Imports = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Linq;
        using System.Threading.Tasks;
        using Cratis.Chronicle;
        using Cratis.Chronicle.EventSequences;
        using Cratis.Chronicle.Events;
        using Cratis.Chronicle.Reactors;
        using Cratis.Concepts;
        using Library.Sales.Orders;
        using StageImport0 = global::System.Collections.Generic;

        """;

    static readonly string[] _namespaces =
    [
        "global::Library.Sales.Orders.ReceiveOrders.",
        "global::Library.Sales.Orders.",
        "global::Cratis.Chronicle.EventSequences.",
        "global::Cratis.Chronicle.Events.",
        "global::Cratis.Chronicle.Reactors.",
        "global::Cratis.Chronicle.",
        "global::Cratis.Concepts.",
        "global::System.Collections.Generic.",
        "global::System.Collections.",
        "global::System.Globalization.",
        "global::System.Threading.Tasks.",
        "global::System."
    ];

    /// <summary>
    /// Builds the files of the reduced application with the capture reactor in Stage's shortened form.
    /// </summary>
    /// <param name="keyIsEventSource">Whether the capture declares its key to be the event source (V33).</param>
    /// <param name="additional">Further files, such as a type the short names bind to.</param>
    /// <returns>The source files.</returns>
    public static (string Path, string Text)[] Files(bool keyIsEventSource, params (string Path, string Text)[] additional) =>
    [
        .. typed_capture_source.Files(keyIsEventSource, Shorten),
        .. additional
    ];

    internal static string Shorten(string source)
    {
        var shortened = source
            .Replace("EventStoreAttribute(", "EventStore(", StringComparison.Ordinal)
            .Replace("ReactorAttribute(", "Reactor(", StringComparison.Ordinal)
            .Replace("OnceOnlyAttribute]", "OnceOnly]", StringComparison.Ordinal)
            .Replace("global::System.Object.ReferenceEquals", "object.ReferenceEquals", StringComparison.Ordinal)
            .Replace("global::System.Collections.Generic.Dictionary", "StageImport0.Dictionary", StringComparison.Ordinal);

        shortened = _namespaces.Aggregate(shortened, (text, prefix) => text.Replace(prefix, string.Empty, StringComparison.Ordinal));
        return shortened.Replace("using System.Collections.Generic;\nusing System.Linq;\n", Imports, StringComparison.Ordinal);
    }
}
