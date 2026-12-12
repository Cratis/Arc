// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Arc.Availability.Overrides;

/// <summary>
/// Log messages for <see cref="AvailabilityLayers"/>.
/// </summary>
internal static partial class AvailabilityLayersLogMessages
{
    [LoggerMessage(LogLevel.Information, "The availability overrides of a request could not be applied and were dropped: {Failure}")]
    internal static partial void OverridesDropped(this ILogger logger, OverrideDecodeFailure failure);
}
