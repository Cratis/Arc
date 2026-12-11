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

        if (!TryUnescape(parts[0], out var code) || !TryUnescape(parts[1], out var file) || !TryUnescape(parts[4], out var message))
        {
            return false;
        }

        warning = new ReplayableWarning(code, file, lineNumber, column, message);

        return true;
    }

    static string Escape(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("\t", "\\t", StringComparison.Ordinal)
        .Replace("\r", "\\r", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal);

    static bool TryUnescape(string value, out string result)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            if (value[index] != '\\')
            {
                builder.Append(value[index]);
                continue;
            }

            index++;
            if (index >= value.Length)
            {
                result = string.Empty;

                return false;
            }

            switch (value[index])
            {
                case 't':
                    builder.Append('\t');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                case 'n':
                    builder.Append('\n');
                    break;
                case '\\':
                    builder.Append('\\');
                    break;
                default:
                    result = string.Empty;

                    return false;
            }
        }

        result = builder.ToString();

        return true;
    }
}
