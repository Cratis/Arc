// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Screenplay.Diagnostics;

namespace Cratis.Arc.Screenplay.Verification;

/// <summary>Decides when reporting a generated-document diagnostic could repeat a scenario value.</summary>
internal static class GeneratedDocumentDiagnostic
{
    /// <summary>Provides a safe replacement when the validator text cannot be quoted.</summary>
    /// <param name="source">The generated document that was validated.</param>
    /// <param name="diagnostic">The original validator diagnostic.</param>
    /// <returns>The replacement, or null when the current message can be quoted verbatim.</returns>
    internal static string? WithheldText(string source, Diagnostic diagnostic)
    {
        var location = diagnostic.Location;
        if (CanQuote(source, location))
        {
            return null;
        }

        var position = location is null ? "without a reported line or column" : $"on line {location.Line}, column {location.Column}";
        return $"{diagnostic.Code} {position}: the validator text is left out because it may repeat a scenario value; read the reported line in the generated document if available";
    }

    static bool CanQuote(string source, SourceLocation? location)
    {
        if (location is not { Line: > 0, Column: > 0 } ||
            (location.Path is not null && !string.Equals(location.Path, ScreenplayVerifier.DocumentPath, StringComparison.Ordinal)))
        {
            return false;
        }

        var lines = source.Split('\n');
        var index = location.Line - 1;
        if (index >= lines.Length || location.Column > lines[index].TrimEnd('\r').Length + 1 ||
            (index == lines.Length - 1 && lines[index].Length == 0))
        {
            return false;
        }

        return IsOutsideSpecification(lines, index);
    }

    static bool IsOutsideSpecification(string[] lines, int target)
    {
        // The compiler exposes syntax start locations but no block end spans, including on rejection.
        var scopes = new Stack<Scope>();
        for (var index = 0; index <= target; index++)
        {
            var line = lines[index].TrimEnd();
            var content = line.TrimStart();
            if (content.Length == 0 || content.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            var indent = line.Length - content.Length;
            while (scopes.TryPeek(out var previous) && previous.Indent >= indent)
            {
                scopes.Pop();
            }

            var scope = OpenScope(scopes, indent, content);
            if (content.StartsWith("```", StringComparison.Ordinal))
            {
                // Fenced descriptions and code are raw text, not declarations, even if they outdent.
                var close = Array.FindIndex(lines, index + 1, value => value.Trim() == "```");
                if (close < 0 || target <= close)
                {
                    return close >= 0 && !scope.InSpecification;
                }

                index = close;
                continue;
            }

            scopes.Push(scope);
        }

        return !scopes.TryPeek(out var last) || !last.InSpecification;
    }

    static Scope OpenScope(Stack<Scope> scopes, int indent, string content)
    {
        var end = content.IndexOfAny([' ', '\t', '/']);
        var keyword = end < 0 ? content : content[..end];
        var hasParent = scopes.TryPeek(out var parent);
        var startsSpecification = keyword == "specification" && (!hasParent || HoldsSpecifications(parent.Keyword));
        return new(indent, keyword, parent.InSpecification || startsSpecification);
    }

    static bool HoldsSpecifications(string keyword) =>
        keyword == "slice" || keyword == "workflow" || keyword == "statemachine";

    readonly record struct Scope(int Indent, string Keyword, bool InSpecification);
}
