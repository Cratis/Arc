// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Arc.AspNetCore.Localization;

/// <summary>
/// The exception that is thrown when Arc request localization is combined with another request localization policy.
/// </summary>
internal sealed class ConflictingRequestLocalization()
    : InvalidOperationException("Arc request localization cannot be combined with another request localization middleware. Configure a single request localization policy.");
