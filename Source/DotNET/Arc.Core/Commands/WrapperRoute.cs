// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.Commands;

/// <summary>
/// Where a <c>Result</c>, <c>Option</c>, <c>Catch</c> or <c>OneOf</c> wrapper goes when response value handlers are consulted.
/// </summary>
enum WrapperRoute
{
    /// <summary>
    /// The wrapper's active value is handled, and is dispatched instead of the wrapper.
    /// </summary>
    Inner = 0,

    /// <summary>
    /// Only a handler accepting the wrapper itself handles it.
    /// </summary>
    Wrapper = 1,

    /// <summary>
    /// Neither the wrapper nor its active value is handled.
    /// </summary>
    Unhandled = 2
}
