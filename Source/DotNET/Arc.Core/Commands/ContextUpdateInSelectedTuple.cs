// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands;

/// <summary>
/// The exception that is thrown when expanding a selected tuple would update the command context.
/// </summary>
/// <param name="valueType">The type of the context-updating value.</param>
public class ContextUpdateInSelectedTuple(Type valueType)
    : Exception($"A value of type '{valueType}' in a selected tuple cannot update the command context. Return context-updating values as outer tuple elements.");
