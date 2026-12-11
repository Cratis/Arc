// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Chronicle.Commands;

/// <summary>
/// Exception that gets thrown when a parameter declares a command key resolver whose key was not resolved before the parameter was planned.
/// </summary>
/// <remarks>
/// The command fails closed. This happens for validators of nested model-graph types, which are not pre-resolved.
/// </remarks>
/// <param name="commandType">The command type.</param>
/// <param name="resolverType">The resolver type.</param>
public sealed class CommandKeyNotResolvedBeforeUse(Type commandType, Type resolverType)
    : Exception($"The key resolver '{resolverType}' for command '{commandType}' had not been resolved before its key was needed. A resolver is only supported on Handle, Provide and the command's own discoverable validator constructors.");
