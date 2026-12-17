// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Cratis.Arc.Localization;

/// <summary>Binds portable instructions to their supplying locale.</summary>
/// <param name="grouped">Formats a localized number.</param>
/// <param name="cardinal">Selects the cardinal category.</param>
internal sealed class CatalogProgram(Func<CatalogNumber, string> grouped, Func<CatalogNumber, string> cardinal)
{
    /// <summary>Evaluates a program with caller arguments and an optional enclosing plural.</summary>
    /// <param name="arguments">Named arguments for this message only.</param>
    /// <param name="pound">The enclosing plural argument, when present.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal delegate string? Render(IReadOnlyDictionary<string, object?> arguments, CatalogNumber? pound);

    /// <summary>Validates and binds a root message program.</summary>
    /// <param name="node">The compiled JSON node.</param>
    /// <returns>The decoded or evaluated result.</returns>
    internal Render Read(JsonElement node) => Read(node, false, 0);

    static bool IsCanonicalExact(string key) =>
        long.TryParse(key.AsSpan(1), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value) &&
        value is >= -9007199254740991 and <= 9007199254740991 && key.AsSpan(1).SequenceEqual(value.ToString(CultureInfo.InvariantCulture));

    static string? ArgumentText(object? value) => value switch
    {
        string text => text,
        bool flag => flag ? "true" : "false",
        _ => null
    };

    static string? PlainArgument(object? value) => ArgumentText(value) ?? CatalogNumber.From(value)?.Plain;

    Render Read(JsonElement program, bool inPlural, int depth)
    {
        CatalogJson.Require(depth <= MessageCatalog.MaxBranchDepth);
        var steps = program.Items().Select(node => Instruction(node, inPlural, depth)).ToArray();
        return (args, pound) =>
        {
            var result = new StringBuilder();
            foreach (var step in steps)
            {
                if (step(args, pound) is not { } text) return null;
                result.Append(text);
            }
            return result.ToString();
        };
    }

    Render Instruction(JsonElement node, bool inPlural, int depth)
    {
        var parts = node.Items();
        CatalogJson.Require(parts.Length > 0);
        var opcode = parts[0].Text();
        if (opcode == "pound")
        {
            CatalogJson.Require(parts.Length == 1 && inPlural);
            return (_, number) => grouped(number!.Value);
        }
        var branches = opcode == "select" || opcode == "plural";
        CatalogJson.Require(parts.Length == (branches ? 3 : 2));
        var name = parts[1].Text();
        if (branches) return Branch(opcode, name, parts[2], inPlural, depth);
        return opcode switch
        {
            "text" => (_, _) => name,
            "arg" => (args, _) => PlainArgument(args.GetValueOrDefault(name)),
            "number" => (args, _) => CatalogNumber.From(args.GetValueOrDefault(name)) is { } number ? grouped(number) : null,
            _ => throw new JsonException()
        };
    }

    Render Branch(string opcode, string name, JsonElement options, bool inPlural, int depth)
    {
        var plural = opcode == "plural";
        var cases = options.Map(value => Read(value, plural || inPlural, depth + 1));
        CatalogJson.Require(cases.TryGetValue("other", out var other));
        if (plural) CatalogJson.Require(cases.Keys.Where(key => key.StartsWith('=')).All(IsCanonicalExact));
        if (!plural) return (args, pound) => PlainArgument(args.GetValueOrDefault(name)) is { } key ? cases.GetValueOrDefault(key, other!)(args, pound) : null;
        return (args, _) =>
        {
            if (CatalogNumber.From(args.GetValueOrDefault(name)) is not { } number) return null;
            if (!cases.TryGetValue("=" + number.Plain, out var render)) render = cases.GetValueOrDefault(cardinal(number), other!);
            return render!(args, number);
        };
    }
}
