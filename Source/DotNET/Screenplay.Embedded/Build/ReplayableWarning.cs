// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Screenplay.Embedded.Build;

/// <summary>
/// A warning a generation reported, remembered so a build that reuses the generation can report it again.
/// </summary>
/// <param name="Code">The diagnostic code.</param>
/// <param name="File">The file it was reported against, empty when it has none.</param>
/// <param name="Line">The one-based line, zero when it has none.</param>
/// <param name="Column">The one-based column, zero when it has none.</param>
/// <param name="Message">The message.</param>
public record ReplayableWarning(string Code, string File, int Line, int Column, string Message)
{
    /// <summary>
    /// Encodes the warning as one line: its parts separated by tabs, with tabs, line breaks and backslashes escaped.
    /// </summary>
    /// <returns>The encoded line.</returns>
    public string Encode() => string.Join('\t', Escape(Code), Escape(File), Line, Column, Escape(Message));

    /// <summary>
    /// Decodes a line written by <see cref="Encode"/>.
    /// </summary>
    /// <param name="line">The encoded line.</param>
    /// <param name="warning">The warning, when the line is well formed.</param>
    /// <returns>True when the line could be decoded, false otherwise.</returns>
    public static bool TryDecode(string line, out ReplayableWarning warning)
    {
        warning = null!;
        var parts = line.Split('\t');
        if (parts.Length != 5 ||
            !int.TryParse(parts[2], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var lineNumber) ||
            !int.TryParse(parts[3], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var column))
        {
            return false;
        }

        warning = new ReplayableWarning(Unescape(parts[0]), Unescape(parts[1]), lineNumber, column, Unescape(parts[4]));

        return true;
    }

    static string Escape(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("\t", "\\t", StringComparison.Ordinal)
        .Replace("\r", "\\r", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal);

    static string Unescape(string value)
    {
        var result = new System.Text.StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] != '\\' || index + 1 >= value.Length)
            {
                result.Append(value[index]);
                continue;
            }

            index++;
            result.Append(value[index] switch
            {
                't' => '\t',
                'r' => '\r',
                'n' => '\n',
                var other => other
            });
        }

        return result.ToString();
    }
}
