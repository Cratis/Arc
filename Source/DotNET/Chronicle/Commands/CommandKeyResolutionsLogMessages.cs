// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>Safe command key resolver logging, with no keys, caller data or resolver exception details.</summary>
internal static partial class CommandKeyResolutionsLogMessages
{
    /// <summary>Logs a resolver failure.</summary>
    /// <param name="logger">The logger.</param>
    /// <param name="commandType">The command type.</param>
    /// <param name="resolverType">The resolver type.</param>
    [LoggerMessage(LogLevel.Information, "Command {CommandType} key resolver {ResolverType} failed; the command is refused")]
    internal static partial void KeyResolverFailed(this ILogger logger, Type commandType, Type resolverType);
}
