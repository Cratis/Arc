// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.ProxyGenerator;

/// <summary>Parses whether proxy generation should mirror server validation rules.</summary>
internal static class ClientValidationOption
{
    /// <summary>Returns whether to emit mirrored validators, defaulting to true.</summary>
    /// <param name="arguments">The command-line arguments.</param>
    /// <returns>Whether to emit mirrored validators.</returns>
    /// <exception cref="ArgumentException">The client validation mode is not supported.</exception>
    internal static bool EmitsMirroredRules(IEnumerable<string> arguments)
    {
        var option = arguments.FirstOrDefault(argument => argument == "--client-validation" || argument.StartsWith("--client-validation=", StringComparison.Ordinal));
        return option switch
        {
            null or "--client-validation=mirrored" => true,
            "--client-validation=server" => false,
            _ => throw new ArgumentException("Invalid client validation mode. Expected --client-validation=mirrored or --client-validation=server.")
        };
    }
}
