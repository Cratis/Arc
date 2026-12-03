// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator;

/// <summary>Validates module specifiers before writing them as unescaped TypeScript strings.</summary>
internal static class TypeScriptModuleSpecifier
{
    /// <summary>Determines whether a specifier can be written inside single quotes without escaping.</summary>
    /// <param name="specifier">The specifier to validate.</param>
    /// <returns>Whether the specifier can be written as is.</returns>
    internal static bool CanWriteSingleQuoted(string specifier) =>
        !specifier.Any(character => character is '\'' or '\\' or '\u2028' or '\u2029' || char.IsControl(character));
}
